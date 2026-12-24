using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OnlineShoppingSystem.Data;
using OnlineShoppingSystem.Models;

namespace OnlineShoppingSystem.Controllers;

[Authorize]
public class CartController : Controller
{
    private readonly AppDbContext _context;
    private const string CartKey = "Group5_Cart";
    private const string BuyNowKey = "Group5_BuyNow";

    public CartController(AppDbContext context) => _context = context;

    private List<CartItem> GetCart()
    {
        var json = HttpContext.Session.GetString(CartKey);
        return string.IsNullOrEmpty(json) ? new List<CartItem>() : JsonSerializer.Deserialize<List<CartItem>>(json)!;
    }

    private void SaveCart(List<CartItem> cart)
    {
        HttpContext.Session.SetString(CartKey, JsonSerializer.Serialize(cart));
    }

    public IActionResult Index() => View(GetCart());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddToCart(int productId, int quantity = 1)
    {
        if (quantity < 1) quantity = 1;

        var product = await _context.Products.FindAsync(productId);
        if (product == null || product.StockQuantity < quantity)
        {
            TempData["Error"] = "Product is out of stock!";
            return RedirectToAction("Index", "Shop");
        }

        var cart = GetCart();
        var item = cart.FirstOrDefault(c => c.ProductId == productId);
        if (item != null)
            item.Quantity += quantity;
        else
            cart.Add(new CartItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                Price = product.Price,
                Quantity = quantity,
                ImageUrl = product.ImageUrl
            });

        SaveCart(cart);
        TempData["Success"] = $"Added '{product.Name}' to cart!";
        return RedirectToAction("Index", "Shop");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BuyNow(int productId, int quantity = 1)
    {
        if (quantity < 1) quantity = 1;

        var product = await _context.Products.FindAsync(productId);
        if (product == null || product.StockQuantity < quantity)
        {
            TempData["Error"] = "Product is out of stock!";
            return RedirectToAction("Index", "Favorites");
        }

        var buyNowItems = new List<CartItem>
        {
            new CartItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                Price = product.Price,
                Quantity = quantity,
                ImageUrl = product.ImageUrl
            }
        };

        HttpContext.Session.SetString(BuyNowKey, JsonSerializer.Serialize(buyNowItems));
        return RedirectToAction("Checkout", "Orders", new { mode = "buynow" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult UpdateQuantity(int productId, int quantity)
    {
        var cart = GetCart();
        var item = cart.FirstOrDefault(c => c.ProductId == productId);
        if (item != null)
        {
            if (quantity <= 0) cart.Remove(item);
            else item.Quantity = quantity;
            SaveCart(cart);
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Remove(int productId)
    {
        var cart = GetCart();
        cart.RemoveAll(c => c.ProductId == productId);
        SaveCart(cart);
        return RedirectToAction(nameof(Index));
    }
}
