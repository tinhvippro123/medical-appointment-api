using System.Data;
using MedicalAppointment.API.Data;
using MedicalAppointment.API.DTOs.Common;
using MedicalAppointment.API.DTOs.Order;
using MedicalAppointment.API.Entities;
using MedicalAppointment.API.Exceptions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MedicalAppointment.API.Services;

public class OrderService(ApplicationDbContext dbContext) : IOrderService
{
    private const int MaxRetries = 2;

    public async Task<OrderDetailResponse> CheckoutAsync(int userId, CheckoutRequest request)
    {
        for (int attempt = 0; attempt <= MaxRetries; attempt++)
        {
            dbContext.ChangeTracker.Clear();

            try
            {
                return await ExecuteCheckoutAttemptAsync(userId, request);
            }
            catch (Exception ex) when (IsTransientConflict(ex) && attempt < MaxRetries)
            {
                await Task.Delay(50 * (attempt + 1));
            }
            catch (Exception ex) when (IsTransientConflict(ex) && attempt >= MaxRetries)
            {
                throw new BadRequestException(ErrorCode.CHECKOUT_CONFLICT);
            }
        }

        throw new BadRequestException(ErrorCode.CHECKOUT_CONFLICT);
    }

    private async Task<OrderDetailResponse> ExecuteCheckoutAttemptAsync(int userId, CheckoutRequest request)
    {
        if (request.Appointment == null)
        {
            throw new BadRequestException(ErrorCode.APPOINTMENT_REQUIRED);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var appt = request.Appointment;
        var doctorId = appt.DoctorId!.Value;
        var patientProfileId = appt.PatientProfileId!.Value;
        var appointmentDate = appt.AppointmentDate!.Value.ToDateTime(TimeOnly.MinValue);
        var timeSlot = appt.TimeSlot.Trim();
        var note = string.IsNullOrWhiteSpace(appt.Note) ? null : appt.Note.Trim();

        var doctor = await dbContext.Doctors
            .Include(d => d.Department)
            .FirstOrDefaultAsync(d => d.Id == doctorId);
        if (doctor == null || !doctor.IsActive || doctor.Department == null || !doctor.Department.IsActive)
        {
            throw new BadRequestException(ErrorCode.DOCTOR_UNAVAILABLE);
        }

        var profile = await dbContext.PatientProfiles
            .FirstOrDefaultAsync(p => p.Id == patientProfileId);
        if (profile == null || profile.UserId != userId)
        {
            throw new BadRequestException(ErrorCode.INVALID_PATIENT_PROFILE);
        }

        var nowVn = DateTime.UtcNow.AddHours(7);
        var todayVn = DateOnly.FromDateTime(nowVn);
        var currentTimeOfDay = nowVn.TimeOfDay;

        var apptDateOnly = DateOnly.FromDateTime(appointmentDate);
        if (apptDateOnly < todayVn)
        {
            throw new BadRequestException(ErrorCode.APPOINTMENT_TIME_PASSED);
        }

        var (slotStart, slotEnd) = ParseSlot(timeSlot);
        if (apptDateOnly == todayVn && slotStart <= currentTimeOfDay)
        {
            throw new BadRequestException(ErrorCode.APPOINTMENT_TIME_PASSED);
        }

        var startOfDay = appointmentDate.Date;
        var endOfDay = startOfDay.AddDays(1);

        var isOnLeave = await dbContext.DoctorDayOffs
            .AsNoTracking()
            .AnyAsync(ddo => ddo.DoctorId == doctorId &&
                             ddo.Date >= startOfDay &&
                             ddo.Date < endOfDay);
        if (isOnLeave)
        {
            throw new BadRequestException(ErrorCode.DOCTOR_ON_LEAVE);
        }

        var dayOfWeek = (int)appointmentDate.DayOfWeek;
        var schedule = await dbContext.DoctorSchedules
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.DoctorId == doctorId &&
                                      s.DayOfWeek == dayOfWeek &&
                                      s.StartTime <= slotStart &&
                                      s.EndTime >= slotEnd);
        if (schedule == null)
        {
            throw new BadRequestException(ErrorCode.INVALID_TIME_SLOT);
        }

        var existingPatientSlots = await dbContext.OrderDetails
            .AsNoTracking()
            .Where(od => od.PatientProfileId == patientProfileId &&
                         od.AppointmentDate >= startOfDay &&
                         od.AppointmentDate < endOfDay &&
                         od.Status != "Cancelled")
            .Select(od => od.TimeSlot)
            .ToListAsync();

        foreach (var existingSlot in existingPatientSlots)
        {
            var (exStart, exEnd) = ParseSlot(existingSlot);
            if (SlotsOverlap(slotStart, slotEnd, exStart, exEnd))
            {
                throw new BadRequestException(ErrorCode.PATIENT_SCHEDULE_CONFLICT);
            }
        }

        var existingDoctorSlots = await dbContext.OrderDetails
            .AsNoTracking()
            .Where(od => od.DoctorId == doctorId &&
                         od.AppointmentDate >= startOfDay &&
                         od.AppointmentDate < endOfDay &&
                         od.Status != "Cancelled")
            .Select(od => od.TimeSlot)
            .ToListAsync();

        int overlappingCount = 0;
        foreach (var exSlot in existingDoctorSlots)
        {
            var (exStart, exEnd) = ParseSlot(exSlot);
            if (SlotsOverlap(slotStart, slotEnd, exStart, exEnd))
            {
                overlappingCount++;
            }
        }

        if (overlappingCount >= schedule.MaxPatients)
        {
            throw new BadRequestException(ErrorCode.TIME_SLOT_FULL);
        }

        var currentMaxQueue = await dbContext.OrderDetails
            .Where(od => od.DoctorId == doctorId &&
                         od.AppointmentDate >= startOfDay &&
                         od.AppointmentDate < endOfDay)
            .MaxAsync(od => (int?)od.QueueNumber) ?? 0;

        var queueNumber = currentMaxQueue + 1;
        var consultationFee = doctor.Department.ConsultationFee;

        var order = new Order
        {
            UserId = userId,
            TotalAmount = consultationFee,
            Status = "Pending",
            CancellationReason = null,
            PaymentMethod = request.PaymentMethod,
            PaymentStatus = "Unpaid",
            TransactionId = null
        };

        dbContext.Orders.Add(order);
        await dbContext.SaveChangesAsync();

        dbContext.OrderDetails.Add(new OrderDetail
        {
            OrderId = order.Id,
            DoctorId = doctorId,
            PatientProfileId = patientProfileId,
            AppointmentDate = appointmentDate,
            TimeSlot = timeSlot,
            QueueNumber = queueNumber,
            Fee = consultationFee,
            Note = note,
            Status = "Pending"
        });

        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        return await GetOrderByIdInternalAsync(userId, order.Id);
    }

