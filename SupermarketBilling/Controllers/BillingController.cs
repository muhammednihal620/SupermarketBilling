using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SupermarketBilling.Data;
using SupermarketBilling.Models;

namespace SupermarketBilling.Controllers;

public class BillingController : Controller
{
    private const string BillSessionKey = "BillingItems";
    private const string CheckoutSessionKey = "BillingCheckoutID";

    private readonly SupermarketDbContext _db;

    public BillingController(SupermarketDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? barcode, string? productName = null, int? productId = null)
    {
        barcode = barcode?.Trim();
        var searchName = productName?.Trim();

        ViewData["Barcode"] = barcode;
        ViewData["ProductNameSearch"] = searchName;

        var bill = ReadBill();
        var productIds = bill.Keys.ToArray();

        if (bill.Count > 0)
        {
            var checkoutId = HttpContext.Session.GetString(CheckoutSessionKey);

            if (checkoutId is null)
            {
                checkoutId = Guid.NewGuid().ToString();
                HttpContext.Session.SetString(CheckoutSessionKey, checkoutId);
            }

            ViewData["CheckoutID"] = checkoutId;
        }

        var products = _db.Products.AsNoTracking();

        var billProducts = await products
            .Where(product => productIds.Contains(product.ProductID))
            .OrderBy(product => product.ProductName)
            .ToListAsync();

        ViewData["BillQuantities"] = bill;
        ViewData["BillLines"] = billProducts
            .Select(product => CalculateBillItem(product, bill[product.ProductID]))
            .ToList();

        if (productId is int selectedId)
        {
            var selectedProduct = await products
                .FirstOrDefaultAsync(product => product.ProductID == selectedId);

            if (selectedProduct is null)
            {
                ViewData["Message"] = "Product not found.";
            }

            return View(selectedProduct);
        }

        if (!string.IsNullOrEmpty(barcode))
        {
            var barcodeProduct = await products
                .FirstOrDefaultAsync(product => product.Barcode == barcode);

            if (barcodeProduct is null)
            {
                ViewData["Message"] = "No product found for this barcode.";
            }

            return View(barcodeProduct);
        }

        if (!string.IsNullOrEmpty(searchName))
        {
            var matches = await products
                .Where(product => product.ProductName.Contains(searchName))
                .OrderBy(product => product.ProductName)
                .ThenBy(product => product.ProductID)
                .Take(20)
                .ToListAsync();

            ViewData["ProductMatches"] = matches;

            if (matches.Count == 0)
            {
                ViewData["Message"] = "No products found for this name.";
            }
        }

        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddItem(int productId, int quantity)
    {
        var product = await _db.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.ProductID == productId);

        if (product is null)
        {
            TempData["BillError"] = "Product not found.";
            return RedirectToAction(nameof(Index));
        }

        var bill = ReadBill();
        var currentQuantity = bill.GetValueOrDefault(productId);
        var availableStock = product.StockQuantity ?? 0;

        if (quantity <= 0 || quantity > availableStock - currentQuantity)
        {
            TempData["BillError"] = "Enter a positive quantity within the available stock.";
            return RedirectToAction(nameof(Index), new { productId });
        }

        bill[productId] = currentQuantity + quantity;
        UpdateBillSession(bill);

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateQuantity(int productId, int quantity)
    {
        var bill = ReadBill();

        if (!bill.ContainsKey(productId))
        {
            TempData["BillError"] = "This product is no longer in the current bill.";
            return RedirectToAction(nameof(Index));
        }

        var product = await _db.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.ProductID == productId);

        if (product is null)
        {
            TempData["BillError"] = "Product not found. Remove it from the current bill.";
            return RedirectToAction(nameof(Index));
        }

        var availableStock = product.StockQuantity ?? 0;

        if (quantity < 1 || quantity > availableStock)
        {
            TempData["BillError"] = availableStock > 0
                ? $"Enter a quantity from 1 to {availableStock} for {product.ProductName}."
                : $"{product.ProductName} is out of stock.";

            return RedirectToAction(nameof(Index));
        }

        bill[productId] = quantity;
        UpdateBillSession(bill);

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult RemoveItem(int productId)
    {
        var bill = ReadBill();

        if (bill.Remove(productId))
        {
            UpdateBillSession(bill);
        }

        return RedirectToAction(nameof(Index));
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ClearBill(Guid checkoutId)
    {
        var currentCheckoutId = HttpContext.Session.GetString(CheckoutSessionKey);

        if (checkoutId == Guid.Empty || currentCheckoutId != checkoutId.ToString())
        {
            TempData["BillError"] = "The current bill has changed. Review it and try again.";
            return RedirectToAction(nameof(Index));
        }

        UpdateBillSession(new Dictionary<int, int>());

        TempData["BillSuccess"] = "Current bill cleared.";
        return RedirectToAction(nameof(Index));
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveBill(Guid checkoutId, string? paymentMethod)
    {
        if (checkoutId == Guid.Empty)
        {
            TempData["BillError"] = "Open the current bill and try again.";
            return RedirectToAction(nameof(Index));
        }

        var savedBill = await _db.Bills
            .AsNoTracking()
            .FirstOrDefaultAsync(bill => bill.CheckoutID == checkoutId);

        if (savedBill is not null)
        {
            return ShowSavedBill(savedBill);
        }

        if (paymentMethod is not ("Cash" or "UPI" or "Card"))
        {
            TempData["BillError"] = "Select Cash, UPI, or Card.";
            return RedirectToAction(nameof(Index));
        }

        var quantities = ReadBill();

        if (quantities.Count == 0 ||
            HttpContext.Session.GetString(CheckoutSessionKey) != checkoutId.ToString())
        {
            TempData["BillError"] = "The bill is empty or has changed. Review it and try again.";
            return RedirectToAction(nameof(Index));
        }

        var productIds = quantities.Keys.ToArray();

        var products = await _db.Products
            .AsNoTracking()
            .Where(product => productIds.Contains(product.ProductID))
            .OrderBy(product => product.ProductID)
            .ToListAsync();

        if (products.Count != quantities.Count)
        {
            TempData["BillError"] = "A product in the bill is no longer available.";
            return RedirectToAction(nameof(Index));
        }

        var bill = new Bill
        {
            CheckoutID = checkoutId,
            CreatedAt = DateTime.UtcNow,
            PaymentMethod = paymentMethod
        };

        foreach (var product in products)
        {
            var quantity = quantities[product.ProductID];

            if (quantity <= 0 || quantity > (product.StockQuantity ?? 0))
            {
                TempData["BillError"] = $"Insufficient stock for {product.ProductName}.";
                return RedirectToAction(nameof(Index));
            }

            var item = CalculateBillItem(product, quantity);

            bill.Items.Add(item);
            bill.Subtotal += item.UnitPrice * item.Quantity;
            bill.GSTAmount += item.GSTAmount;
        }

        bill.GrandTotal = bill.Subtotal + bill.GSTAmount;

        try
        {
            await using var transaction = await _db.Database.BeginTransactionAsync();

            _db.Bills.Add(bill);
            await _db.SaveChangesAsync();

            foreach (var item in bill.Items)
            {
                var updatedRows = await _db.Products
                    .Where(product => product.ProductID == item.ProductID &&
                                      product.StockQuantity >= item.Quantity)
                    .ExecuteUpdateAsync(update => update.SetProperty(
                        product => product.StockQuantity,
                        product => product.StockQuantity - item.Quantity));

                if (updatedRows == 0)
                {
                    await transaction.RollbackAsync();

                    TempData["BillError"] =
                        $"Stock changed for {item.ProductName}. Bill was not saved.";

                    return RedirectToAction(nameof(Index));
                }
            }

            await transaction.CommitAsync();
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            savedBill = await _db.Bills
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.CheckoutID == checkoutId);

            if (savedBill is null)
            {
                throw;
            }

            return ShowSavedBill(savedBill);
        }

        return ShowSavedBill(bill);
    }

    private static BillItem CalculateBillItem(Product product, int quantity)
    {
        var amount = product.SellingPrice * quantity;
        var gstPercent = product.GSTPercent ?? 0;
        var gstAmount = Math.Round(
            amount * gstPercent / 100m,
            2,
            MidpointRounding.AwayFromZero);

        return new BillItem
        {
            ProductID = product.ProductID,
            ProductName = product.ProductName,
            Quantity = quantity,
            UnitPrice = product.SellingPrice,
            GSTPercent = gstPercent,
            GSTAmount = gstAmount,
            LineTotal = amount + gstAmount
        };
    }

    private IActionResult ShowSavedBill(Bill bill)
    {
        if (HttpContext.Session.GetString(CheckoutSessionKey) == bill.CheckoutID.ToString())
        {
            UpdateBillSession(new Dictionary<int, int>());
        }

        TempData["BillSuccess"] =
            $"Bill #{bill.BillID} saved. Total ₹{bill.GrandTotal:0.00}";

        return RedirectToAction("Details", "Sales", new { id = bill.BillID });
    }

    private Dictionary<int, int> ReadBill()
    {
        var json = HttpContext.Session.GetString(BillSessionKey);

        return json is null
            ? new Dictionary<int, int>()
            : JsonSerializer.Deserialize<Dictionary<int, int>>(json)
                ?? new Dictionary<int, int>();
    }

    private void UpdateBillSession(Dictionary<int, int> bill)
    {
        if (bill.Count == 0)
        {
            HttpContext.Session.Remove(BillSessionKey);
            HttpContext.Session.Remove(CheckoutSessionKey);
            return;
        }

        HttpContext.Session.SetString(BillSessionKey, JsonSerializer.Serialize(bill));
        HttpContext.Session.SetString(CheckoutSessionKey, Guid.NewGuid().ToString());
    }
}