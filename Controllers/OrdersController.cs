using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OnlineShoppingSystem.Data;
using OnlineShoppingSystem.Models;

namespace OnlineShoppingSystem.Controllers;

[Authorize]
public class OrdersController : Controller
{
    private readonly AppDbContext _context;
    private const string CartKey = "Group5_Cart";
    private const string BuyNowKey = "Group5_BuyNow";
    private const string CheckoutModeKey = "Group5_CheckoutMode";

    private static readonly HashSet<string> AllowedOrderStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Pending Payment",
        "Confirmed",
        "Processing",
        "Shipped",
        "Completed",
        "Cancelled"
    };

    private static readonly HashSet<string> AllowedPaymentStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Pending COD",
        "Pending",
        "Paid",
        "Rejected"
    };

    public OrdersController(AppDbContext context) => _context = context;

    private string? GetCurrentUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier);

    private bool IsCurrentUserAdmin() =>
        User.IsInRole("Admin") ||
        User.Claims.Any(c => (c.Type == ClaimTypes.Role || c.Type == "role") && c.Value == "Admin");

    private bool CanAccessOrder(Order order, string? userId) =>
        IsCurrentUserAdmin() || (!string.IsNullOrWhiteSpace(userId) && order.UserId == userId);

    private static List<CartItem> DeserializeCart(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new List<CartItem>();

        try
        {
            return JsonSerializer.Deserialize<List<CartItem>>(json) ?? new List<CartItem>();
        }
        catch (JsonException)
        {
            return new List<CartItem>();
        }
    }

    private List<CartItem> GetCart() => DeserializeCart(HttpContext.Session.GetString(CartKey));

    private List<CartItem> GetCheckoutItems(string? mode)
    {
        if (string.Equals(mode, "buynow", StringComparison.OrdinalIgnoreCase))
            return DeserializeCart(HttpContext.Session.GetString(BuyNowKey));

        return GetCart();
    }

    private void ClearCheckoutSession(string? mode)
    {
        if (string.Equals(mode, "buynow", StringComparison.OrdinalIgnoreCase))
            HttpContext.Session.Remove(BuyNowKey);
        else
            HttpContext.Session.Remove(CartKey);

        HttpContext.Session.Remove(CheckoutModeKey);
    }

    public async Task<IActionResult> Index()
    {
        var userId = GetCurrentUserId();
        var isAdmin = IsCurrentUserAdmin();

        var query = _context.Orders
            .Include(o => o.OrderItems)
            .AsNoTracking()
            .AsQueryable();

        if (!isAdmin)
        {
            query = query.Where(o => !string.IsNullOrEmpty(userId) && o.UserId == userId);
        }

        var orders = await query
            .OrderByDescending(o => o.OrderDate)
            .ToListAsync();

        ViewBag.IsAdmin = isAdmin;
        return View(orders);
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var order = await _context.Orders
            .Include(o => o.OrderItems)
            .ThenInclude(oi => oi.Product)
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null) return NotFound();

        var userId = GetCurrentUserId();
        if (!CanAccessOrder(order, userId))
            return Forbid();

        ViewBag.IsAdmin = IsCurrentUserAdmin();
        ViewBag.IsPaid = string.Equals(order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase);
        return View(order);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, string status, string? paymentStatus = null)
    {
        if (!AllowedOrderStatuses.Contains(status))
        {
            TempData["Error"] = "Invalid order status.";
            return RedirectToAction(nameof(Index));
        }

        var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == id);
        if (order == null) return NotFound();

        order.Status = status;

        if (!string.IsNullOrWhiteSpace(paymentStatus))
        {
            if (!AllowedPaymentStatuses.Contains(paymentStatus))
            {
                TempData["Error"] = "Invalid payment status.";
                return RedirectToAction(nameof(Index));
            }
            order.PaymentStatus = paymentStatus;
        }
        else if (string.Equals(status, "Completed", StringComparison.OrdinalIgnoreCase))
        {
            order.PaymentStatus = "Paid";
        }

        await _context.SaveChangesAsync();
        TempData["Success"] = $"Order #{order.Id} updated to {order.Status} ({order.PaymentStatus}).";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult Checkout(string? mode = null)
    {
        var normalizedMode = string.Equals(mode, "buynow", StringComparison.OrdinalIgnoreCase) ? "buynow" : "cart";
        var items = GetCheckoutItems(normalizedMode);
        if (!items.Any())
        {
            TempData["Error"] = "Your shopping cart is empty!";
            return RedirectToAction("Index", "Shop");
        }

        ViewBag.Cart = items;
        ViewBag.Total = items.Sum(c => c.SubTotal);
        ViewBag.CheckoutMode = normalizedMode;
        return View(new Order { PaymentMethod = "COD" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(Order order, string? mode = null)
    {
        var normalizedMode = string.Equals(mode, "buynow", StringComparison.OrdinalIgnoreCase) ? "buynow" : "cart";
        var items = GetCheckoutItems(normalizedMode);
        if (!items.Any()) return RedirectToAction("Index", "Shop");

        var userId = GetCurrentUserId();
        if (string.IsNullOrWhiteSpace(userId))
            return Challenge();

        if (!ModelState.IsValid)
        {
            ViewBag.Cart = items;
            ViewBag.Total = items.Sum(c => c.SubTotal);
            ViewBag.CheckoutMode = normalizedMode;
            return View(order);
        }

        var productIds = items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _context.Products
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);

        var groupedItems = items
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToList();

        foreach (var entry in groupedItems)
        {
            if (!products.TryGetValue(entry.ProductId, out var product))
            {
                TempData["Error"] = "One of the products in your cart no longer exists.";
                return RedirectToAction("Index", "Shop");
            }

            if (product.StockQuantity < entry.Quantity)
            {
                TempData["Error"] = $"Insufficient stock for {product.Name} (available: {product.StockQuantity}).";
                return RedirectToAction(nameof(Checkout), new { mode = normalizedMode });
            }
        }

        var isKhrQr = string.Equals(order.PaymentMethod, "KHR_QR", StringComparison.OrdinalIgnoreCase);

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            order.UserId = userId;
            order.OrderDate = DateTime.Now;
            order.PaymentMethod = isKhrQr ? "KHR_QR" : "COD";

            decimal totalAmount = 0m;
            foreach (var entry in groupedItems)
            {
                var product = products[entry.ProductId];
                product.StockQuantity -= entry.Quantity;

                order.OrderItems.Add(new OrderItem
                {
                    ProductId = product.Id,
                    Quantity = entry.Quantity,
                    UnitPrice = product.Price
                });

                totalAmount += product.Price * entry.Quantity;
            }

            order.TotalAmount = totalAmount;

            if (isKhrQr)
            {
                order.Status = "Pending Payment";
                order.PaymentStatus = "Pending";
            }
            else
            {
                order.Status = "Confirmed";
                order.PaymentStatus = "Pending COD";
            }

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Could not complete your order. Please try again.";
            return RedirectToAction(nameof(Checkout), new { mode = normalizedMode });
        }

        HttpContext.Session.SetString(CheckoutModeKey, normalizedMode);

        if (isKhrQr)
            return RedirectToAction(nameof(KhrQrPayment), new { orderId = order.Id });

        ClearCheckoutSession(normalizedMode);
        TempData["Success"] = $"Order #{order.Id} placed with Cash on Delivery!";
        return RedirectToAction(nameof(Details), new { id = order.Id });
    }

    [HttpGet]
    public async Task<IActionResult> KhrQrPayment(int orderId)
    {
        var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId);
        if (order == null) return NotFound();

        if (!CanAccessOrder(order, GetCurrentUserId()))
            return Forbid();

        if (string.Equals(order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
            return RedirectToAction(nameof(Details), new { id = order.Id });

        return View(order);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmKhrPayment(int orderId, bool paidConfirmed = false)
    {
        var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId);
        if (order == null) return NotFound();

        if (!CanAccessOrder(order, GetCurrentUserId()))
            return Forbid();

        if (!paidConfirmed)
        {
            TempData["Error"] = "Please confirm that you have completed the KHR QR payment.";
            return RedirectToAction(nameof(KhrQrPayment), new { orderId });
        }

        order.PaymentStatus = "Paid";
        order.Status = "Completed";
        await _context.SaveChangesAsync();

        var mode = HttpContext.Session.GetString(CheckoutModeKey);
        ClearCheckoutSession(mode);

        TempData["Success"] = $"Order #{order.Id} paid via KHR QR Code!";
        return RedirectToAction(nameof(Details), new { id = order.Id });
    }
}
