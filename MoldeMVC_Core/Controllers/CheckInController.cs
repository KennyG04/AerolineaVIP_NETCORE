using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Services;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MoldeMVC_Core.Controllers;

/// <summary>
/// Pantalla 15 (MOD-07): Módulo de Check-in con validaciones estrictas en servidor:
/// reserva pagada/confirmada, titularidad correcta, ventana temporal habilitada y prevención de duplicados.
/// </summary>
[Authorize(Policy = "AccesoPasajero")]
public class CheckInController : Controller
{
    private readonly MongoDbContext _mongo;
    private readonly ReglasNegocioService _reglas;

    public CheckInController(MongoDbContext mongo, ReglasNegocioService reglas)
    {
        _mongo = mongo;
        _reglas = reglas;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    private bool EsStaff => User.IsInRole(IdentitySeeder.RolSuperusuario)
        || User.IsInRole(IdentitySeeder.RolAdministrador)
        || User.IsInRole(IdentitySeeder.RolCounter);

    // GET: CheckIn
    public async Task<IActionResult> Index(string? codigoReserva)
    {
        var fb = Builders<Reserva>.Filter;
        var filter = fb.Eq(r => r.Estado, "CONFIRMADA");

        if (!EsStaff)
        {
            filter &= fb.Eq(r => r.UsuarioId, CurrentUserId);
        }

        if (!string.IsNullOrWhiteSpace(codigoReserva))
        {
            filter &= fb.Regex(r => r.CodigoReserva, new BsonRegularExpression(codigoReserva.Trim(), "i"));
        }

        var reservas = await _mongo.Reservas
            .Find(filter)
            .SortByDescending(r => r.FechaCreacion)
            .ToListAsync();

        var reservaIds = reservas.Select(r => r.Id).ToList();
        var asignaciones = reservaIds.Count > 0
            ? await _mongo.Asignaciones.Find(a => reservaIds.Contains(a.ReservaId) && a.Estado == "CONFIRMADA").ToListAsync()
            : new List<ReservaPasajeroVuelo>();

        ViewBag.CompletadosPorReserva = asignaciones
            .GroupBy(a => a.ReservaId)
            .ToDictionary(g => g.Key, g => g.Count(a => a.CheckInCompletado));
        ViewBag.TotalTramosPorReserva = asignaciones
            .GroupBy(a => a.ReservaId)
            .ToDictionary(g => g.Key, g => g.Count());
        ViewBag.CodigoReserva = codigoReserva;

        return View(reservas);
    }

    // GET: CheckIn/Realizar/reservaId
    public async Task<IActionResult> Realizar(string? reservaId)
    {
        if (string.IsNullOrWhiteSpace(reservaId)) return NotFound();

        var reserva = await _mongo.Reservas.Find(r => r.Id == reservaId).FirstOrDefaultAsync();
        if (reserva == null) return NotFound();

        if (!EsStaff && reserva.UsuarioId != CurrentUserId) return Forbid();

        var asignaciones = await _mongo.Asignaciones
            .Find(a => a.ReservaId == reservaId)
            .SortBy(a => a.IdSql)
            .ToListAsync();

        var vueloIds = asignaciones.Select(a => a.VueloId).Distinct().ToList();
        var pasajeroIds = asignaciones.Select(a => a.PasajeroId).Distinct().ToList();

        var vuelos = vueloIds.Count > 0
            ? await _mongo.Vuelos.Find(v => vueloIds.Contains(v.Id)).ToListAsync()
            : new List<Vuelo>();
        var pasajeros = pasajeroIds.Count > 0
            ? await _mongo.Pasajeros.Find(p => pasajeroIds.Contains(p.Id)).ToListAsync()
            : new List<Pasajero>();

        var vuelosDict = vuelos.ToDictionary(v => v.Id, v => v);
        var elegibilidad = new Dictionary<string, (bool EsElegible, string Motivo)>();

        foreach (var asig in asignaciones)
        {
            if (vuelosDict.TryGetValue(asig.VueloId, out var vuelo))
            {
                bool validarVentana = vuelo.FechaOperacion.Date >= DateTime.UtcNow.Date;
                elegibilidad[asig.Id] = _reglas.ValidarElegibilidadCheckIn(
                    reserva, vuelo, asig,
                    usuarioSolicitanteId: CurrentUserId,
                    esStaff: EsStaff,
                    ahoraUtc: validarVentana ? DateTime.UtcNow : null,
                    validarVentanaTemporal: validarVentana);
            }
            else
            {
                elegibilidad[asig.Id] = (EsElegible: false, Motivo: "Vuelo asociado no encontrado.");
            }
        }

        ViewBag.Asignaciones = asignaciones;
        ViewBag.VuelosDict = vuelosDict;
        ViewBag.PasajerosDict = pasajeros.ToDictionary(p => p.Id, p => p);
        ViewBag.Elegibilidad = elegibilidad;

        return View(reserva);
    }

    // POST: CheckIn/Confirmar
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirmar(string asignacionId)
    {
        var asignacion = await _mongo.Asignaciones.Find(a => a.Id == asignacionId).FirstOrDefaultAsync();
        if (asignacion == null) return NotFound();

        var reserva = await _mongo.Reservas.Find(r => r.Id == asignacion.ReservaId).FirstOrDefaultAsync();
        var vuelo = await _mongo.Vuelos.Find(v => v.Id == asignacion.VueloId).FirstOrDefaultAsync();
        if (reserva == null || vuelo == null) return NotFound();

        if (!EsStaff && reserva.UsuarioId != CurrentUserId) return Forbid();

        bool validarVentana = vuelo.FechaOperacion.Date >= DateTime.UtcNow.Date;
        var validacion = _reglas.ValidarElegibilidadCheckIn(
            reserva, vuelo, asignacion,
            usuarioSolicitanteId: CurrentUserId,
            esStaff: EsStaff,
            ahoraUtc: validarVentana ? DateTime.UtcNow : null,
            validarVentanaTemporal: validarVentana);

        if (!validacion.EsElegible)
        {
            TempData["Error"] = validacion.Motivo;
            return RedirectToAction(nameof(Realizar), new { reservaId = reserva.Id });
        }

        var nuevoCheckIn = new CheckIn
        {
            IdSql = await _mongo.GetNextCheckInIdAsync(),
            FechaRegistro = DateTime.UtcNow,
            Estado = "COMPLETADO"
        };

        await _mongo.Asignaciones.UpdateOneAsync(
            a => a.Id == asignacionId,
            Builders<ReservaPasajeroVuelo>.Update.Set(a => a.CheckIn, nuevoCheckIn));

        TempData["Success"] = $"Check-in completado correctamente para el vuelo {vuelo.CodigoVuelo} (Asiento {asignacion.CodigoAsiento}).";
        return RedirectToAction(nameof(PaseAbordar), new { asignacionId });
    }

    // POST: CheckIn/Anular
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "OperacionCounter")]
    public async Task<IActionResult> Anular(string asignacionId)
    {
        var asignacion = await _mongo.Asignaciones.Find(a => a.Id == asignacionId).FirstOrDefaultAsync();
        if (asignacion == null) return NotFound();

        if (asignacion.CheckIn == null)
        {
            TempData["Error"] = "No existe check-in registrado para anular.";
            return RedirectToAction(nameof(Realizar), new { reservaId = asignacion.ReservaId });
        }

        await _mongo.Asignaciones.UpdateOneAsync(
            a => a.Id == asignacionId,
            Builders<ReservaPasajeroVuelo>.Update.Set(a => a.CheckIn!.Estado, "ANULADO"));

        TempData["Success"] = "Check-in anulado desde mostrador.";
        return RedirectToAction(nameof(Realizar), new { reservaId = asignacion.ReservaId });
    }

    // GET: CheckIn/PaseAbordar/asignacionId
    public async Task<IActionResult> PaseAbordar(string? asignacionId)
    {
        if (string.IsNullOrWhiteSpace(asignacionId)) return NotFound();

        var asignacion = await _mongo.Asignaciones.Find(a => a.Id == asignacionId).FirstOrDefaultAsync();
        if (asignacion == null || !asignacion.CheckInCompletado) return NotFound();

        var reserva = await _mongo.Reservas.Find(r => r.Id == asignacion.ReservaId).FirstOrDefaultAsync();
        var vuelo = await _mongo.Vuelos.Find(v => v.Id == asignacion.VueloId).FirstOrDefaultAsync();
        var pasajero = await _mongo.Pasajeros.Find(p => p.Id == asignacion.PasajeroId).FirstOrDefaultAsync();
        if (reserva == null || vuelo == null || pasajero == null) return NotFound();

        if (!EsStaff && reserva.UsuarioId != CurrentUserId) return Forbid();

        ViewBag.Reserva = reserva;
        ViewBag.Vuelo = vuelo;
        ViewBag.Pasajero = pasajero;

        return View(asignacion);
    }
}
