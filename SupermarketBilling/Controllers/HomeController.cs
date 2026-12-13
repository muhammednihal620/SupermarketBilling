using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SupermarketBilling.Data;
using SupermarketBilling.Models;

namespace SupermarketBilling.Controllers;

public class HomeController : Controller
{
    private readonly SupermarketDbContext _db;

    public HomeController(SupermarketDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var todayIst = DateTime.UtcNow.AddMinutes(330).Date;
        var startUtc = todayIst.AddMinutes(-330);
        var endUtc = startUtc.AddDays(1);

        var sales = await _db.Bills
            .Where(bill => bill.CreatedAt >= startUtc && bill.CreatedAt < endUtc)
            .GroupBy(bill => bill.PaymentMethod)
            .Select(group => new
            {
                PaymentMethod = group.Key,
                BillCount = group.Count(),
                SalesTotal = group.Sum(bill => bill.GrandTotal)
            })
            .ToListAsync();

        var model = new DashboardViewModel
        {
            SalesDateIst = todayIst,
            TodayBillCount = sales.Sum(group => group.BillCount),
            TodaySalesTotal = sales.Sum(group => group.SalesTotal),

            CashTotal = sales
                .Where(group => group.PaymentMethod == "Cash")
                .Sum(group => group.SalesTotal),

            UpiTotal = sales
                .Where(group => group.PaymentMethod == "UPI")
                .Sum(group => group.SalesTotal),

            CardTotal = sales
                .Where(group => group.PaymentMethod == "Card")
                .Sum(group => group.SalesTotal),

            UnrecordedPaymentTotal = sales
                .Where(group => group.PaymentMethod is not ("Cash" or "UPI" or "Card"))
                .Sum(group => group.SalesTotal),

            ProductCount = await _db.Products.CountAsync(),

            LowStockCount = await _db.Products.CountAsync(product =>
                (product.StockQuantity ?? 0) <= (product.ReorderLevel ?? 5))
        };

        return View(model);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(
        Duration = 0,
        Location = ResponseCacheLocation.None,
        NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
        });
    }
}