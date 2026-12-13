using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SupermarketBilling.Data;
using SupermarketBilling.Models;

namespace SupermarketBilling.Controllers;

public class ProductsController : Controller
{
    private readonly SupermarketDbContext _db;

    public ProductsController(SupermarketDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
    bool lowStockOnly = false, string? search = null, int? categoryId = null)
    {
        var query = _db.Products.AsNoTracking();
        var searchTerm = search?.Trim();

        if (!string.IsNullOrEmpty(searchTerm))
        {
            query = query.Where(product =>
                product.ProductName.Contains(searchTerm) ||
                (product.Barcode != null && product.Barcode.Contains(searchTerm)));
        }

        if (lowStockOnly)
        {
            query = query.Where(product =>
                (product.StockQuantity ?? 0) <= (product.ReorderLevel ?? 5));
        }

        ViewData["Search"] = searchTerm;
        ViewData["LowStockOnly"] = lowStockOnly;
        if (categoryId is > 0)
        {
            query = query.Where(product => product.CategoryID == categoryId.Value);
        }

        ViewData["SelectedCategoryId"] = categoryId;
        ViewData["ProductCategories"] = await _db.Categories
            .AsNoTracking()
            .OrderBy(category => category.CategoryName)
            .ToListAsync();

        var products = await query
            .OrderBy(product => product.ProductName)
            .ToListAsync();

        return View(products);
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddStock(
    int productId, int quantity, bool lowStockOnly, string? search)
    {
        if (quantity <= 0)
        {
            TempData["StockError"] = "Enter a quantity greater than zero.";
            return RedirectToAction(nameof(Index), new { lowStockOnly, search });
        }

        var updatedRows = await _db.Products
            .Where(product => product.ProductID == productId &&
                              (product.StockQuantity ?? 0) <= int.MaxValue - quantity)
            .ExecuteUpdateAsync(update => update.SetProperty(
                product => product.StockQuantity,
                product => (int?)((product.StockQuantity ?? 0) + quantity)));

        if (updatedRows == 0)
        {
            TempData["StockError"] = "Could not add stock. Check the product and quantity.";
        }
        else
        {
            TempData["StockSuccess"] = $"{quantity} units added to stock.";
        }

        return RedirectToAction(nameof(Index), new { lowStockOnly, search });
    }
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadCategoriesAsync();
        return View(new Product { GSTPercent = 0, StockQuantity = 0 });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("ProductName,Barcode,CategoryID,PurchasePrice,SellingPrice,GSTPercent,StockQuantity")]
        Product product)
    {
        if (ModelState.IsValid &&
            !await _db.Categories.AnyAsync(category => category.CategoryID == product.CategoryID))
        {
            ModelState.AddModelError(nameof(Product.CategoryID), "Select an existing category.");
        }

        if (!ModelState.IsValid)
        {
            await LoadCategoriesAsync();
            return View(product);
        }

        product.ProductName = product.ProductName.Trim();
        product.Barcode = string.IsNullOrWhiteSpace(product.Barcode)
            ? null
            : product.Barcode.Trim();
        product.GSTPercent ??= 0;
        product.StockQuantity ??= 0;

        _db.Products.Add(product);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError(nameof(Product.Barcode), "This barcode is already in use.");
            await LoadCategoriesAsync();
            return View(product);
        }

        return RedirectToAction(nameof(Index));
    }
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var product = await _db.Products.AsNoTracking()
            .FirstOrDefaultAsync(p => p.ProductID == id);

        if (product is null)
        {
            return NotFound();
        }

        ViewData["IsEdit"] = true;
        await LoadCategoriesAsync();

        return View("Create", product);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("ProductName,Barcode,CategoryID,PurchasePrice,SellingPrice,GSTPercent,ReorderLevel")]
    Product input)
    {
        var product = await _db.Products.FindAsync(id);

        if (product is null)
        {
            return NotFound();
        }

        if (input.ReorderLevel is null or < 0)
        {
            ModelState.AddModelError(
                nameof(Product.ReorderLevel), "Enter a reorder level of zero or more.");
        }

        if (ModelState.IsValid &&
            !await _db.Categories.AnyAsync(c => c.CategoryID == input.CategoryID))
        {
            ModelState.AddModelError(
                nameof(Product.CategoryID), "Select an existing category.");
        }

        if (ModelState.IsValid)
        {
            product.ProductName = input.ProductName.Trim();
            product.Barcode = string.IsNullOrWhiteSpace(input.Barcode)
                ? null
                : input.Barcode.Trim();
            product.CategoryID = input.CategoryID;
            product.PurchasePrice = input.PurchasePrice;
            product.SellingPrice = input.SellingPrice;
            product.GSTPercent = input.GSTPercent ?? 0;
            product.ReorderLevel = input.ReorderLevel;

            try
            {
                await _db.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex) when (
                ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                ModelState.AddModelError(
                    nameof(Product.Barcode), "This barcode is already in use.");
            }
        }

        input.ProductID = id;
        ViewData["IsEdit"] = true;
        await LoadCategoriesAsync();

        return View("Create", input);
    }
    private async Task LoadCategoriesAsync()
    {
        var categories = await _db.Categories
            .AsNoTracking()
            .OrderBy(category => category.CategoryName)
            .ToListAsync();

        ViewBag.Categories = new SelectList(
            categories, nameof(Category.CategoryID), nameof(Category.CategoryName));
    }
}