using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OnlineShoppingSystem.Data;

namespace OnlineShoppingSystem.Controllers;

[Authorize]
public class FavoritesController : Controller
{
    private readonly AppDbContext _context;

    public FavoritesController(AppDbContext context) => _context = context;

    private string FavKey => $"Group5_Favs_{User.Identity?.Name ?? "guest"}";

    private List<int> GetFavorites()
    {
        var json = HttpContext.Session.GetString(FavKey);
        return string.IsNullOrEmpty(json) ? new List<int>() : JsonSerializer.Deserialize<List<int>>(json)!;
    }

    private void SaveFavorites(List<int> ids)
    {
        HttpContext.Session.SetString(FavKey, JsonSerializer.Serialize(ids.Distinct().ToList()));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Toggle(int productId)
    {
        var favs = GetFavorites();
        bool isFavorite;

        if (favs.Contains(productId))
        {
            favs.Remove(productId);
            isFavorite = false;
        }
        else
        {
            favs.Add(productId);
            isFavorite = true;
        }

        SaveFavorites(favs);
        return Json(new { isFavorite, count = favs.Count });
    }

    public async Task<IActionResult> Index()
    {
        var favIds = GetFavorites();
        var products = await _context.Products
            .Include(p => p.Category)
            .Where(p => favIds.Contains(p.Id))
            .AsNoTracking()
            .ToListAsync();

        return View(products);
    }
}
