using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OnlineShoppingSystem.Data;
using OnlineShoppingSystem.Models;

namespace OnlineShoppingSystem.Controllers;

public class ShopController : Controller
{
    private readonly AppDbContext _context;
    private const string CartKey = "Group5_Cart";
    private const string BuyNowKey = "Group5_BuyNow";

    public ShopController(AppDbContext context) => _context = context;

    private List<CartItem> GetCart()
    {
        var json = HttpContext.Session.GetString(CartKey);
        return string.IsNullOrEmpty(json)
            ? new List<CartItem>()
            : JsonSerializer.Deserialize<List<CartItem>>(json)!;
    }

    private void SaveCart(List<CartItem> cart)
    {
        HttpContext.Session.SetString(CartKey, JsonSerializer.Serialize(cart));
    }

    public async Task<IActionResult> Index(string? search, int? categoryId, decimal? maxPrice, string? sortBy, int page = 1)
    {
        int pageSize = 8;

        ViewBag.Categories = await _context.Categories.AsNoTracking().ToListAsync();
        ViewBag.CurrentSearch = search;
        ViewBag.CurrentCategory = categoryId;
        ViewBag.MaxPrice = maxPrice ?? 5000;
        ViewBag.SortBy = sortBy;

        var favKey = $"Group5_Favs_{User.Identity?.Name ?? "guest"}";
        var favJson = HttpContext.Session.GetString(favKey);
        ViewBag.FavoriteIds = string.IsNullOrEmpty(favJson)
            ? new List<int>()
            : JsonSerializer.Deserialize<List<int>>(favJson)!;

        var query = _context.Products.Include(p => p.Category).AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(p => p.Name.Contains(search));

        if (categoryId.HasValue && categoryId > 0)
            query = query.Where(p => p.CategoryId == categoryId);

        if (maxPrice.HasValue && maxPrice > 0)
            query = query.Where(p => p.Price <= maxPrice.Value);

        query = sortBy switch
        {
            "price_asc" => query.OrderBy(p => p.Price),
            "price_desc" => query.OrderByDescending(p => p.Price),
            _ => query.OrderByDescending(p => p.Id)
        };

        int totalItems = await query.CountAsync();
        ViewBag.TotalItems = totalItems;
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = (int)Math.Ceiling(totalItems / (double)pageSize);

        var products = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return View(products);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddToCart(int productId, int quantity = 1)
    {
        var product = await _context.Products.FindAsync(productId);
        if (product == null) return NotFound();

        var qty = Math.Max(1, quantity);
        var cart = GetCart();
        var existing = cart.FirstOrDefault(c => c.ProductId == product.Id);

        if (existing != null)
            existing.Quantity += qty;
        else
            cart.Add(new CartItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                Price = product.Price,
                Quantity = qty
            });

        SaveCart(cart);
        TempData["Success"] = $"{product.Name} added to cart.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BuyNow(int productId, int quantity = 1)
    {
        var product = await _context.Products.FindAsync(productId);
        if (product == null) return NotFound();

        var qty = Math.Max(1, quantity);
        var buyNowItems = new List<CartItem>
        {
            new CartItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                Price = product.Price,
                Quantity = qty
            }
        };

        HttpContext.Session.SetString(BuyNowKey, JsonSerializer.Serialize(buyNowItems));
        return RedirectToAction("Checkout", "Orders", new { mode = "buynow" });
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var product = await _context.Products
            .Include(p => p.Category)
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id);

        return product == null ? NotFound() : View(product);
    }
}
