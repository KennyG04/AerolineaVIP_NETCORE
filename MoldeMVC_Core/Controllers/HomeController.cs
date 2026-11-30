using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MongoDB.Driver;

namespace MoldeMVC_Core.Controllers;

public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;
    private readonly MongoDbContext _mongo;

    public HomeController(ILogger<HomeController> logger, MongoDbContext mongo)
    {
        _logger = logger;
        _mongo = mongo;
    }

    // Pantalla 1: Inicio (Home/Index)
    public async Task<IActionResult> Index()
    {
        var aeropuertos = new List<Aeropuerto>();
        var rutas = new List<Ruta>();
        var aeronaves = new List<Aeronave>();
        var proximosVuelos = new List<Vuelo>();

        try
        {
            var aeroTask = _mongo.Aeropuertos.Find(a => a.Activo).SortBy(a => a.IdSql).ToListAsync();
            var rutasTask = _mongo.Rutas.Find(r => r.Activa).SortBy(r => r.IdSql).ToListAsync();
            var flotaTask = _mongo.Aeronaves.Find(FilterDefinition<Aeronave>.Empty).SortBy(a => a.IdSql).ToListAsync();
            var vuelosTask = _mongo.Vuelos
                .Find(v => v.Estado == "PROGRAMADO" || v.Estado == "CONFIRMADO")
                .SortBy(v => v.FechaOperacion)
                .ThenBy(v => v.Frecuencia.HoraSalida)
                .Limit(6)
                .ToListAsync();

            await Task.WhenAll(aeroTask, rutasTask, flotaTask, vuelosTask);

            aeropuertos = await aeroTask;
            rutas = await rutasTask;
            aeronaves = await flotaTask;
            proximosVuelos = await vuelosTask;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo consultar MongoDB para cargar la vista de inicio.");
            ViewBag.MongoAviso = "Conecte MongoDB (AerolineaVIP_MongoBD) y ejecute los scripts en database/ para visualizar datos en vivo.";
        }

        ViewBag.Aeropuertos = aeropuertos;
        ViewBag.Rutas = rutas;
        ViewBag.Aeronaves = aeronaves;

        return View(proximosVuelos);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        ViewData["RequestId"] = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
        return View();
    }
}
