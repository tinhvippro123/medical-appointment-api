namespace MedicalAppointment.API.Entities;

public class Order : BaseEntity
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = "Pending";
    public string? CancellationReason { get; set; }
    public string PaymentMethod { get; set; } = "Cash";
    public string PaymentStatus { get; set; } = "Unpaid";
    public string? TransactionId { get; set; }

    public User User { get; set; } = null!;
    public ICollection<OrderDetail> OrderDetails { get; set; } = [];
}