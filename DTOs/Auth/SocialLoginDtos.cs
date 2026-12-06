using System.ComponentModel.DataAnnotations;

namespace MedicalAppointment.API.DTOs.Auth;

public class SocialLoginRequest
{
    [Required(ErrorMessage = "Vui lòng chọn phương thức đăng nhập (Google, Facebook, Zalo)")]
    [StringLength(20)]
    public string Provider { get; set; } = string.Empty;

    public string? IdToken { get; set; }

    public string? AccessToken { get; set; }

    public string? OAuthCode { get; set; }

    public string? CodeVerifier { get; set; }

    [StringLength(128)]
    public string? ProviderUserId { get; set; }

    [StringLength(60)]
    public string? FullName { get; set; }

    [StringLength(100)]
    [EmailAddress(ErrorMessage = "Địa chỉ email không hợp lệ")]
    public string? Email { get; set; }

    [StringLength(20)]
    public string? Phone { get; set; }

    [StringLength(500)]
    public string? AvatarUrl { get; set; }
}

public class SocialLoginResponse
{
    public string Token { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public bool IsNewUser { get; set; }
}
