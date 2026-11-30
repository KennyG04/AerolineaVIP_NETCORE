using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MongoDB.Driver;

namespace MoldeMVC_Core.Controllers;

/// <summary>
/// Pantalla 21: Consultas y Reportes Administrativos (ocupación por vuelo/ruta y actividad comercial).
/// </summary>
[Authorize(Policy = "GestionAdministrativa")]
public class ReportesController : Controller
{
    private readonly MongoDbContext _mongo;

    public ReportesController(MongoDbContext mongo)
    {
        _mongo = mongo;
    }

    // GET: Reportes
    public async Task<IActionResult> Index(DateTime? fechaDesde, DateTime? fechaHasta, string? rutaId)
    {
        var fb = Builders<Vuelo>.Filter;
        var filter = FilterDefinition<Vuelo>.Empty;

        if (fechaDesde.HasValue)
        {
            filter &= fb.Gte(v => v.FechaOperacion, DateTime.SpecifyKind(fechaDesde.Value.Date, DateTimeKind.Utc));
        }

        if (fechaHasta.HasValue)
        {
            filter &= fb.Lt(v => v.FechaOperacion, DateTime.SpecifyKind(fechaHasta.Value.Date.AddDays(1), DateTimeKind.Utc));
        }

        if (!string.IsNullOrWhiteSpace(rutaId))
        {
            filter &= fb.Eq(v => v.Ruta.RutaId, rutaId);
        }

        var vuelos = await _mongo.Vuelos
            .Find(filter)
            .SortByDescending(v => v.FechaOperacion)
            .ThenBy(v => v.Frecuencia.HoraSalida)
            .ToListAsync();

        var asignaciones = await _mongo.Asignaciones.Find(FilterDefinition<ReservaPasajeroVuelo>.Empty).ToListAsync();
        var compras = await _mongo.Compras.Find(FilterDefinition<Compra>.Empty).ToListAsync();
        var reservas = await _mongo.Reservas.Find(FilterDefinition<Reserva>.Empty).ToListAsync();
        var rutas = await _mongo.Rutas.Find(FilterDefinition<Ruta>.Empty).SortBy(r => r.IdSql).ToListAsync();

        // Ocupación detallada por vuelo
        var ocupadosPorVuelo = new Dictionary<string, int>();
        var confirmadosPorVuelo = new Dictionary<string, int>();
        var checkInPorVuelo = new Dictionary<string, int>();
        var ingresosPorVuelo = new Dictionary<string, decimal>();

        foreach (var v in vuelos)
        {
            var asigsVuelo = asignaciones.Where(a => a.VueloId == v.Id).ToList();
            ocupadosPorVuelo[v.Id] = asigsVuelo.Count(a => a.OcupaInventario);
            confirmadosPorVuelo[v.Id] = asigsVuelo.Count(a => a.Estado == "CONFIRMADA");
            checkInPorVuelo[v.Id] = asigsVuelo.Count(a => a.CheckInCompletado);
            ingresosPorVuelo[v.Id] = asigsVuelo.Where(a => a.Estado == "CONFIRMADA").Sum(a => a.ImporteTramo);
        }

        // Resumen por ruta
        var resumenRutas = vuelos
            .Where(v => v.Estado != "CANCELADO")
            .GroupBy(v => v.RutaCorta)
            .ToDictionary(
                g => g.Key,
                g => (
                    TotalVuelos: g.Count(),
                    Capacidad: g.Sum(v => v.CapacidadTotal),
                    Ocupados: g.Sum(v => ocupadosPorVuelo.TryGetValue(v.Id, out var c) ? c : 0),
                    IngresosConfirmados: g.Sum(v => ingresosPorVuelo.TryGetValue(v.Id, out var ing) ? ing : 0m)
                ));

        // Resumen comercial por marca de tarjeta (pagos aprobados)
        var pagosAprobados = compras.SelectMany(c => c.Pagos).Where(p => p.Estado == "APROBADO").ToList();
        var ingresosPorMarca = pagosAprobados
            .GroupBy(p => p.MarcaTarjeta)
            .ToDictionary(g => g.Key, g => (Cantidad: g.Count(), Monto: g.Sum(p => p.Importe)));

        ViewBag.RutasFiltro = new SelectList(rutas, "Id", "DescripcionRuta", rutaId);
        ViewBag.FechaDesde = fechaDesde?.ToString("yyyy-MM-dd");
        ViewBag.FechaHasta = fechaHasta?.ToString("yyyy-MM-dd");

        ViewBag.OcupadosPorVuelo = ocupadosPorVuelo;
        ViewBag.ConfirmadosPorVuelo = confirmadosPorVuelo;
        ViewBag.CheckInPorVuelo = checkInPorVuelo;
        ViewBag.IngresosPorVuelo = ingresosPorVuelo;
        ViewBag.ResumenRutas = resumenRutas;
        ViewBag.IngresosPorMarca = ingresosPorMarca;

        ViewBag.TotalComprasPagadas = compras.Count(c => c.Estado == "PAGADA");
        ViewBag.TotalComprasPendientes = compras.Count(c => c.Estado == "PENDIENTE");
        ViewBag.TotalComprasAnuladas = compras.Count(c => c.Estado == "ANULADA");
        ViewBag.MontoTotalPagado = compras.Where(c => c.Estado == "PAGADA").Sum(c => c.Importe);
        ViewBag.TotalReservas = reservas.Count;
        ViewBag.ReservasConfirmadas = reservas.Count(r => r.Estado == "CONFIRMADA");

        return View(vuelos);
    }
}
