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
/// Pantallas 11, 12 y 16 (MOD-06 Compras/Pagos y MOD-08 Comprobantes):
/// Pago simulado con estados APROBADO / RECHAZADO / PENDIENTE e idempotencia ante solicitudes repetidas.
/// </summary>
[Authorize(Policy = "AccesoPasajero")]
public class ComprasController : Controller
{
    private readonly MongoDbContext _mongo;
    private readonly ReglasNegocioService _reglas;

    public ComprasController(MongoDbContext mongo, ReglasNegocioService reglas)
    {
        _mongo = mongo;
        _reglas = reglas;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    private bool EsStaff => User.IsInRole(IdentitySeeder.RolSuperusuario)
        || User.IsInRole(IdentitySeeder.RolAdministrador)
        || User.IsInRole(IdentitySeeder.RolCounter);

    // GET: Compras (Administración / Counter)
    [Authorize(Policy = "OperacionCounter")]
    public async Task<IActionResult> Index(string? estado)
    {
        var filter = string.IsNullOrWhiteSpace(estado)
            ? FilterDefinition<Compra>.Empty
            : Builders<Compra>.Filter.Eq(c => c.Estado, estado);

        var compras = await _mongo.Compras
            .Find(filter)
            .SortByDescending(c => c.FechaCompra)
            .ToListAsync();

        var reservaIds = compras.Select(c => c.ReservaId).Distinct().ToList();
        var reservas = reservaIds.Count > 0
            ? await _mongo.Reservas.Find(r => reservaIds.Contains(r.Id)).ToListAsync()
            : new List<Reserva>();

        ViewBag.ReservasDict = reservas.ToDictionary(r => r.Id, r => r);
        ViewBag.EstadoFiltro = estado;
        return View(compras);
    }

    // GET: Compras/MisCompras (Cliente)
    public async Task<IActionResult> MisCompras()
    {
        var userId = CurrentUserId;
        var misReservas = await _mongo.Reservas.Find(r => r.UsuarioId == userId).ToListAsync();
        var reservaIds = misReservas.Select(r => r.Id).ToList();

        var compras = reservaIds.Count > 0
            ? await _mongo.Compras.Find(c => reservaIds.Contains(c.ReservaId)).SortByDescending(c => c.FechaCompra).ToListAsync()
            : new List<Compra>();

        ViewBag.ReservasDict = misReservas.ToDictionary(r => r.Id, r => r);
        return View(compras);
    }

    // Pantalla 11: GET Compras/Pagar/reservaId
    public async Task<IActionResult> Pagar(string? reservaId)
    {
        if (string.IsNullOrWhiteSpace(reservaId)) return NotFound();

        var reserva = await _mongo.Reservas.Find(r => r.Id == reservaId).FirstOrDefaultAsync();
        if (reserva == null) return NotFound();

        if (!EsStaff && reserva.UsuarioId != CurrentUserId) return Forbid();

        if (reserva.Estado == "CONFIRMADA")
        {
            var compraPagada = await _mongo.Compras.Find(c => c.ReservaId == reservaId && c.Estado == "PAGADA").FirstOrDefaultAsync();
            if (compraPagada != null)
            {
                return RedirectToAction(nameof(Confirmacion), new { id = compraPagada.Id });
            }
        }

        if (!reserva.PermitePago)
        {
            TempData["Error"] = $"La reserva {reserva.CodigoReserva} se encuentra en estado {reserva.Estado} y no admite pagos.";
            return RedirectToAction("Gestionar", "Reservas", new { id = reservaId });
        }

        await CargarCatalogosYDetallePagoAsync(reserva);
        ViewBag.ClaveIdempotencia = Guid.NewGuid().ToString();
        return View(reserva);
    }

    // Pantalla 11: POST Compras/ProcesarPago (protegido contra solicitudes repetidas / doble cobro)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ProcesarPago(
        string reservaId,
        string metodoPago,
        string marcaTarjeta,
        string numeroTarjeta,
        string nombreTitular,
        string resultadoSimulado,
        string? claveIdempotencia)
    {
        if (string.IsNullOrWhiteSpace(reservaId)) return NotFound();

        var reservaInicial = await _mongo.Reservas.Find(r => r.Id == reservaId).FirstOrDefaultAsync();
        if (reservaInicial == null) return NotFound();

        if (!EsStaff && reservaInicial.UsuarioId != CurrentUserId) return Forbid();

        return await _reglas.EjecutarConBloqueoPagoReservaAsync<IActionResult>(reservaId, async () =>
        {
            var reserva = await _mongo.Reservas.Find(r => r.Id == reservaId).FirstOrDefaultAsync();
            if (reserva == null) return NotFound();

            // Idempotencia: si ya existe compra PAGADA para esta reserva, redirigir sin duplicar cobro
            var compraYaPagada = await _mongo.Compras
                .Find(c => c.ReservaId == reservaId && c.Estado == "PAGADA")
                .FirstOrDefaultAsync();

            if (compraYaPagada != null)
            {
                TempData["Success"] = "Esta reserva ya fue pagada anteriormente (protección idempotente contra doble cobro).";
                return RedirectToAction(nameof(Confirmacion), new { id = compraYaPagada.Id });
            }

            if (!reserva.PermitePago)
            {
                TempData["Error"] = $"La reserva {reserva.CodigoReserva} ya no está pendiente de pago (estado: {reserva.Estado}).";
                return RedirectToAction("Gestionar", "Reservas", new { id = reservaId });
            }

            var asignaciones = await _mongo.Asignaciones
                .Find(a => a.ReservaId == reservaId && a.Estado == "PENDIENTE")
                .ToListAsync();

            if (asignaciones.Count == 0)
            {
                TempData["Error"] = "La reserva no posee tramos pendientes para cobrar.";
                return RedirectToAction("Gestionar", "Reservas", new { id = reservaId });
            }

            var compra = await _mongo.Compras
                .Find(c => c.ReservaId == reservaId && c.Estado == "PENDIENTE")
                .FirstOrDefaultAsync();

            bool esNuevaCompra = compra == null;
            if (compra == null)
            {
                compra = new Compra
                {
                    Id = ObjectId.GenerateNewId().ToString(),
                    IdSql = await _mongo.GetNextIdSqlAsync("compras"),
                    ReservaId = reservaId,
                    FechaCompra = DateTime.UtcNow,
                    Importe = asignaciones.Sum(a => a.ImporteTramo),
                    Moneda = "USD",
                    Estado = "PENDIENTE",
                    ClaveIdempotencia = string.IsNullOrWhiteSpace(claveIdempotencia) ? Guid.NewGuid().ToString() : claveIdempotencia,
                    Pagos = new List<Pago>(),
                    Comprobantes = new List<Comprobante>()
                };
            }

            int nextPagoId = await _mongo.GetNextSubdocumentIdAsync("compras", "pagos");
            int nextCompId = await _mongo.GetNextSubdocumentIdAsync("compras", "comprobantes");

            var resultado = _reglas.AplicarResultadoPagoSimulado(
                reserva, asignaciones, compra,
                metodoPago, marcaTarjeta, numeroTarjeta, nombreTitular,
                resultadoSimulado, claveIdempotencia,
                nextPagoId, nextCompId);

            if (!resultado.Procesado)
            {
                TempData["Error"] = resultado.Mensaje;
                return RedirectToAction(nameof(Pagar), new { reservaId });
            }

            if (resultado.EsIdempotenteDuplicado)
            {
                TempData["Success"] = resultado.Mensaje;
                return RedirectToAction(nameof(Confirmacion), new { id = compra.Id });
            }

            if (esNuevaCompra)
            {
                await _mongo.Compras.InsertOneAsync(compra);
            }
            else
            {
                var updateCompra = Builders<Compra>.Update
                    .Set(c => c.Estado, compra.Estado)
                    .Set(c => c.Importe, compra.Importe)
                    .Set(c => c.ClaveIdempotencia, compra.ClaveIdempotencia)
                    .Set(c => c.Pagos, compra.Pagos)
                    .Set(c => c.Comprobantes, compra.Comprobantes);
                await _mongo.Compras.UpdateOneAsync(c => c.Id == compra.Id, updateCompra);
            }

            if (resultado.EstadoPago != "APROBADO")
            {
                TempData["Error"] = resultado.Mensaje;
                return RedirectToAction(nameof(Pagar), new { reservaId });
            }

            await _mongo.Reservas.UpdateOneAsync(
                r => r.Id == reservaId,
                Builders<Reserva>.Update.Set(r => r.Estado, reserva.Estado).Set(r => r.FechaExpiracion, null));

            await _mongo.Asignaciones.UpdateManyAsync(
                a => a.ReservaId == reservaId && a.Estado == "PENDIENTE",
                Builders<ReservaPasajeroVuelo>.Update.Set(a => a.Estado, "CONFIRMADA"));

            TempData["Success"] = resultado.Mensaje;
            return RedirectToAction(nameof(Confirmacion), new { id = compra.Id });
        });
    }

