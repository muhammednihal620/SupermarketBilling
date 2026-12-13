using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SupermarketBilling.Data;

namespace SupermarketBilling.Controllers;

public class SalesController : Controller
{
    private readonly SupermarketDbContext _db;

    public SalesController(SupermarketDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
    string? date,
    bool export = false,
    string? payment = null,
    string? toDate = null,
    int? billNumber = null)
    {
        var query = _db.Bills.AsNoTracking();

        ViewData["SalesDate"] = date;
        ViewData["SalesToDate"] = toDate;

        if (!string.IsNullOrWhiteSpace(date) || !string.IsNullOrWhiteSpace(toDate))
        {
            var lastDate = string.IsNullOrWhiteSpace(toDate) ? date : toDate;

            if (!TryReadSalesDate(date, out var from) ||
                !TryReadSalesDate(lastDate, out var to) ||
                to < from)
            {
                ModelState.AddModelError(
                    nameof(date),
                    "Select a valid From Date and a To Date on or after it.");

                query = query.Where(bill => false);
            }
            else
            {
                var startUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
                    .AddMinutes(-330);

                var endUtc = to.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
                    .AddDays(1)
                    .AddMinutes(-330);

                query = query.Where(bill =>
                    bill.CreatedAt >= startUtc && bill.CreatedAt < endUtc);
            }
        }

        if (payment is "Cash" or "UPI" or "Card")
        {
            query = query.Where(bill => bill.PaymentMethod == payment);
            ViewData["PaymentFilter"] = payment;
        }
        ViewData["BillNumber"] = billNumber;

        if (billNumber is <= 0)
        {
            ModelState.AddModelError(nameof(billNumber), "Enter a bill number greater than zero.");
        }

        if (!ModelState.IsValid)
        {
            query = query.Where(bill => false);
        }
        else if (billNumber is int number)
        {
            query = query.Where(bill => bill.BillID == number);
        }
        var bills = await query
            .OrderByDescending(bill => bill.BillID)
            .ToListAsync();

        if (export && ModelState.IsValid)
        {
            var csv = new StringBuilder();
            csv.AppendLine("Bill Number,Date (IST),Subtotal,GST,Grand Total,Payment Method");

            foreach (var bill in bills)
            {
                var dateIst = bill.CreatedAt.AddMinutes(330).ToString(
                    "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

                var paymentMethod = bill.PaymentMethod switch
                {
                    "Cash" => "Cash",
                    "UPI" => "UPI",
                    "Card" => "Card",
                    _ => "Not recorded"
                };

                csv.AppendLine(FormattableString.Invariant(
                    $"{bill.BillID},{dateIst},{bill.Subtotal:0.00},{bill.GSTAmount:0.00},{bill.GrandTotal:0.00},{paymentMethod}"));
            }

            var fileName = "sales-all.csv";

            if (!string.IsNullOrWhiteSpace(date))
            {
                fileName = string.IsNullOrWhiteSpace(toDate)
                    ? $"sales-{date}.csv"
                    : $"sales-{date}-to-{toDate}.csv";
            }

            return File(
                Encoding.UTF8.GetBytes(csv.ToString()),
                "text/csv",
                fileName);
        }

        return View(bills);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var bill = await _db.Bills
            .AsNoTracking()
            .Include(bill => bill.Items.OrderBy(item => item.BillItemID))
            .FirstOrDefaultAsync(bill => bill.BillID == id);

        if (bill is null)
        {
            return NotFound();
        }

        return View(bill);
    }

    private static bool TryReadSalesDate(string? value, out DateOnly date)
    {
        return DateOnly.TryParseExact(
            value,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out date)
            && date.Year >= 1900
            && date.Year <= 9998;
    }
}