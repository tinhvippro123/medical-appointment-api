namespace MedicalAppointment.API.Entities;

public class DoctorSchedule : BaseEntity
{
    public int Id { get; set; }
    public int DoctorId { get; set; }
    public int DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public int MaxPatients { get; set; } = 20;

    public Doctor Doctor { get; set; } = null!;
}