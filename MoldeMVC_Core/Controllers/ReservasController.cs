using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Services;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MoldeMVC_Core.Controllers;

/// <summary>
/// Pantallas 8, 10, 13, 14 y CRUD Administrativo de Reservas (colecciones: reservas, asignaciones).
/// Incluye control de concurrencia por vuelo (último asiento) y máquina de estados estricta.
/// </summary>
[Authorize(Policy = "AccesoPasajero")]
public class ReservasController : Controller
{
    private readonly MongoDbContext _mongo;
    private readonly ReglasNegocioService _reglas;
    private readonly UserManager<IdentityUser> _userManager;

    public ReservasController(MongoDbContext mongo, ReglasNegocioService reglas, UserManager<IdentityUser> userManager)
    {
        _mongo = mongo;
        _reglas = reglas;
        _userManager = userManager;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    private bool EsStaff => User.IsInRole(IdentitySeeder.RolSuperusuario)
        || User.IsInRole(IdentitySeeder.RolAdministrador)
        || User.IsInRole(IdentitySeeder.RolCounter);

    // =========================================================================
    // PANTALLA 13: Consulta de reservas propias (Cliente)
    // =========================================================================
    public async Task<IActionResult> MisReservas()
    {
        var userId = CurrentUserId;
        var reservas = await _mongo.Reservas
            .Find(r => r.UsuarioId == userId)
            .SortByDescending(r => r.FechaCreacion)
            .ToListAsync();

        await CargarResumenReservasViewBagAsync(reservas);
        return View(reservas);
    }

    // =========================================================================
    // PANTALLA 8 & 10: Selección de vuelo y asiento (Mapa de 7 asientos) + Reserva
    // =========================================================================
    public async Task<IActionResult> SeleccionarAsiento(string? vueloId, string? usuarioTitularId = null)
    {
        if (string.IsNullOrWhiteSpace(vueloId))
        {
            return RedirectToAction("Buscar", "VuelosPublico");
        }

        var vuelo = await _mongo.Vuelos.Find(v => v.Id == vueloId).FirstOrDefaultAsync();
        if (vuelo == null) return NotFound();

        var mapaEstados = await _reglas.ObtenerMapaEstadosAsientosAsync(vueloId);
        var aeronave = vuelo.Aeronave != null
            ? await _mongo.Aeronaves.Find(a => a.Id == vuelo.Aeronave.AeronaveId).FirstOrDefaultAsync()
            : null;
        var asientos = aeronave?.Asientos?.OrderBy(a => a.NumeroAsiento).ToList()
            ?? Aeronave.CrearAsientosEstandarPhenom300E();

        var pasajeros = await _mongo.Pasajeros
            .Find(FilterDefinition<Pasajero>.Empty)
            .SortByDescending(p => p.IdSql)
            .ToListAsync();

        ViewBag.MapaEstados = mapaEstados;
        ViewBag.Asientos = asientos;
        ViewBag.Pasajeros = pasajeros;
        ViewBag.UsuarioTitularId = EsStaff && !string.IsNullOrWhiteSpace(usuarioTitularId)
            ? usuarioTitularId
            : CurrentUserId;

        if (EsStaff)
        {
            ViewBag.UsuariosSistema = await _userManager.Users.OrderBy(u => u.UserName).ToListAsync();
        }

        return View(vuelo);
    }

    // POST: Reservas/CrearDesdeVuelo
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearDesdeVuelo(
        string vueloId,
        int numeroAsiento,
        string? pasajeroId,
        string? nuevoTipoDoc,
        string? nuevoNumDoc,
        string? nuevosNombres,
        string? nuevosApellidos,
        string? nuevoCorreo,
        string? nuevoTelefono,
        string? usuarioTitularId)
    {
        var vuelo = await _mongo.Vuelos.Find(v => v.Id == vueloId).FirstOrDefaultAsync();
        if (vuelo == null) return NotFound();

        // 1. Resolver o crear pasajero (soporta Pantalla 9 integrada o selección existente)
        string pasajeroIdFinal = pasajeroId ?? string.Empty;
        if (string.IsNullOrWhiteSpace(pasajeroIdFinal))
        {
            if (string.IsNullOrWhiteSpace(nuevoNumDoc) || string.IsNullOrWhiteSpace(nuevosNombres) || string.IsNullOrWhiteSpace(nuevosApellidos))
            {
                TempData["Error"] = "Debe seleccionar un pasajero existente o completar los datos de un nuevo pasajero (documento, nombres y apellidos).";
                return RedirectToAction(nameof(SeleccionarAsiento), new { vueloId });
            }

            var tipoDocCod = string.Equals(nuevoTipoDoc, "PASAPORTE", StringComparison.OrdinalIgnoreCase) ? "PASAPORTE" : "CEDULA";
            var numDocNorm = nuevoNumDoc.Trim().ToUpperInvariant();

            var existente = await _mongo.Pasajeros
                .Find(p => p.TipoDocumento.Codigo == tipoDocCod && p.NumeroDocumento == numDocNorm)
                .FirstOrDefaultAsync();

            if (existente != null)
            {
                pasajeroIdFinal = existente.Id;
            }
            else
            {
                var nuevoPasajero = new Pasajero
                {
                    Id = ObjectId.GenerateNewId().ToString(),
                    IdSql = await _mongo.GetNextIdSqlAsync("pasajeros"),
                    TipoDocumento = new TipoDocumentoEmb
                    {
                        Codigo = tipoDocCod,
                        Descripcion = tipoDocCod == "PASAPORTE" ? "Pasaporte" : "Cédula de identidad"
                    },
                    NumeroDocumento = numDocNorm,
                    Nombres = nuevosNombres.Trim(),
                    Apellidos = nuevosApellidos.Trim(),
                    Correo = string.IsNullOrWhiteSpace(nuevoCorreo) ? null : nuevoCorreo.Trim(),
                    Telefono = string.IsNullOrWhiteSpace(nuevoTelefono) ? null : nuevoTelefono.Trim(),
                    FechaRegistro = DateTime.UtcNow
                };

                await _mongo.Pasajeros.InsertOneAsync(nuevoPasajero);
                pasajeroIdFinal = nuevoPasajero.Id;
            }
        }

        // 2. Revalidación estricta e inserción protegida por bloqueo asíncrono por vuelo (evita sobreventa concurrente del 7mo asiento)
        var resultadoReserva = await _reglas.EjecutarConBloqueoVueloAsync(vueloId, async () =>
        {
            var validacion = await _reglas.ValidarAsignacionAsientoAsync(vueloId, pasajeroIdFinal, numeroAsiento);
            if (!validacion.EsValido)
            {
                return (Exito: false, Mensaje: validacion.MensajeError, ReservaId: string.Empty);
            }

            int nextReservaIdSql = await _mongo.GetNextIdSqlAsync("reservas");
            string titular = EsStaff && !string.IsNullOrWhiteSpace(usuarioTitularId) ? usuarioTitularId : CurrentUserId;

            var nuevaReserva = new Reserva
            {
                Id = ObjectId.GenerateNewId().ToString(),
                IdSql = nextReservaIdSql,
                CodigoReserva = $"RV{nextReservaIdSql:D8}",
                UsuarioId = titular,
                FechaCreacion = DateTime.UtcNow,
                FechaExpiracion = DateTime.UtcNow.AddHours(48),
                Estado = "PENDIENTE"
            };

            await _mongo.Reservas.InsertOneAsync(nuevaReserva);

            var nuevaAsignacion = new ReservaPasajeroVuelo
            {
                Id = ObjectId.GenerateNewId().ToString(),
                IdSql = await _mongo.GetNextIdSqlAsync("asignaciones"),
                ReservaId = nuevaReserva.Id,
                PasajeroId = pasajeroIdFinal,
                VueloId = vuelo.Id,
                NumeroAsiento = numeroAsiento,
                ImporteTramo = vuelo.Ruta.TarifaReferencial,
                Estado = "PENDIENTE",
                FechaAsignacion = DateTime.UtcNow,
                CheckIn = null
            };

            await _mongo.Asignaciones.InsertOneAsync(nuevaAsignacion);

            return (
                Exito: true,
                Mensaje: $"Reserva {nuevaReserva.CodigoReserva} registrada (Asiento {nuevaAsignacion.CodigoAsiento}). Complete el pago simulado para confirmarla.",
                ReservaId: nuevaReserva.Id);
        });

        if (!resultadoReserva.Exito)
        {
            TempData["Error"] = resultadoReserva.Mensaje;
            return RedirectToAction(nameof(SeleccionarAsiento), new { vueloId });
        }

        TempData["Success"] = resultadoReserva.Mensaje;
        return RedirectToAction(nameof(Gestionar), new { id = resultadoReserva.ReservaId });
    }

    // =========================================================================
    // RESERVA DE ITINERARIO COMPLETO (Ida y Vuelta o 4 Tramos Galápagos Domingo)
    // =========================================================================
    public async Task<IActionResult> SeleccionarItinerario(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var itinerario = await _mongo.Itinerarios.Find(i => i.Id == id).FirstOrDefaultAsync();
        if (itinerario == null) return NotFound();

        var vueloIds = itinerario.Tramos.OrderBy(t => t.Orden).Select(t => t.VueloId).ToList();
        var vuelos = await _mongo.Vuelos.Find(v => vueloIds.Contains(v.Id)).ToListAsync();
        var vuelosOrdenados = vueloIds
            .Select(vid => vuelos.FirstOrDefault(v => v.Id == vid))
            .Where(v => v != null)
            .Cast<Vuelo>()
            .ToList();

        var mapasPorVuelo = new Dictionary<string, Dictionary<int, string>>();
        foreach (var v in vuelosOrdenados)
        {
            mapasPorVuelo[v.Id] = await _reglas.ObtenerMapaEstadosAsientosAsync(v.Id);
        }

        var asientosComunesDisponibles = new List<int>();
        for (int num = 1; num <= Aeronave.CapacidadMaximaPermitida; num++)
        {
            if (vuelosOrdenados.All(v => mapasPorVuelo[v.Id][num] == "DISPONIBLE"))
            {
                asientosComunesDisponibles.Add(num);
            }
        }

        ViewBag.VuelosOrdenados = vuelosOrdenados;
        ViewBag.MapasPorVuelo = mapasPorVuelo;
        ViewBag.AsientosComunes = asientosComunesDisponibles;
        ViewBag.Pasajeros = await _mongo.Pasajeros.Find(FilterDefinition<Pasajero>.Empty).SortByDescending(p => p.IdSql).ToListAsync();
        ViewBag.TarifaTotal = vuelosOrdenados.Sum(v => v.Ruta.TarifaReferencial);

        return View(itinerario);
    }

    // POST: Reservas/CrearDesdeItinerario
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearDesdeItinerario(string itinerarioId, string pasajeroId, int numeroAsiento)
    {
        var itinerario = await _mongo.Itinerarios.Find(i => i.Id == itinerarioId).FirstOrDefaultAsync();
        if (itinerario == null) return NotFound();

        if (string.IsNullOrWhiteSpace(pasajeroId))
        {
            TempData["Error"] = "Debe seleccionar un pasajero para reservar el itinerario.";
            return RedirectToAction(nameof(SeleccionarItinerario), new { id = itinerarioId });
        }

        var vueloIds = itinerario.Tramos.OrderBy(t => t.Orden).Select(t => t.VueloId).ToList();
        var vuelos = await _mongo.Vuelos.Find(v => vueloIds.Contains(v.Id)).ToListAsync();
        var vuelosOrdenados = vueloIds
            .Select(vid => vuelos.FirstOrDefault(v => v.Id == vid))
            .Where(v => v != null)
            .Cast<Vuelo>()
            .ToList();

        // Validar continuidad de los tramos del itinerario antes de reservar
        var continuidad = _reglas.ValidarContinuidadItinerario(vuelosOrdenados);
        if (!continuidad.EsValido)
        {
            TempData["Error"] = continuidad.MensajeError;
            return RedirectToAction(nameof(SeleccionarItinerario), new { id = itinerarioId });
        }

        var resultado = await _reglas.EjecutarConBloqueoVueloAsync($"ITIN-{itinerario.Id}", async () =>
        {
            foreach (var v in vuelosOrdenados)
            {
                var validacion = await _reglas.ValidarAsignacionAsientoAsync(v.Id, pasajeroId, numeroAsiento);
                if (!validacion.EsValido)
                {
                    return (Exito: false, Mensaje: validacion.MensajeError, ReservaId: string.Empty);
                }
            }

            int nextReservaIdSql = await _mongo.GetNextIdSqlAsync("reservas");
            var nuevaReserva = new Reserva
            {
                Id = ObjectId.GenerateNewId().ToString(),
                IdSql = nextReservaIdSql,
                CodigoReserva = $"RV{nextReservaIdSql:D8}",
                UsuarioId = CurrentUserId,
                FechaCreacion = DateTime.UtcNow,
                FechaExpiracion = DateTime.UtcNow.AddHours(48),
                Estado = "PENDIENTE"
            };
            await _mongo.Reservas.InsertOneAsync(nuevaReserva);

            int nextAsigId = await _mongo.GetNextIdSqlAsync("asignaciones");
            var listaAsignaciones = new List<ReservaPasajeroVuelo>();
            foreach (var v in vuelosOrdenados)
            {
                listaAsignaciones.Add(new ReservaPasajeroVuelo
                {
                    Id = ObjectId.GenerateNewId().ToString(),
                    IdSql = nextAsigId++,
                    ReservaId = nuevaReserva.Id,
                    PasajeroId = pasajeroId,
                    VueloId = v.Id,
                    NumeroAsiento = numeroAsiento,
                    ImporteTramo = v.Ruta.TarifaReferencial,
                    Estado = "PENDIENTE",
                    FechaAsignacion = DateTime.UtcNow,
                    CheckIn = null
                });
            }

            await _mongo.Asignaciones.InsertManyAsync(listaAsignaciones);
            return (
                Exito: true,
                Mensaje: $"Itinerario {itinerario.Referencia} ({vuelosOrdenados.Count} tramos) reservado bajo el código {nuevaReserva.CodigoReserva}. Proceda con el pago simulado.",
                ReservaId: nuevaReserva.Id);
        });

        if (!resultado.Exito)
        {
            TempData["Error"] = resultado.Mensaje;
            return RedirectToAction(nameof(SeleccionarItinerario), new { id = itinerarioId });
        }

        TempData["Success"] = resultado.Mensaje;
        return RedirectToAction(nameof(Gestionar), new { id = resultado.ReservaId });
    }

    // =========================================================================
    // PANTALLA 14: Gestión y Cancelación de Reserva
    // =========================================================================
    public async Task<IActionResult> Gestionar(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var reserva = await _mongo.Reservas.Find(r => r.Id == id).FirstOrDefaultAsync();
        if (reserva == null) return NotFound();

        if (!EsStaff && reserva.UsuarioId != CurrentUserId)
        {
            return Forbid();
        }

        await CargarDetalleReservaViewBagAsync(reserva);
        return View(reserva);
    }

    // POST: Reservas/Cancelar/id
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancelar(string id)
    {
        var reserva = await _mongo.Reservas.Find(r => r.Id == id).FirstOrDefaultAsync();
        if (reserva == null) return NotFound();

        if (!EsStaff && reserva.UsuarioId != CurrentUserId)
        {
            return Forbid();
        }

        var asignaciones = await _mongo.Asignaciones.Find(a => a.ReservaId == id).ToListAsync();
        var compra = await _mongo.Compras.Find(c => c.ReservaId == id).FirstOrDefaultAsync();
        int nextCompId = compra != null && compra.Estado == "PAGADA"
            ? await _mongo.GetNextSubdocumentIdAsync("compras", "comprobantes")
            : 1;

        var resultado = _reglas.AplicarCancelacionReserva(reserva, asignaciones, compra, nextCompId);
        if (!resultado.Exito)
        {
            TempData["Error"] = resultado.Mensaje;
            return RedirectToAction(nameof(Gestionar), new { id });
        }

        await _mongo.Reservas.UpdateOneAsync(
            r => r.Id == id,
            Builders<Reserva>.Update.Set(r => r.Estado, reserva.Estado).Set(r => r.FechaExpiracion, reserva.FechaExpiracion));

        await _mongo.Asignaciones.UpdateManyAsync(
            a => a.ReservaId == id,
            Builders<ReservaPasajeroVuelo>.Update.Set(a => a.Estado, "CANCELADA"));

        if (compra != null && compra.Estado == "ANULADA")
        {
            await _mongo.Compras.UpdateOneAsync(
                c => c.Id == compra.Id,
                Builders<Compra>.Update
                    .Set(c => c.Estado, compra.Estado)
                    .Set(c => c.Pagos, compra.Pagos)
                    .Set(c => c.Comprobantes, compra.Comprobantes));
        }

        TempData["Success"] = resultado.Mensaje;
        return RedirectToAction(nameof(Gestionar), new { id });
    }

    // =========================================================================
    // CRUD ADMINISTRATIVO / COUNTER (Scaffolding: Index, Details, Create, Edit, Delete)
    // =========================================================================
    [Authorize(Policy = "OperacionCounter")]
    public async Task<IActionResult> Index(string? estado, string? codigo)
    {
        var fb = Builders<Reserva>.Filter;
        var filter = FilterDefinition<Reserva>.Empty;

        if (!string.IsNullOrWhiteSpace(estado))
        {
            filter &= fb.Eq(r => r.Estado, estado);
        }

        if (!string.IsNullOrWhiteSpace(codigo))
        {
            filter &= fb.Regex(r => r.CodigoReserva, new BsonRegularExpression(codigo.Trim(), "i"));
        }

        var reservas = await _mongo.Reservas
            .Find(filter)
            .SortByDescending(r => r.FechaCreacion)
            .ToListAsync();

        await CargarResumenReservasViewBagAsync(reservas);
        ViewBag.EstadoFiltro = estado;
        ViewBag.CodigoFiltro = codigo;

        return View(reservas);
    }

    [Authorize(Policy = "OperacionCounter")]
    public IActionResult Details(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();
        return RedirectToAction(nameof(Gestionar), new { id });
    }

    [Authorize(Policy = "OperacionCounter")]
    public async Task<IActionResult> Create()
    {
        ViewBag.Usuarios = await _userManager.Users.OrderBy(u => u.UserName).ToListAsync();
        ViewBag.Vuelos = await _mongo.Vuelos
            .Find(v => v.Estado == "PROGRAMADO" || v.Estado == "CONFIRMADO")
            .SortBy(v => v.FechaOperacion)
            .ToListAsync();
        return View(new Reserva { Estado = "PENDIENTE" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "OperacionCounter")]
    public IActionResult Create(string vueloId, string usuarioId)
    {
        if (string.IsNullOrWhiteSpace(vueloId))
        {
            TempData["Error"] = "Seleccione un vuelo para iniciar la reserva.";
            return RedirectToAction(nameof(Create));
        }

        return RedirectToAction(nameof(SeleccionarAsiento), new { vueloId, usuarioTitularId = usuarioId });
    }

    [Authorize(Policy = "GestionAdministrativa")]
    public async Task<IActionResult> Edit(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var reserva = await _mongo.Reservas.Find(r => r.Id == id).FirstOrDefaultAsync();
        if (reserva == null) return NotFound();

        return View(reserva);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "GestionAdministrativa")]
    public async Task<IActionResult> Edit(string id, string estado, DateTime? fechaExpiracion)
    {
        var existente = await _mongo.Reservas.Find(r => r.Id == id).FirstOrDefaultAsync();
        if (existente == null) return NotFound();

        // Validar máquina de estados de reserva (no permitir transiciones ilegales ni confirmar sin pago aprobado)
        var compraPagada = await _mongo.Compras
            .Find(c => c.ReservaId == id && c.Estado == "PAGADA")
            .FirstOrDefaultAsync();
        bool tienePagoAprobado = compraPagada?.PagoAprobado != null;

        var validacionTransicion = _reglas.ValidarTransicionEstadoReserva(existente.Estado, estado, tienePagoAprobado);
        if (!validacionTransicion.EsValida)
        {
            ModelState.AddModelError("Estado", validacionTransicion.MensajeError);
            return View(existente);
        }

        DateTime? expUtc = fechaExpiracion.HasValue
            ? DateTime.SpecifyKind(fechaExpiracion.Value, DateTimeKind.Utc)
            : null;

        var update = Builders<Reserva>.Update
            .Set(r => r.Estado, estado)
            .Set(r => r.FechaExpiracion, expUtc);
        await _mongo.Reservas.UpdateOneAsync(r => r.Id == id, update);

        // Sincronizar liberación de inventario si se cancela o expira
        if (estado is "CANCELADA" or "EXPIRADA")
        {
            var nuevoEstadoAsig = estado == "CANCELADA" ? "CANCELADA" : "LIBERADA";
            await _mongo.Asignaciones.UpdateManyAsync(
                a => a.ReservaId == id,
                Builders<ReservaPasajeroVuelo>.Update.Set(a => a.Estado, nuevoEstadoAsig));
        }

        TempData["Success"] = $"Reserva {existente.CodigoReserva} actualizada a estado {estado}.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = "GestionAdministrativa")]
    public async Task<IActionResult> Delete(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var reserva = await _mongo.Reservas.Find(r => r.Id == id).FirstOrDefaultAsync();
        if (reserva == null) return NotFound();

        var compraAsociada = await _mongo.Compras.Find(c => c.ReservaId == id).FirstOrDefaultAsync();
        ViewBag.TieneCompra = compraAsociada != null;

        return View(reserva);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "GestionAdministrativa")]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var compraAsociada = await _mongo.Compras.Find(c => c.ReservaId == id).FirstOrDefaultAsync();
        if (compraAsociada != null)
        {
            TempData["Error"] = "No se puede eliminar una reserva que ya posee registros de compra/comprobantes. Utilice la opción Cancelar.";
            return RedirectToAction(nameof(Index));
        }

        await _mongo.Asignaciones.DeleteManyAsync(a => a.ReservaId == id);
        await _mongo.Reservas.DeleteOneAsync(r => r.Id == id);

        TempData["Success"] = "Reserva y sus asignaciones eliminadas correctamente.";
        return RedirectToAction(nameof(Index));
    }

