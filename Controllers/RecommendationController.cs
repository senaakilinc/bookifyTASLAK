using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MyMvcProject.Data;
using MyMvcProject.Models;
using MyMvcProject.Services;
using System.Security.Claims;

namespace MyMvcProject.Controllers;

public class RecommendationController : Controller
{
    private const string SessionKeySelectedMoods = "SelectedMoodIds";

    private readonly ApplicationDbContext _context;
    private readonly IMoodCatalogProvider _moodCatalogProvider;
    private readonly IRecommendationService _recommendationService;

    // TEK CONSTRUCTOR - HEPSÝNÝ BURAYA ALIYORUZ
    public RecommendationController(
        ApplicationDbContext context,
        IMoodCatalogProvider moodCatalogProvider,
        IRecommendationService recommendationService)
    {
        _context = context;
        _moodCatalogProvider = moodCatalogProvider;
        _recommendationService = recommendationService;
    }

    [HttpGet]
    public IActionResult Index()
    {
        var selected = GetSelectedMoodsFromSession();
        var vm = BuildViewModel(selected, null, null, null);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Recommend(RecommendationViewModel model)
    {
        model.SelectedMoodIds = model.SelectedMoodIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();

        if (!model.SelectedMoodIds.Any())
        {
            ModelState.AddModelError(nameof(model.SelectedMoodIds), "Please select at least one mood.");
        }

        if (model.SelectedMoodIds.Count > 3)
        {
            ModelState.AddModelError(nameof(model.SelectedMoodIds), "You can select at most 3 moods.");
        }

        if (!ModelState.IsValid)
        {
            var invalidVm = BuildViewModel(
                model.SelectedMoodIds,
                null,
                null,
                "Please fix the validation errors and try again.");
            return View("Index", invalidVm);
        }

        SaveSelectedMoodsToSession(model.SelectedMoodIds);

        var songResults = _recommendationService.RecommendSongs(model.SelectedMoodIds, 5);
        var bookResult = _recommendationService.RecommendBook(model.SelectedMoodIds);

        string? message = null;
        if (!songResults.Any() && (bookResult == null || bookResult.Score <= 0))
        {
            message = "No recommendations were found for this mood combination. Please try different moods.";
        }

        var vm = BuildViewModel(model.SelectedMoodIds, songResults, bookResult, message);

        return View("Index", vm);
    }

    [HttpPost]
    public async Task<IActionResult> AddToFavorites([FromBody] FavoriteRequest request)
    {
        try
        {
            // Zaten favorilerde mi kontrol et
            var alreadyFavorite = await _context.Favorites
                .AnyAsync(f => f.BookId == request.BookId);

            if (alreadyFavorite)
            {
                return Json(new { success = false, message = "Book is already in favorites." });
            }

            var favorite = new Favorite
            {
                BookId = request.BookId,
                BookTitle = request.Title,
                BookAuthor = request.Author,
                AddedDate = DateTime.Now
            };

            _context.Favorites.Add(favorite);
            await _context.SaveChangesAsync();

            return Json(new { success = true });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = ex.Message });
        }
    }

    public class FavoriteRequest
    {
        public string BookId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Author { get; set; } = string.Empty;
    }

    [HttpGet]
    public async Task<IActionResult> Favorites()
    {
        var favorites = await _context.Favorites
            .OrderByDescending(f => f.AddedDate)
            .ToListAsync();

        return View(favorites);
    }

    [HttpGet]
    public async Task<IActionResult> TestBooks()
    {
        var books = await _context.Books.ToListAsync();
        return Json(new
        {
            count = books.Count,
            books = books.Select(b => new { b.Id, b.Title, b.Author })
        });
    }

    private RecommendationViewModel BuildViewModel(
        List<string> selectedMoodIds,
        List<SongResult>? songResults,
        BookResult? bookResult,
        string? message)
    {
        var allMoods = _moodCatalogProvider.GetAll();

        var moodOptions = allMoods
            .Select(m => new MoodOptionViewModel
            {
                Id = m.Id,
                DisplayName = m.DisplayName,
                Description = m.Description,
                IsSelected = selectedMoodIds.Contains(m.Id)
            })
            .ToList();

        return new RecommendationViewModel
        {
            Moods = moodOptions,
            SelectedMoodIds = selectedMoodIds,
            SongResults = songResults ?? new List<SongResult>(),
            BookResult = bookResult,
            ValidationMessage = message
        };
    }

    private List<string> GetSelectedMoodsFromSession()
    {
        var json = HttpContext.Session.GetString(SessionKeySelectedMoods);
        if (string.IsNullOrEmpty(json))
        {
            return new List<string>();
        }

        try
        {
            return System.Text.Json.JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }

    private void SaveSelectedMoodsToSession(List<string> moods)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(moods);
        HttpContext.Session.SetString(SessionKeySelectedMoods, json);
    }
}