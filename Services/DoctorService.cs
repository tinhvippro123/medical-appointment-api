using MedicalAppointment.API.Data;
using MedicalAppointment.API.DTOs.Common;
using MedicalAppointment.API.DTOs.Doctor;
using MedicalAppointment.API.Entities;
using MedicalAppointment.API.Exceptions;
using MedicalAppointment.API.Helpers;
using MedicalAppointment.API.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace MedicalAppointment.API.Services;

public class DoctorService : IDoctorService
{
    private readonly ApplicationDbContext _context;
    private readonly ImageStorageHelper _imageHelper;

    public DoctorService(ApplicationDbContext context, ImageStorageHelper imageHelper)
    {
        _context = context;
        _imageHelper = imageHelper;
    }

    public async Task<PagedResult<DoctorResponse>> GetAllAsync(DoctorQueryParameters query)
    {
        var baseQuery = _context.Doctors
            .AsNoTracking()
            .Where(d => d.IsActive && d.Department.IsActive)
            .OrderByDescending(d => d.CreatedAt)
            .ThenByDescending(d => d.Id);

        var totalCount = await baseQuery.CountAsync();

        long skip = ((long)query.Page - 1) * query.PageSize;
        var doctors = skip >= totalCount
            ? new List<DoctorResponse>()
            : await baseQuery
                .Skip((int)skip)
                .Take(query.PageSize)
                .Select(d => new DoctorResponse
                {
                    Id = d.Id,
                    FullName = d.FullName,
                    Qualification = d.Qualification,
                    Email = d.Email,
                    Phone = d.Phone,
                    DepartmentId = d.DepartmentId,
                    DepartmentName = d.Department.Name,
                    RoomId = d.Room != null && d.Room.IsActive ? d.RoomId : null,
                    RoomNumber = d.Room != null && d.Room.IsActive ? d.Room.RoomNumber : null,
                    Floor = d.Room != null && d.Room.IsActive ? d.Room.Floor : null,
                    Description = d.Description,
                    AvatarUrl = d.AvatarUrl,
                    ExperienceYears = d.ExperienceYears,
                    ConsultationFee = d.Department.ConsultationFee,
                    IsActive = d.IsActive,
                    CreatedAt = d.CreatedAt,
                    UpdatedAt = d.UpdatedAt
                })
                .ToListAsync();

        return new PagedResult<DoctorResponse>
        {
            Items = doctors,
            TotalCount = totalCount,
            Page = query.Page,
            PageSize = query.PageSize
        };
    }

