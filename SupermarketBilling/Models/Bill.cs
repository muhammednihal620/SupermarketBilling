namespace SupermarketBilling.Models;

public class Bill
{
    public int BillID { get; set; }
    public Guid CheckoutID { get; set; }
    public DateTime CreatedAt { get; set; }
    public decimal Subtotal { get; set; }
    public decimal GSTAmount { get; set; }
    public decimal GrandTotal { get; set; }
    public string? PaymentMethod { get; set; }

    public List<BillItem> Items { get; set; } = new();
}

public class BillItem
{
    public int BillItemID { get; set; }
    public int BillID { get; set; }
    public int ProductID { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal GSTPercent { get; set; }
    public decimal GSTAmount { get; set; }
    public decimal LineTotal { get; set; }
}