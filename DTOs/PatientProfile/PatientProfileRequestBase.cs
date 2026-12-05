using System.ComponentModel.DataAnnotations;

namespace MedicalAppointment.API.DTOs.PatientProfile;

public abstract class PatientProfileRequestBase : IValidatableObject
{
    [Required(ErrorMessage = "Họ tên không được để trống!")]
    [StringLength(60, MinimumLength = 2, ErrorMessage = "Họ tên phải từ 2 đến 60 ký tự!")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ngày sinh không được để trống!")]
    public DateTime? DateOfBirth { get; set; }

    [Required(ErrorMessage = "Giới tính không được để trống!")]
    [StringLength(10, ErrorMessage = "Giới tính không được vượt quá 10 ký tự!")]
    [RegularExpression("^(Nam|Nữ|Khác)$", ErrorMessage = "Giới tính chỉ chấp nhận Nam, Nữ hoặc Khác!")]
    public string Gender { get; set; } = string.Empty;

    [StringLength(30, ErrorMessage = "Dân tộc không được vượt quá 30 ký tự!")]
    public string? Ethnicity { get; set; }

    [StringLength(80, ErrorMessage = "Nghề nghiệp không được vượt quá 80 ký tự!")]
    public string? Occupation { get; set; }

    [RegularExpression(@"^0[35789]\d{8}$", ErrorMessage = "Số điện thoại phải gồm 10 chữ số (đầu 03, 05, 07, 08, 09)!")]
    public string? Phone { get; set; }

    [StringLength(250, ErrorMessage = "Địa chỉ không được vượt quá 250 ký tự!")]
    public string? Address { get; set; }

    [RegularExpression(@"^\d{12}$", ErrorMessage = "Số CCCD phải gồm đúng 12 chữ số!")]
    public string? IdentityCardNumber { get; set; }

    [RegularExpression(@"^([A-Za-z]{2}\d{13}|\d{10})$", ErrorMessage = "Số BHYT phải gồm 15 ký tự (VD: DN4791234567890) hoặc 10 chữ số mã BHXH!")]
    public string? HealthInsuranceNumber { get; set; }

    [Required(ErrorMessage = "Mối quan hệ không được để trống!")]
    [StringLength(30, ErrorMessage = "Mối quan hệ không được vượt quá 30 ký tự!")]
    public string Relationship { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (DateOfBirth.HasValue)
        {
            var todayVn = DateTime.UtcNow.AddHours(7).Date;
            if (DateOfBirth.Value.Date > todayVn)
            {
                yield return new ValidationResult("Ngày sinh không được ở tương lai!", [nameof(DateOfBirth)]);
            }

            if (DateOfBirth.Value < new DateTime(1900, 1, 1))
            {
                yield return new ValidationResult("Ngày sinh không được trước năm 1900!", [nameof(DateOfBirth)]);
            }
        }
    }
}