    public async Task<DoctorDetailResponse> GetByIdAsync(int id)
    {
        var doctor = await _context.Doctors
            .AsNoTracking()
            .Where(d => d.Id == id && d.IsActive && d.Department.IsActive)
            .Select(d => new DoctorDetailResponse
            {
                Id = d.Id,
                FullName = d.FullName,
                Qualification = d.Qualification,
                Email = d.Email,
                Phone = d.Phone,
                DepartmentId = d.DepartmentId,
                DepartmentName = d.Department.Name,
                RoomId = d.Room != null && d.Room.IsActive ? d.RoomId : null,
                RoomNumber = d.Room != null && d.Room.IsActive ? d.Room.RoomNumber : null,
                Floor = d.Room != null && d.Room.IsActive ? d.Room.Floor : null,
                Description = d.Description,
                AvatarUrl = d.AvatarUrl,
                ExperienceYears = d.ExperienceYears,
                ConsultationFee = d.Department.ConsultationFee,
                IsActive = d.IsActive,
                CreatedAt = d.CreatedAt,
                UpdatedAt = d.UpdatedAt,
                Schedules = d.Schedules
                    .OrderBy(s => s.DayOfWeek)
                    .ThenBy(s => s.StartTime)
                    .Select(s => new DoctorScheduleItemResponse
                    {
                        Id = s.Id,
                        DayOfWeek = s.DayOfWeek,
                        StartTime = s.StartTime,
                        EndTime = s.EndTime,
                        MaxPatients = s.MaxPatients
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync();

        if (doctor == null)
        {
            throw new NotFoundException(ErrorCode.DOCTOR_NOT_FOUND);
        }

        return doctor;
    }

    public async Task<PagedResult<DoctorResponse>> GetRelatedAsync(int id, RelatedDoctorQueryParameters query)
    {
        var baseDoctorInfo = await _context.Doctors
            .AsNoTracking()
            .Where(d => d.Id == id)
            .Select(d => new { d.DepartmentId, d.IsActive, DepartmentIsActive = d.Department.IsActive })
            .FirstOrDefaultAsync();

        if (baseDoctorInfo == null || !baseDoctorInfo.IsActive || !baseDoctorInfo.DepartmentIsActive)
        {
            throw new NotFoundException(ErrorCode.DOCTOR_NOT_FOUND);
        }

        var relatedQuery = _context.Doctors
            .AsNoTracking()
            .Where(d => d.DepartmentId == baseDoctorInfo.DepartmentId && d.Id != id && d.IsActive && d.Department.IsActive);

        var totalCount = await relatedQuery.CountAsync();
        long skip = ((long)query.Page - 1) * query.PageSize;

        var items = skip >= totalCount
            ? new List<DoctorResponse>()
            : await relatedQuery
                .OrderBy(d => d.Id)
                .Skip((int)skip)
                .Take(query.PageSize)
                .Select(d => new DoctorResponse
                {
                    Id = d.Id,
                    FullName = d.FullName,
                    Qualification = d.Qualification,
                    Email = d.Email,
                    Phone = d.Phone,
                    DepartmentId = d.DepartmentId,
                    DepartmentName = d.Department.Name,
                    RoomId = d.Room != null && d.Room.IsActive ? d.RoomId : null,
                    RoomNumber = d.Room != null && d.Room.IsActive ? d.Room.RoomNumber : null,
                    Floor = d.Room != null && d.Room.IsActive ? d.Room.Floor : null,
                    Description = d.Description,
                    AvatarUrl = d.AvatarUrl,
                    ExperienceYears = d.ExperienceYears,
                    ConsultationFee = d.Department.ConsultationFee,
                    IsActive = d.IsActive,
                    CreatedAt = d.CreatedAt,
                    UpdatedAt = d.UpdatedAt
                })
                .ToListAsync();

        return new PagedResult<DoctorResponse>
        {
            Items = items,
            TotalCount = totalCount,
            Page = query.Page,
            PageSize = query.PageSize
        };
    }

    public async Task<PagedResult<DoctorResponse>> SearchAsync(DoctorSearchQueryParameters query)
    {
        var baseQuery = _context.Doctors
            .AsNoTracking()
            .Where(d => d.IsActive && d.Department.IsActive);

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var trimmedKeyword = query.Keyword.Trim();
            baseQuery = baseQuery.Where(d => d.FullName.Contains(trimmedKeyword));
        }

        if (query.DepartmentId.HasValue)
        {
            baseQuery = baseQuery.Where(d => d.DepartmentId == query.DepartmentId.Value);
        }

        var totalCount = await baseQuery.CountAsync();
        long skip = ((long)query.Page - 1) * query.PageSize;

        var items = skip >= totalCount
            ? new List<DoctorResponse>()
            : await baseQuery
                .OrderBy(d => d.Id)
                .Skip((int)skip)
                .Take(query.PageSize)
                .Select(d => new DoctorResponse
                {
                    Id = d.Id,
                    FullName = d.FullName,
                    Qualification = d.Qualification,
                    Email = d.Email,
                    Phone = d.Phone,
                    DepartmentId = d.DepartmentId,
                    DepartmentName = d.Department.Name,
                    RoomId = d.Room != null && d.Room.IsActive ? d.RoomId : null,
                    RoomNumber = d.Room != null && d.Room.IsActive ? d.Room.RoomNumber : null,
                    Floor = d.Room != null && d.Room.IsActive ? d.Room.Floor : null,
                    Description = d.Description,
                    AvatarUrl = d.AvatarUrl,
                    ExperienceYears = d.ExperienceYears,
                    ConsultationFee = d.Department.ConsultationFee,
                    IsActive = d.IsActive,
                    CreatedAt = d.CreatedAt,
                    UpdatedAt = d.UpdatedAt
                })
                .ToListAsync();

        return new PagedResult<DoctorResponse>
        {
            Items = items,
            TotalCount = totalCount,
            Page = query.Page,
            PageSize = query.PageSize
        };
    }

    public async Task<DoctorResponse> CreateAsync(CreateDoctorRequest request)
    {
        var department = await _context.Departments.FindAsync(request.DepartmentId!.Value);
        if (department == null || !department.IsActive)
        {
            throw new BadRequestException(ErrorCode.DEPARTMENT_NOT_FOUND);
        }

        Room? room = null;
        if (request.RoomId.HasValue)
        {
            room = await _context.Rooms.FindAsync(request.RoomId.Value);
            if (room == null || !room.IsActive)
            {
                throw new BadRequestException(ErrorCode.ROOM_NOT_FOUND);
            }
            if (room.DepartmentId != request.DepartmentId!.Value)
            {
                throw new BadRequestException(ErrorCode.ROOM_NOT_IN_DEPARTMENT);
            }
        }

        await ValidateEmailUniqueAsync(request.Email, excludeDoctorId: null);

        var avatarUrl = string.IsNullOrWhiteSpace(request.AvatarUrl) ? null : request.AvatarUrl.Trim();
        if (request.Image != null)
        {
            avatarUrl = await _imageHelper.SaveImageAsync(request.Image, "doctors");
        }

        var doctor = new Entities.Doctor
        {
            FullName = request.FullName.Trim(),
            Qualification = request.Qualification?.Trim(),
            Email = request.Email?.Trim(),
            Phone = request.Phone?.Trim(),
            DepartmentId = department.Id,
            Department = department,
            RoomId = room?.Id,
            Room = room,
            Description = request.Description?.Trim(),
            AvatarUrl = avatarUrl,
            ExperienceYears = request.ExperienceYears!.Value,
            IsActive = true
        };

        _context.Doctors.Add(doctor);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch
        {
            if (request.Image != null && avatarUrl != null)
            {
                _imageHelper.DeleteImage(avatarUrl);
            }
            throw;
        }

        return MapToResponse(doctor);
    }

    public async Task<DoctorResponse> UpdateAsync(int id, UpdateDoctorRequest request)
    {
        var doctor = await _context.Doctors
            .Include(d => d.Department)
            .Include(d => d.Room)
            .FirstOrDefaultAsync(d => d.Id == id);

        if (doctor == null || !doctor.IsActive)
        {
            throw new NotFoundException(ErrorCode.DOCTOR_NOT_FOUND);
        }

        var department = await _context.Departments.FindAsync(request.DepartmentId!.Value);
        if (department == null || !department.IsActive)
        {
            throw new BadRequestException(ErrorCode.DEPARTMENT_NOT_FOUND);
        }

        Room? room = null;
        if (request.RoomId.HasValue)
        {
            room = await _context.Rooms.FindAsync(request.RoomId.Value);
            if (room == null || !room.IsActive)
            {
                throw new BadRequestException(ErrorCode.ROOM_NOT_FOUND);
            }
            if (room.DepartmentId != request.DepartmentId!.Value)
            {
                throw new BadRequestException(ErrorCode.ROOM_NOT_IN_DEPARTMENT);
            }
        }

        await ValidateEmailUniqueAsync(request.Email, excludeDoctorId: id);

        var newAvatarUrl = string.IsNullOrWhiteSpace(request.AvatarUrl) ? null : request.AvatarUrl.Trim();
        var oldAvatarUrl = doctor.AvatarUrl;

        if (request.Image != null)
        {
            newAvatarUrl = await _imageHelper.SaveImageAsync(request.Image, "doctors");
        }

        doctor.FullName = request.FullName.Trim();
        doctor.Qualification = request.Qualification?.Trim();
        doctor.Email = request.Email?.Trim();
        doctor.Phone = request.Phone?.Trim();
        doctor.DepartmentId = department.Id;
        doctor.Department = department;
        doctor.RoomId = room?.Id;
        doctor.Room = room;
        doctor.Description = request.Description?.Trim();
        doctor.ExperienceYears = request.ExperienceYears!.Value;

        if (newAvatarUrl != null)
        {
            doctor.AvatarUrl = newAvatarUrl;
        }

        try
        {
            await _context.SaveChangesAsync();
        }
        catch
        {
            if (request.Image != null && newAvatarUrl != null)
            {
                _imageHelper.DeleteImage(newAvatarUrl);
            }
            throw;
        }

        if (newAvatarUrl != null && oldAvatarUrl != null
            && oldAvatarUrl.StartsWith("/images/doctors/", StringComparison.OrdinalIgnoreCase)
            && !await _context.Doctors.AnyAsync(d => d.AvatarUrl == oldAvatarUrl))
        {
            _imageHelper.DeleteImage(oldAvatarUrl);
        }

        return MapToResponse(doctor);
    }

    public async Task DeleteAsync(int id)
    {
        var doctor = await _context.Doctors.FindAsync(id);

        if (doctor == null || !doctor.IsActive)
        {
            throw new NotFoundException(ErrorCode.DOCTOR_NOT_FOUND);
        }

        var hasOrders = await _context.OrderDetails.AnyAsync(od => od.DoctorId == id);
        if (hasOrders)
        {
            throw new BadRequestException(ErrorCode.DOCTOR_HAS_ORDERS);
        }

        var oldAvatarUrl = doctor.AvatarUrl;
        doctor.IsActive = false;
        doctor.AvatarUrl = null;
        await _context.SaveChangesAsync();

        if (!string.IsNullOrWhiteSpace(oldAvatarUrl)
            && oldAvatarUrl.StartsWith("/images/doctors/", StringComparison.OrdinalIgnoreCase)
            && !await _context.Doctors.AnyAsync(d => d.AvatarUrl == oldAvatarUrl))
        {
            _imageHelper.DeleteImage(oldAvatarUrl);
        }
    }

    private async Task ValidateEmailUniqueAsync(string? email, int? excludeDoctorId)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        var trimmedEmail = email.Trim().ToLowerInvariant();

        var exists = await _context.Doctors
            .AnyAsync(d => d.IsActive
                && d.Email != null
                && d.Email.ToLower() == trimmedEmail
                && (!excludeDoctorId.HasValue || d.Id != excludeDoctorId.Value));

        if (exists)
        {
            throw new BadRequestException(ErrorCode.DOCTOR_EMAIL_ALREADY_EXISTS);
        }
    }

    private static DoctorResponse MapToResponse(Entities.Doctor d)
    {
        return new DoctorResponse
        {
            Id = d.Id,
            FullName = d.FullName,
            Qualification = d.Qualification,
            Email = d.Email,
            Phone = d.Phone,
            DepartmentId = d.DepartmentId,
            DepartmentName = d.Department?.Name ?? string.Empty,
            RoomId = d.RoomId,
            RoomNumber = d.Room?.RoomNumber,
            Floor = d.Room != null ? d.Room.Floor : null,
            Description = d.Description,
            AvatarUrl = d.AvatarUrl,
            ExperienceYears = d.ExperienceYears,
            ConsultationFee = d.Department?.ConsultationFee ?? 0,
            IsActive = d.IsActive,
            CreatedAt = d.CreatedAt,
            UpdatedAt = d.UpdatedAt
        };
    }
}
