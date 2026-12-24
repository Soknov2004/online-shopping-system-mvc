using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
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

    public OrdersController(AppDbContext context) => _context = context;

    private bool IsCurrentUserAdmin() =>
        User.IsInRole("Admin") ||
        User.Claims.Any(c => (c.Type == ClaimTypes.Role || c.Type == "role") && c.Value == "Admin");

    private List<CartItem> GetCart()
    {
        var json = HttpContext.Session.GetString(CartKey);
        return string.IsNullOrEmpty(json) ? new List<CartItem>() : JsonSerializer.Deserialize<List<CartItem>>(json)!;
    }

    private List<CartItem> GetCheckoutItems(string? mode)
    {
        if (string.Equals(mode, "buynow", StringComparison.OrdinalIgnoreCase))
        {
            var json = HttpContext.Session.GetString(BuyNowKey);
            return string.IsNullOrEmpty(json) ? new List<CartItem>() : JsonSerializer.Deserialize<List<CartItem>>(json)!;
        }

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
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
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

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!IsCurrentUserAdmin() && order.UserId != userId)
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
        var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == id);
        if (order == null) return NotFound();

        order.Status = status;
        if (!string.IsNullOrWhiteSpace(paymentStatus))
            order.PaymentStatus = paymentStatus;

        await _context.SaveChangesAsync();
        TempData["Success"] = $"Order #{order.Id} updated to {order.Status}.";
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
        return View(new Order());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(Order order, string? mode = null)
    {
        var normalizedMode = string.Equals(mode, "buynow", StringComparison.OrdinalIgnoreCase) ? "buynow" : "cart";
        var items = GetCheckoutItems(normalizedMode);
        if (!items.Any()) return RedirectToAction("Index", "Shop");

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return Challenge();

        if (!ModelState.IsValid)
        {
            ViewBag.Cart = items;
            ViewBag.Total = items.Sum(c => c.SubTotal);
            ViewBag.CheckoutMode = normalizedMode;
            return View(order);
        }

        order.UserId = userId;
        order.OrderDate = DateTime.Now;
        order.TotalAmount = items.Sum(c => c.SubTotal);
        order.PaymentMethod = string.IsNullOrWhiteSpace(order.PaymentMethod) ? "COD" : order.PaymentMethod;

        foreach (var item in items)
        {
            order.OrderItems.Add(new OrderItem
            {
                ProductId = item.ProductId,
                Quantity = item.Quantity,
                UnitPrice = item.Price
            });

            var product = await _context.Products.FindAsync(item.ProductId);
            if (product != null && product.StockQuantity >= item.Quantity)
                product.StockQuantity -= item.Quantity;
        }

        if (order.PaymentMethod == "ABA_KHQR")
        {
            order.Status = "Pending Payment";
            order.PaymentStatus = "Pending";
        }
        else
        {
            order.PaymentMethod = "COD";
            order.Status = "Confirmed";
            order.PaymentStatus = "Pending COD";
        }

        _context.Orders.Add(order);
        await _context.SaveChangesAsync();

        HttpContext.Session.SetString(CheckoutModeKey, normalizedMode);

        if (order.PaymentMethod == "ABA_KHQR")
        {
            return RedirectToAction(nameof(PayWayCheckout), new { orderId = order.Id });
        }

        ClearCheckoutSession(normalizedMode);
        TempData["Success"] = $"Order #{order.Id} placed with Cash on Delivery!";
        return RedirectToAction(nameof(Details), new { id = order.Id });
    }

    [HttpGet]
    public async Task<IActionResult> PayWayCheckout(
        int orderId,
        [FromServices] IConfiguration config,
        [FromServices] IHttpClientFactory httpClientFactory)
    {
        var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId);
        if (order == null) return NotFound();

        var merchantId = (config["PayWay:MerchantId"] ?? "ec477539").Trim();
        var publicKey = (config["PayWay:PublicKey"] ?? "").Trim();
        var purchaseUrl = (config["PayWay:PurchaseUrl"]
            ?? "https://checkout-sandbox.payway.com.kh/api/payment-gateway/v1/payments/purchase").Trim();
        var currency = (config["PayWay:Currency"] ?? "USD").Trim().ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(order.TransactionId) || order.TransactionId.Contains("_"))
        {
            order.TransactionId = $"G5{order.Id}{DateTime.UtcNow:MMddHHmmss}";
            await _context.SaveChangesAsync();
        }

        var tranId = order.TransactionId;
        var reqTime = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
        var amount = currency == "KHR"
            ? Math.Round(order.TotalAmount, 0, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture)
            : order.TotalAmount.ToString("0.00", CultureInfo.InvariantCulture);

        var paymentOption = "abapay_khqr";
        var returnUrl = Url.Action(nameof(PayWayCallback), "Orders", new { orderId = order.Id }, Request.Scheme) ?? "";

        var rawHash = $"{reqTime}{merchantId}{tranId}{amount}{paymentOption}";
        var hash = ComputeHmacSha512(publicKey, rawHash);

        string? qrImage = null;
        string? qrString = null;
        string? apiError = null;

        try
        {
            var client = httpClientFactory.CreateClient();

            using var content = new MultipartFormDataContent
            {
                { new StringContent(reqTime), "req_time" },
                { new StringContent(merchantId), "merchant_id" },
                { new StringContent(tranId), "tran_id" },
                { new StringContent(amount), "amount" },
                { new StringContent(paymentOption), "payment_option" },
                { new StringContent(hash), "hash" }
            };

            var res = await client.PostAsync(purchaseUrl, content);
            var json = await res.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);

            if (doc.RootElement.TryGetProperty("qrImage", out var qrEl))
                qrImage = qrEl.GetString();

            if (doc.RootElement.TryGetProperty("qrString", out var qrStrEl))
                qrString = qrStrEl.GetString();

            if (string.IsNullOrWhiteSpace(qrImage) && string.IsNullOrWhiteSpace(qrString) &&
                doc.RootElement.TryGetProperty("status", out var st) &&
                st.TryGetProperty("message", out var msg))
            {
                apiError = msg.GetString();
            }
        }
        catch (Exception ex)
        {
            apiError = ex.Message;
        }

        ViewBag.QrImage = qrImage;
        ViewBag.QrString = qrString;
        ViewBag.ApiError = apiError;
        ViewBag.TranId = tranId;
        ViewBag.Amount = amount;
        ViewBag.Currency = currency;
        ViewBag.PurchaseUrl = purchaseUrl;
        ViewBag.MerchantId = merchantId;
        ViewBag.ReqTime = reqTime;
        ViewBag.PaymentOption = paymentOption;
        ViewBag.ReturnUrl = returnUrl;
        ViewBag.Hash = hash;

        return View(order);
    }

    [HttpGet]
    public async Task<IActionResult> CheckPaymentStatus(int orderId)
    {
        var order = await _context.Orders
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order == null) return NotFound();

        var isPaid = string.Equals(order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase);
        return Json(new { isPaid, status = order.PaymentStatus });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmSandboxPayment(int orderId, bool scannedConfirmed = false)
    {
        var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId);
        if (order == null) return NotFound();

        if (!scannedConfirmed)
        {
            TempData["Error"] = "Please confirm that you have scanned/completed the KHQR payment first.";
            return RedirectToAction(nameof(PayWayCheckout), new { orderId });
        }

        order.PaymentStatus = "Paid";
        order.Status = "Completed";
        await _context.SaveChangesAsync();

        var mode = HttpContext.Session.GetString(CheckoutModeKey);
        ClearCheckoutSession(mode);
        TempData["Success"] = $"Order #{order.Id} verified and paid (Sandbox Demo).";
        return RedirectToAction(nameof(Details), new { id = order.Id });
    }

    [HttpGet]
    public async Task<IActionResult> PayWayCallback(int orderId, bool demo = false)
    {
        var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId);
        if (order == null) return NotFound();

        if (demo)
        {
            order.PaymentStatus = "Paid";
            order.Status = "Completed";
            await _context.SaveChangesAsync();

            var mode = HttpContext.Session.GetString(CheckoutModeKey);
            ClearCheckoutSession(mode);
            TempData["Success"] = $"Order #{order.Id} marked as Paid (Demo Sandbox Mode)!";
        }

        return RedirectToAction(nameof(Details), new { id = order.Id });
    }

    private static string ComputeHmacSha512(string key, string raw)
    {
        var bytes = HMACSHA512.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(raw));
        return Convert.ToBase64String(bytes);
    }
}