    // =========================================================================
    // HELPERS PRIVADOS ASÍNCRONOS
    // =========================================================================
    private async Task CargarResumenReservasViewBagAsync(List<Reserva> reservas)
    {
        var reservaIds = reservas.Select(r => r.Id).ToList();
        var asignaciones = reservaIds.Count > 0
            ? await _mongo.Asignaciones.Find(a => reservaIds.Contains(a.ReservaId)).ToListAsync()
            : new List<ReservaPasajeroVuelo>();

        var compras = reservaIds.Count > 0
            ? await _mongo.Compras.Find(c => reservaIds.Contains(c.ReservaId)).ToListAsync()
            : new List<Compra>();

        var usuarios = await _userManager.Users.ToListAsync();
        var usuariosDict = usuarios.ToDictionary(u => u.Id, u => u.UserName ?? u.Email ?? u.Id);

        ViewBag.TotalesPorReserva = asignaciones
            .GroupBy(a => a.ReservaId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.ImporteTramo));

        ViewBag.TramosPorReserva = asignaciones
            .GroupBy(a => a.ReservaId)
            .ToDictionary(g => g.Key, g => g.Count());

        ViewBag.ComprasPorReserva = compras
            .GroupBy(c => c.ReservaId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.FechaCompra).First());

        ViewBag.UsuariosDict = usuariosDict;
    }

    private async Task CargarDetalleReservaViewBagAsync(Reserva reserva)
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

        var compra = await _mongo.Compras
            .Find(c => c.ReservaId == reserva.Id)
            .SortByDescending(c => c.FechaCompra)
            .FirstOrDefaultAsync();

        var titular = await _userManager.FindByIdAsync(reserva.UsuarioId);

        ViewBag.Asignaciones = asignaciones;
        ViewBag.VuelosDict = vuelos.ToDictionary(v => v.Id, v => v);
        ViewBag.PasajerosDict = pasajeros.ToDictionary(p => p.Id, p => p);
        ViewBag.Compra = compra;
        ViewBag.TotalReserva = asignaciones.Sum(a => a.ImporteTramo);
        ViewBag.TitularNombre = titular != null ? $"{titular.UserName} ({titular.Email})" : reserva.UsuarioId;
    }
}
