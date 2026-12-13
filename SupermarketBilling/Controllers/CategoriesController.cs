using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SupermarketBilling.Data;

namespace SupermarketBilling.Controllers;

public class CategoriesController : Controller
{
    private readonly SupermarketDbContext _db;

    public CategoriesController(SupermarketDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var categories = await _db.Categories
            .AsNoTracking()
            .OrderBy(category => category.CategoryName)
            .ToListAsync();

        return View(categories);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string? categoryName)
    {
        var name = categoryName?.Trim();

        if (string.IsNullOrEmpty(name) || name.Length > 100)
        {
            TempData["CategoryError"] = "Enter a category name of 1 to 100 characters.";
            return RedirectToAction(nameof(Index));
        }

        var insertedRows = await _db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO dbo.Categories (CategoryName, CreatedAt)
            SELECT {name}, GETDATE()
            WHERE NOT EXISTS (
                SELECT 1
                FROM dbo.Categories WITH (UPDLOCK, HOLDLOCK)
                WHERE CategoryName = {name}
            );
            """);

        if (insertedRows == 0)
        {
            TempData["CategoryError"] = "This category already exists.";
        }
        else
        {
            TempData["CategorySuccess"] = "Category added.";
        }

        return RedirectToAction(nameof(Index));
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Rename(int categoryId, string? categoryName)
    {
        var name = categoryName?.Trim();

        if (string.IsNullOrEmpty(name) || name.Length > 100)
        {
            TempData["CategoryError"] = "Enter a category name of 1 to 100 characters.";
            return RedirectToAction(nameof(Index));
        }

        var updatedRows = await _db.Database.ExecuteSqlInterpolatedAsync($"""
        UPDATE dbo.Categories
        SET CategoryName = {name}
        WHERE CategoryID = {categoryId}
          AND NOT EXISTS (
              SELECT 1
              FROM dbo.Categories WITH (UPDLOCK, HOLDLOCK)
              WHERE CategoryName = {name}
                AND CategoryID <> {categoryId}
          );
        """);

        if (updatedRows == 0)
        {
            TempData["CategoryError"] =
                "Category not found or this name is already used by another category.";
        }
        else
        {
            TempData["CategorySuccess"] = "Category renamed.";
        }

        return RedirectToAction(nameof(Index));
    }
}