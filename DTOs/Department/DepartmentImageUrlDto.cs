using System.ComponentModel.DataAnnotations;

namespace MedicalAppointment.API.DTOs.Department;

public class DepartmentImageUrlDto
{
    [Required]
    [StringLength(500, ErrorMessage = "Đường dẫn ảnh tối đa 500 ký tự")]
    public string ImageUrl { get; set; } = string.Empty;
}
