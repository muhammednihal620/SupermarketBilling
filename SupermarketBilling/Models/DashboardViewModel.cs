namespace SupermarketBilling.Models;

public class DashboardViewModel
{
    public DateTime SalesDateIst { get; set; }
    public int TodayBillCount { get; set; }
    public decimal TodaySalesTotal { get; set; }
    public int ProductCount { get; set; }
    public int LowStockCount { get; set; }
    public decimal CashTotal { get; set; }
    public decimal UpiTotal { get; set; }
    public decimal CardTotal { get; set; }
    public decimal UnrecordedPaymentTotal { get; set; }
}