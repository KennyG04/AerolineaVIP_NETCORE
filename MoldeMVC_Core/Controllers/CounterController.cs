using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Services;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MoldeMVC_Core.Controllers;

/// <summary>
/// Pantalla 20 (MOD-09): Asistencia operativa para empleados de Counter con trazabilidad
/// de operaciones permitidas (búsqueda asistida, cobros, check-in y manifiestos).
/// </summary>
[Authorize(Policy = "OperacionCounter")]
public class CounterController : Controller
{
    private readonly MongoDbContext _mongo;
    private readonly ReglasNegocioService _reglas;

    public CounterController(MongoDbContext mongo, ReglasNegocioService reglas)
    {
        _mongo = mongo;
        _reglas = reglas;
    }

    // GET: Counter
    public async Task<IActionResult> Index(string? busqueda)
    {
        var reservasEncontradas = new List<Reserva>();
        var pasajerosEncontrados = new List<Pasajero>();

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var term = busqueda.Trim();
            var regex = new BsonRegularExpression(term, "i");

            reservasEncontradas = await _mongo.Reservas
                .Find(Builders<Reserva>.Filter.Regex(r => r.CodigoReserva, regex))
                .SortByDescending(r => r.FechaCreacion)
                .ToListAsync();

            pasajerosEncontrados = await _mongo.Pasajeros
                .Find(Builders<Pasajero>.Filter.Or(
                    Builders<Pasajero>.Filter.Regex(p => p.NumeroDocumento, regex),
                    Builders<Pasajero>.Filter.Regex(p => p.Nombres, regex),
                    Builders<Pasajero>.Filter.Regex(p => p.Apellidos, regex)))
                .SortBy(p => p.Apellidos)
                .ToListAsync();

            if (pasajerosEncontrados.Count > 0)
            {
                var pIds = pasajerosEncontrados.Select(p => p.Id).ToList();
                var asigs = await _mongo.Asignaciones.Find(a => pIds.Contains(a.PasajeroId)).ToListAsync();
                var resIds = asigs.Select(a => a.ReservaId).Distinct().ToList();
                if (resIds.Count > 0)
                {
                    var resPorPax = await _mongo.Reservas.Find(r => resIds.Contains(r.Id)).ToListAsync();
                    foreach (var r in resPorPax)
                    {
                        if (!reservasEncontradas.Any(x => x.Id == r.Id))
                        {
                            reservasEncontradas.Add(r);
                        }
                    }
                }
            }
        }
        else
        {
            reservasEncontradas = await _mongo.Reservas
                .Find(r => r.Estado == "PENDIENTE" || r.Estado == "CONFIRMADA")
                .SortByDescending(r => r.FechaCreacion)
                .Limit(15)
                .ToListAsync();
        }

        var vuelosActivos = await _mongo.Vuelos
            .Find(v => v.Estado == "PROGRAMADO" || v.Estado == "CONFIRMADO")
            .SortBy(v => v.FechaOperacion)
            .ThenBy(v => v.Frecuencia.HoraSalida)
            .ToListAsync();

        var ocupacionPorVuelo = new Dictionary<string, int>();
        foreach (var v in vuelosActivos)
        {
            ocupacionPorVuelo[v.Id] = await _reglas.ContarAsientosOcupadosAsync(v.Id);
        }

        // Trazabilidad operativa reciente en mostrador (consultada desde asignaciones y compras reales)
        var ultimosCheckIns = await _mongo.Asignaciones
            .Find(a => a.CheckIn != null)
            .SortByDescending(a => a.CheckIn!.FechaRegistro)
            .Limit(6)
            .ToListAsync();

        var ultimasCompras = await _mongo.Compras
            .Find(FilterDefinition<Compra>.Empty)
            .SortByDescending(c => c.FechaCompra)
            .Limit(6)
            .ToListAsync();

        ViewBag.Busqueda = busqueda;
        ViewBag.PasajerosEncontrados = pasajerosEncontrados;
        ViewBag.VuelosActivos = vuelosActivos;
        ViewBag.OcupacionPorVuelo = ocupacionPorVuelo;
        ViewBag.UltimosCheckIns = ultimosCheckIns;
        ViewBag.UltimasCompras = ultimasCompras;
        ViewBag.OperadorCounter = User.Identity?.Name ?? "Counter";

        return View(reservasEncontradas);
    }

    // GET: Counter/Manifiesto/vueloId
    public async Task<IActionResult> Manifiesto(string? vueloId)
    {
        var vuelos = await _mongo.Vuelos
            .Find(v => v.Estado != "CANCELADO")
            .SortByDescending(v => v.FechaOperacion)
            .ThenBy(v => v.Frecuencia.HoraSalida)
            .ToListAsync();

        var vueloSeleccionado = !string.IsNullOrWhiteSpace(vueloId)
            ? vuelos.FirstOrDefault(v => v.Id == vueloId)
            : vuelos.FirstOrDefault(v => v.Estado is "CONFIRMADO" or "PROGRAMADO") ?? vuelos.FirstOrDefault();

        var asignaciones = new List<ReservaPasajeroVuelo>();
        var pasajerosDict = new Dictionary<string, Pasajero>();
        var reservasDict = new Dictionary<string, Reserva>();

        if (vueloSeleccionado != null)
        {
            asignaciones = await _mongo.Asignaciones
                .Find(a => a.VueloId == vueloSeleccionado.Id && (a.Estado == "CONFIRMADA" || a.Estado == "PENDIENTE"))
                .SortBy(a => a.NumeroAsiento)
                .ToListAsync();

            var pIds = asignaciones.Select(a => a.PasajeroId).Distinct().ToList();
            var rIds = asignaciones.Select(a => a.ReservaId).Distinct().ToList();

            if (pIds.Count > 0)
            {
                var pList = await _mongo.Pasajeros.Find(p => pIds.Contains(p.Id)).ToListAsync();
                pasajerosDict = pList.ToDictionary(p => p.Id, p => p);
            }
            if (rIds.Count > 0)
            {
                var rList = await _mongo.Reservas.Find(r => rIds.Contains(r.Id)).ToListAsync();
                reservasDict = rList.ToDictionary(r => r.Id, r => r);
            }
        }

        ViewBag.Vuelos = vuelos;
        ViewBag.VueloSeleccionado = vueloSeleccionado;
        ViewBag.PasajerosDict = pasajerosDict;
        ViewBag.ReservasDict = reservasDict;

        return View(asignaciones);
    }
}
