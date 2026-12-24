using System.ComponentModel.DataAnnotations.Schema;

namespace OnlineShoppingSystem.Models;

public class OrderItem
{
    public int Id { get; set; }

    public int OrderId { get; set; }
    public Order? Order { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public int Quantity { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal UnitPrice { get; set; }

    public string PaymentMethod { get; set; } = "COD"; // "COD" | "ABA_KHQR"
    public string PaymentStatus { get; set; } = "Pending"; // "Pending" | "Paid" | "Pending COD"
    public string? TransactionId { get; set; }

}