    public async Task<PagedResult<OrderResponse>> GetOrdersAsync(int userId, OrderQueryParameters query)
    {
        if (query.FromDate.HasValue && query.ToDate.HasValue &&
            query.FromDate.Value.Date > query.ToDate.Value.Date)
        {
            throw new BadRequestException(ErrorCode.INVALID_DATE_RANGE);
        }

        var baseQuery = dbContext.Orders
            .AsNoTracking()
            .Where(o => o.UserId == userId);

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var filterStatus = query.Status.Trim();
            baseQuery = baseQuery.Where(o => o.Status == filterStatus);
        }

        if (query.PatientProfileId.HasValue)
        {
            var profileId = query.PatientProfileId.Value;
            baseQuery = baseQuery.Where(o => o.OrderDetails.Any(od => od.PatientProfileId == profileId));
        }

        if (query.FromDate.HasValue)
        {
            var fromUtc = DateTime.SpecifyKind(query.FromDate.Value.Date.AddHours(-7), DateTimeKind.Utc);
            baseQuery = baseQuery.Where(o => o.CreatedAt >= fromUtc);
        }

        if (query.ToDate.HasValue)
        {
            var toUtcExclusive = DateTime.SpecifyKind(query.ToDate.Value.Date.AddDays(1).AddHours(-7), DateTimeKind.Utc);
            baseQuery = baseQuery.Where(o => o.CreatedAt < toUtcExclusive);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var keyword = query.Search.Trim();
            var idCandidate = keyword.TrimStart('#');
            var hasOrderId = int.TryParse(idCandidate, out var parsedOrderId);

            baseQuery = baseQuery.Where(o =>
                (hasOrderId && o.Id == parsedOrderId) ||
                (o.TransactionId != null && o.TransactionId.Contains(keyword)) ||
                o.PaymentMethod.Contains(keyword) ||
                o.OrderDetails.Any(od =>
                    od.Doctor.FullName.Contains(keyword) ||
                    od.Doctor.Department.Name.Contains(keyword) ||
                    od.PatientProfile.FullName.Contains(keyword) ||
                    (od.Doctor.Room != null && od.Doctor.Room.RoomNumber.Contains(keyword))));
        }

        var totalCount = await baseQuery.CountAsync();

