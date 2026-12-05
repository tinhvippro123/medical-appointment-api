using System.ComponentModel.DataAnnotations;

namespace MedicalAppointment.API.DTOs.Department;

public class UpdateDepartmentDto
{
    [Required(ErrorMessage = "Vui lòng nhập tên chuyên khoa")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Tên chuyên khoa phải từ 2 đến 100 ký tự")]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "Mô tả tối đa 1000 ký tự")]
    public string? Description { get; set; }

    [StringLength(500, ErrorMessage = "Đường dẫn ảnh tối đa 500 ký tự")]
    public string? ImageUrl { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập phí khám")]
    [Range(typeof(decimal), "1000", "50000000", ErrorMessage = "Phí khám phải từ 1.000 đ đến 50.000.000 đ")]
    public decimal? ConsultationFee { get; set; }
}
