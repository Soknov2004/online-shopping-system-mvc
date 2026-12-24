using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using OnlineShoppingSystem.Data;
using OnlineShoppingSystem.Models;

namespace OnlineShoppingSystem.Controllers;

[Authorize(Roles = "Admin")]
public class ProductsController : Controller
{
    private readonly AppDbContext _context;
    private readonly IWebHostEnvironment _env;

    public ProductsController(AppDbContext context, IWebHostEnvironment env)
    {
        _context = context;
        _env = env;
    }

    public async Task<IActionResult> Index()
    {
        var products = await _context.Products
            .Include(p => p.Category)
            .AsNoTracking()
            .ToListAsync();
        return View(products);
    }

    [HttpGet]
    public IActionResult Create()
    {
        ViewBag.Categories = new SelectList(_context.Categories, "Id", "Name");
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Product product)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Categories = new SelectList(_context.Categories, "Id", "Name", product.CategoryId);
            return View(product);
        }

        if (product.ImageFile != null && product.ImageFile.Length > 0)
        {
            string folder = Path.Combine(_env.WebRootPath, "images");
            Directory.CreateDirectory(folder);
            string fileName = Guid.NewGuid() + "_" + product.ImageFile.FileName;
            using var stream = new FileStream(Path.Combine(folder, fileName), FileMode.Create);
            await product.ImageFile.CopyToAsync(stream);
            product.ImageUrl = "/images/" + fileName;
        }

        _context.Products.Add(product);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Product added successfully!";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var product = await _context.Products.FindAsync(id);
        if (product == null) return NotFound();

        ViewBag.Categories = new SelectList(_context.Categories, "Id", "Name", product.CategoryId);
        return View(product);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Product input)
    {
        if (id != input.Id) return NotFound();
        if (!ModelState.IsValid)
        {
            ViewBag.Categories = new SelectList(_context.Categories, "Id", "Name", input.CategoryId);
            return View(input);
        }

        var product = await _context.Products.FindAsync(id);
        if (product == null) return NotFound();

        product.Name = input.Name;
        product.Price = input.Price;
        product.StockQuantity = input.StockQuantity;
        product.Description = input.Description;
        product.CategoryId = input.CategoryId;

        if (input.ImageFile != null && input.ImageFile.Length > 0)
        {
            string folder = Path.Combine(_env.WebRootPath, "images");
            Directory.CreateDirectory(folder);
            string fileName = Guid.NewGuid() + "_" + input.ImageFile.FileName;
            using var stream = new FileStream(Path.Combine(folder, fileName), FileMode.Create);
            await input.ImageFile.CopyToAsync(stream);
            product.ImageUrl = "/images/" + fileName;
        }

        await _context.SaveChangesAsync();
        TempData["Success"] = "Product updated successfully!";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var product = await _context.Products.FindAsync(id);
        if (product != null)
        {
            _context.Products.Remove(product);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Product deleted!";
        }
        return RedirectToAction(nameof(Index));
    }
}