        var orderedQuery = string.Equals(query.Sort?.Trim(), "oldest", StringComparison.OrdinalIgnoreCase)
            ? baseQuery.OrderBy(o => o.CreatedAt).ThenBy(o => o.Id)
            : baseQuery.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id);

        var items = await orderedQuery
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(o => new OrderResponse
            {
                Id = o.Id,
                TotalAmount = o.TotalAmount,
                Status = o.Status,
                CancellationReason = o.CancellationReason,
                PaymentMethod = o.PaymentMethod,
                PaymentStatus = o.PaymentStatus,
                TransactionId = o.TransactionId,
                TotalItems = o.OrderDetails.Count,
                CreatedAt = o.CreatedAt,
                UpdatedAt = o.UpdatedAt
            })
            .ToListAsync();

        return new PagedResult<OrderResponse>
        {
            Items = items,
            TotalCount = totalCount,
            Page = query.Page,
            PageSize = query.PageSize
        };
    }

    public async Task<OrderDetailResponse> GetOrderByIdAsync(int userId, int orderId)
    {
        return await GetOrderByIdInternalAsync(userId, orderId);
    }

    public async Task DiscardUnpaidOrderAsync(int userId, int orderId)
    {
        var order = await dbContext.Orders
            .Include(o => o.OrderDetails)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId);

        if (order == null)
        {
            return;
        }

        if (string.Equals(order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
        {
            throw new BadRequestException(ErrorCode.ORDER_ALREADY_PAID);
        }

        if (!string.Equals(order.Status, "Pending", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(order.PaymentMethod, "Cash", StringComparison.OrdinalIgnoreCase))
        {
            throw new BadRequestException(ErrorCode.CANNOT_DISCARD_ORDER);
        }

        dbContext.OrderDetails.RemoveRange(order.OrderDetails);
        dbContext.Orders.Remove(order);
        await dbContext.SaveChangesAsync();
    }

    private async Task<OrderDetailResponse> GetOrderByIdInternalAsync(int userId, int orderId)
    {
        var order = await dbContext.Orders
            .AsNoTracking()
            .Where(o => o.Id == orderId && o.UserId == userId)
            .Select(o => new OrderDetailResponse
            {
                Id = o.Id,
                TotalAmount = o.TotalAmount,
                Status = o.Status,
                CancellationReason = o.CancellationReason,
                PaymentMethod = o.PaymentMethod,
                PaymentStatus = o.PaymentStatus,
                TransactionId = o.TransactionId,
                CreatedAt = o.CreatedAt,
                UpdatedAt = o.UpdatedAt,
                OrderDetails = o.OrderDetails
                    .OrderBy(od => od.QueueNumber)
                    .ThenBy(od => od.Id)
                    .Select(od => new OrderItemResponse
                    {
                        Id = od.Id,
                        OrderId = od.OrderId,
                        DoctorId = od.DoctorId,
                        DoctorFullName = od.Doctor.FullName,
                        DepartmentName = od.Doctor.Department.Name,
                        RoomNumber = od.Doctor.Room != null ? od.Doctor.Room.RoomNumber : null,
                        PatientProfileId = od.PatientProfileId,
                        PatientProfileFullName = od.PatientProfile.FullName,
                        AppointmentDate = DateOnly.FromDateTime(od.AppointmentDate),
                        TimeSlot = od.TimeSlot,
                        QueueNumber = od.QueueNumber,
                        Fee = od.Fee,
                        Note = od.Note,
                        Status = od.Status,
                        CreatedAt = od.CreatedAt
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync();

        if (order == null)
        {
            throw new NotFoundException(ErrorCode.ORDER_NOT_FOUND);
        }

        return order;
    }

    private static (TimeSpan Start, TimeSpan End) ParseSlot(string timeSlot)
    {
        var parts = timeSlot.Trim().Split('-');
        if (parts.Length != 2 ||
            !TimeSpan.TryParse(parts[0].Trim(), out var start) ||
            !TimeSpan.TryParse(parts[1].Trim(), out var end) ||
            start >= end)
        {
            throw new BadRequestException(ErrorCode.INVALID_TIME_SLOT);
        }
        return (start, end);
    }

    private static bool SlotsOverlap(TimeSpan startA, TimeSpan endA, TimeSpan startB, TimeSpan endB)
    {
        return startA < endB && endA > startB;
    }

    private static bool IsTransientConflict(Exception ex)
    {
        if (ex is DbUpdateConcurrencyException)
        {
            return true;
        }

        if (ex is SqlException sqlEx && sqlEx.Number == 1205)
        {
            return true;
        }

        if (ex.InnerException != null)
        {
            return IsTransientConflict(ex.InnerException);
        }

        return false;
    }
}
