using System.ComponentModel.DataAnnotations;

namespace TechRental.Web.Modules.Catalog;

public sealed class ReviewCreateViewModel
{
    [Range(1, 5)]
    [Display(Name = "Số sao")]
    public int Rating { get; set; } = 5;

    [StringLength(1200)]
    [Display(Name = "Nhận xét")]
    public string? Comment { get; set; }
}
