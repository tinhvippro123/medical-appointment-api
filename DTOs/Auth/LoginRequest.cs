using System.ComponentModel.DataAnnotations;

namespace MedicalAppointment.API.DTOs.Auth;

public class LoginRequest
{
    [Required(ErrorMessage = "Vui lòng nhập số điện thoại")]
    [RegularExpression(@"^0[35789]\d{8}$", ErrorMessage = "Số điện thoại phải gồm 10 chữ số (đầu 03, 05, 07, 08, 09)")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
    [StringLength(50, MinimumLength = 6, ErrorMessage = "Mật khẩu phải từ 6 đến 50 ký tự")]
    public string Password { get; set; } = string.Empty;
}
