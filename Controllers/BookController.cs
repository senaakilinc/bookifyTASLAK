using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MyMvcProject.Data;
using MyMvcProject.Models;
using MyMvcProject.Services;

namespace MyMvcProject.Controllers;

public class BookController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IRecommendationService _recommendationService;
    private readonly ILogger<BookController> _logger;

    public BookController(
        ApplicationDbContext context,
        IRecommendationService recommendationService,
        ILogger<BookController> logger)
    {
        _context = context;
        _recommendationService = recommendationService;
        _logger = logger;
    }

    public async Task<IActionResult> Details(int id)
    {
        var book = await _recommendationService.GetBookByIdAsync(id);

        if (book == null)
        {
            return NotFound();
        }
        return View(book);
    }

    [HttpPost]
    public IActionResult AddToFavorites(int bookId)
    {
        var favorites = GetFavorites();

        if (!favorites.Contains(bookId))
        {
            favorites.Add(bookId);
            SaveFavorites(favorites);
            TempData["SuccessMessage"] = "Book added to favorites!";
        }
        else
        {
            TempData["InfoMessage"] = "This book is already in your favorites.";
        }
        return RedirectToAction("Details", new { id = bookId });
    }

    [HttpPost]
    public IActionResult RemoveFromFavorites(int bookId)
    {
        var favorites = GetFavorites();
        favorites.Remove(bookId);
        SaveFavorites(favorites);

        TempData["SuccessMessage"] = "Book removed from favorites.";

        return RedirectToAction("Favorites");
    }

    [HttpGet]
    public async Task<IActionResult> Favorites()
    {
        var favorites = await _context.Favorites
            .OrderByDescending(f => f.AddedDate)
            .ToListAsync();

        return View("~/Views/Recommendation/Favorites.cshtml", favorites);
    }

    private List<int> GetFavorites()
    {
        var favoritesJson = HttpContext.Session.GetString("Favorites");
        if (string.IsNullOrEmpty(favoritesJson))
        {
            return new List<int>();
        }
        try
        {
            return System.Text.Json.JsonSerializer.Deserialize<List<int>>(favoritesJson) ?? new List<int>();
        }
        catch
        {
            return new List<int>();
        }
    }

    private void SaveFavorites(List<int> favorites)
    {
        var favoritesJson = System.Text.Json.JsonSerializer.Serialize(favorites);
        HttpContext.Session.SetString("Favorites", favoritesJson);
    }
}