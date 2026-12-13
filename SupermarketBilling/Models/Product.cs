using System.ComponentModel.DataAnnotations;

namespace SupermarketBilling.Models;

public class Product
{
    public int ProductID { get; set; }

    [Required, StringLength(150), Display(Name = "Product Name")]
    public string ProductName { get; set; } = string.Empty;

    [StringLength(50)]
    public string? Barcode { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Select a category.")]
    [Display(Name = "Category")]
    public int CategoryID { get; set; }

    [Range(typeof(decimal), "0", "99999999.99")]
    [Display(Name = "Purchase Price")]
    public decimal PurchasePrice { get; set; }

    [Range(typeof(decimal), "0.01", "99999999.99")]
    [Display(Name = "Selling Price")]
    public decimal SellingPrice { get; set; }

    [Range(typeof(decimal), "0", "100")]
    [Display(Name = "GST %")]
    public decimal? GSTPercent { get; set; }

    [Range(0, int.MaxValue), Display(Name = "Stock Quantity")]
    public int? StockQuantity { get; set; }
    public int? ReorderLevel { get; set; } = 5;
}