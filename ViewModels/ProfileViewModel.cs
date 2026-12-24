using System.ComponentModel.DataAnnotations;

namespace OnlineShoppingSystem.ViewModels;

public class ProfileViewModel
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Phone]
    [Display(Name = "Phone Number")]
    public string? PhoneNumber { get; set; }
}
