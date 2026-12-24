using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OnlineShoppingSystem.Models;

public class Product
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Product name is required")]
    [StringLength(150, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [Range(0.01, 100000, ErrorMessage = "Price must be between $0.01 and $100,000")]
    [Column(TypeName = "decimal(10,2)")]
    public decimal Price { get; set; }

    [Required]
    [Range(0, 10000, ErrorMessage = "Stock must be 0 or greater")]
    public int StockQuantity { get; set; }

    public string? Description { get; set; }

    public string? ImageUrl { get; set; }

    [NotMapped]
    public IFormFile? ImageFile { get; set; }

    // Foreign Key ភ្ជាប់ទៅ Category
    [Required(ErrorMessage = "Please select a category")]
    public int CategoryId { get; set; }
    public Category? Category { get; set; }
}