using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MoldeMVC_Core.Controllers;

/// <summary>
/// Pantallas 11, 12 y 16:
/// 11. Proceso de compra y pago (pago simulado), 12. Confirmación de compra, 16. Visualización de comprobantes.
/// Regla de negocio: una reserva NO se considera pagada hasta registrar un pago APROBADO.
/// </summary>
[Authorize(Policy = "AccesoPasajero")]
public class ComprasController : Controller
{
    private readonly MongoDbContext _mongo;

    public ComprasController(MongoDbContext mongo)
    {
        _mongo = mongo;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    private bool EsStaff => User.IsInRole(IdentitySeeder.RolSuperusuario)
        || User.IsInRole(IdentitySeeder.RolAdministrador)
        || User.IsInRole(IdentitySeeder.RolCounter);

    // GET: Compras (Administración)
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
        return View(reserva);
    }

    // Pantalla 11: POST Compras/ProcesarPago
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ProcesarPago(
        string reservaId,
        string metodoPago,
        string marcaTarjeta,
        string numeroTarjeta,
        string nombreTitular,
        string resultadoSimulado)
    {
        var reserva = await _mongo.Reservas.Find(r => r.Id == reservaId).FirstOrDefaultAsync();
        if (reserva == null) return NotFound();

        if (!EsStaff && reserva.UsuarioId != CurrentUserId) return Forbid();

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

        // Extraer solo los últimos 4 dígitos (simulación segura)
        var soloDigitos = new string((numeroTarjeta ?? string.Empty).Where(char.IsDigit).ToArray());
        if (soloDigitos.Length < 4 || string.IsNullOrWhiteSpace(nombreTitular))
        {
            TempData["Error"] = "Ingrese un número de tarjeta simulado válido (mínimo 4 dígitos) y el nombre del titular.";
            return RedirectToAction(nameof(Pagar), new { reservaId });
        }
        var ultimos4 = soloDigitos[^4..];
        decimal importeTotal = asignaciones.Sum(a => a.ImporteTramo);
        bool aprobado = !string.Equals(resultadoSimulado, "RECHAZADO", StringComparison.OrdinalIgnoreCase);

        // Buscar compra pendiente previa o crear nueva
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
                Importe = importeTotal,
                Moneda = "USD",
                Estado = "PENDIENTE",
                ClaveIdempotencia = Guid.NewGuid().ToString(),
                Pagos = new List<Pago>(),
                Comprobantes = new List<Comprobante>()
            };
        }

        int nextPagoId = await _mongo.GetNextSubdocumentIdAsync("compras", "pagos");
        int intento = compra.Pagos.Count + 1;
        var nuevoPago = new Pago
        {
            IdSql = nextPagoId,
            FechaPago = DateTime.UtcNow,
            Importe = importeTotal,
            Estado = aprobado ? "APROBADO" : "RECHAZADO",
            MetodoPago = string.IsNullOrWhiteSpace(metodoPago) ? "TARJETA_CREDITO" : metodoPago,
            MarcaTarjeta = string.IsNullOrWhiteSpace(marcaTarjeta) ? "VISA" : marcaTarjeta,
            UltimosCuatroDigitos = ultimos4,
            NombreTitular = nombreTitular.Trim().ToUpperInvariant(),
            CodigoOperacion = $"SIM-{reserva.CodigoReserva}-{intento:D2}",
            EsSimulado = true,
            MensajeResultado = aprobado
                ? "Pago simulado aprobado correctamente."
                : "Pago simulado rechazado por la pasarela académica. La reserva continúa pendiente."
        };
        compra.Pagos.Add(nuevoPago);

        if (aprobado)
        {
            compra.Estado = "PAGADA";
            compra.Importe = importeTotal;

            int nextCompId = await _mongo.GetNextSubdocumentIdAsync("compras", "comprobantes");
            compra.Comprobantes.Add(new Comprobante
            {
                IdSql = nextCompId,
                Tipo = "CONFIRMACION",
                Numero = $"CNF-{nextCompId:D6}",
                FechaEmision = DateTime.UtcNow,
                Estado = "EMITIDO"
            });
            compra.Comprobantes.Add(new Comprobante
            {
                IdSql = nextCompId + 1,
                Tipo = "FACTURA",
                Numero = $"ACAD-{nextCompId + 1:D6}",
                FechaEmision = DateTime.UtcNow,
                Estado = "EMITIDO"
            });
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
                .Set(c => c.Pagos, compra.Pagos)
                .Set(c => c.Comprobantes, compra.Comprobantes);
            await _mongo.Compras.UpdateOneAsync(c => c.Id == compra.Id, updateCompra);
        }

        if (!aprobado)
        {
            // REGLA DE NEGOCIO: La reserva NO pasa a pagada/confirmada si el pago fue rechazado
            TempData["Error"] = $"Pago simulado RECHAZADO ({nuevoPago.CodigoOperacion}). La reserva {reserva.CodigoReserva} permanece PENDIENTE; puede reintentar el pago.";
            return RedirectToAction(nameof(Pagar), new { reservaId });
        }

        // Confirmar reserva y asignaciones una vez registrado el pago APROBADO
        await _mongo.Reservas.UpdateOneAsync(
            r => r.Id == reservaId,
            Builders<Reserva>.Update.Set(r => r.Estado, "CONFIRMADA").Set(r => r.FechaExpiracion, null));

        await _mongo.Asignaciones.UpdateManyAsync(
            a => a.ReservaId == reservaId && a.Estado == "PENDIENTE",
            Builders<ReservaPasajeroVuelo>.Update.Set(a => a.Estado, "CONFIRMADA"));

        TempData["Success"] = $"¡Pago aprobado ({nuevoPago.CodigoOperacion})! Reserva {reserva.CodigoReserva} confirmada y comprobantes emitidos.";
        return RedirectToAction(nameof(Confirmacion), new { id = compra.Id });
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