    // Pantalla 12: GET Compras/Confirmacion/compraId
    public async Task<IActionResult> Confirmacion(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var compra = await _mongo.Compras.Find(c => c.Id == id).FirstOrDefaultAsync();
        if (compra == null) return NotFound();

        var reserva = await _mongo.Reservas.Find(r => r.Id == compra.ReservaId).FirstOrDefaultAsync();
        if (reserva == null) return NotFound();

        if (!EsStaff && reserva.UsuarioId != CurrentUserId) return Forbid();

        await CargarDetalleCompraViewBagAsync(reserva);
        return View(compra);
    }

    // Pantalla 16: GET Compras/Comprobante/compraId
    public async Task<IActionResult> Comprobante(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var compra = await _mongo.Compras.Find(c => c.Id == id).FirstOrDefaultAsync();
        if (compra == null) return NotFound();

        var reserva = await _mongo.Reservas.Find(r => r.Id == compra.ReservaId).FirstOrDefaultAsync();
        if (reserva == null) return NotFound();

        if (!EsStaff && reserva.UsuarioId != CurrentUserId) return Forbid();

        await CargarDetalleCompraViewBagAsync(reserva);
        ViewBag.DatosEmisor = await _mongo.DatosEmisor.Find(FilterDefinition<DatosEmisor>.Empty).FirstOrDefaultAsync();
        return View(compra);
    }

    private async Task CargarCatalogosYDetallePagoAsync(Reserva reserva)
    {
        await CargarDetalleCompraViewBagAsync(reserva);

        ViewBag.MetodosPago = await _mongo.Catalogos
            .Find(c => c.Tipo == "MetodoPago")
            .ToListAsync();

        ViewBag.MarcasTarjeta = await _mongo.Catalogos
            .Find(c => c.Tipo == "MarcaTarjeta")
            .ToListAsync();
    }

    private async Task CargarDetalleCompraViewBagAsync(Reserva reserva)
    {
        var asignaciones = await _mongo.Asignaciones
            .Find(a => a.ReservaId == reserva.Id)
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

        ViewBag.Reserva = reserva;
        ViewBag.Asignaciones = asignaciones;
        ViewBag.VuelosDict = vuelos.ToDictionary(v => v.Id, v => v);
        ViewBag.PasajerosDict = pasajeros.ToDictionary(p => p.Id, p => p);
        ViewBag.TotalReserva = asignaciones.Sum(a => a.ImporteTramo);
    }
}
