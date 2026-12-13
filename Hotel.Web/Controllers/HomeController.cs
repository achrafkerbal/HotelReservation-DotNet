using Hotel.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Web.Controllers;

public class HomeController : Controller
{
    private readonly HotelDbContext _db;

    public HomeController(HotelDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var types = await _db.TypesChambre
            .Include(t => t.Images)
            .OrderBy(t => t.TarifNuit)
            .ToListAsync();
        return View(types);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View();
}
