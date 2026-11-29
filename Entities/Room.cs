namespace MedicalAppointment.API.Entities;
public class Room : BaseEntity
{
    public int Id { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public int Floor { get; set; }
    public int DepartmentId { get; set; }
    public bool IsActive { get; set; } = true;

    public Department Department { get; set; } = null!;
    public ICollection<Doctor> Doctors { get; set; } = [];
}
