using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MongoDB.Driver;

namespace MoldeMVC_Core.Controllers;

/// <summary>
/// MOD-12 (Pantalla 17): Panel Administrativo con indicadores reales consultados de forma asíncrona
/// desde MongoDB (ocupación de vuelos, reservas activas, compras recientes, estado de la flota) y SQL Server Identity.
/// </summary>
[Authorize(Policy = "GestionAdministrativa")]
public class DashboardController : Controller
{
    private readonly MongoDbContext _mongo;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public DashboardController(
        MongoDbContext mongo,
        UserManager<IdentityUser> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        _mongo = mongo;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    // GET: Dashboard
    public async Task<IActionResult> Index()
    {
        // Consultas 100 % asíncronas en paralelo a MongoDB y SQL Server Identity
        var aeronavesTask = _mongo.Aeronaves.Find(FilterDefinition<Aeronave>.Empty).SortBy(a => a.IdSql).ToListAsync();
        var vuelosTask = _mongo.Vuelos.Find(FilterDefinition<Vuelo>.Empty).SortByDescending(v => v.FechaOperacion).ToListAsync();
        var reservasTask = _mongo.Reservas.Find(FilterDefinition<Reserva>.Empty).ToListAsync();
        var asignacionesTask = _mongo.Asignaciones.Find(FilterDefinition<ReservaPasajeroVuelo>.Empty).ToListAsync();
        var comprasTask = _mongo.Compras.Find(FilterDefinition<Compra>.Empty).SortByDescending(c => c.FechaCompra).ToListAsync();
        var pasajerosCountTask = _mongo.Pasajeros.CountDocumentsAsync(FilterDefinition<Pasajero>.Empty);
        var rutasCountTask = _mongo.Rutas.CountDocumentsAsync(r => r.Activa);
        var aeropuertosCountTask = _mongo.Aeropuertos.CountDocumentsAsync(a => a.Activo);
        var usuariosCountTask = _userManager.Users.CountAsync();
        var rolesCountTask = _roleManager.Roles.CountAsync();

        await Task.WhenAll(
            aeronavesTask, vuelosTask, reservasTask, asignacionesTask, comprasTask,
            pasajerosCountTask, rutasCountTask, aeropuertosCountTask, usuariosCountTask, rolesCountTask);

        var aeronaves = await aeronavesTask;
        var vuelos = await vuelosTask;
        var reservas = await reservasTask;
        var asignaciones = await asignacionesTask;
        var compras = await comprasTask;

        // Ocupación por vuelo (solo asignaciones que ocupan inventario: CONFIRMADA o PENDIENTE)
        var ocupacionPorVuelo = asignaciones
            .Where(a => a.OcupaInventario)
            .GroupBy(a => a.VueloId)
            .ToDictionary(g => g.Key, g => g.Count());

        var vuelosNoCancelados = vuelos.Where(v => v.Estado != "CANCELADO").ToList();
        int capacidadTotalFlotaVuelos = vuelosNoCancelados.Sum(v => v.CapacidadTotal);
        int asientosOcupadosTotal = vuelosNoCancelados.Sum(v => ocupacionPorVuelo.TryGetValue(v.Id, out var c) ? c : 0);
        double porcentajeOcupacionPromedio = capacidadTotalFlotaVuelos > 0
            ? Math.Round((double)asientosOcupadosTotal * 100.0 / capacidadTotalFlotaVuelos, 1)
            : 0.0;

        // KPIs Reservas
        int reservasConfirmadas = reservas.Count(r => r.Estado == "CONFIRMADA");
        int reservasPendientes = reservas.Count(r => r.Estado == "PENDIENTE");
        int reservasCanceladas = reservas.Count(r => r.Estado == "CANCELADA");
        int reservasExpiradas = reservas.Count(r => r.Estado == "EXPIRADA");

        // KPIs Compras
        decimal ingresosPagados = compras.Where(c => c.Estado == "PAGADA").Sum(c => c.Importe);
        int comprasPagadasCount = compras.Count(c => c.Estado == "PAGADA");
        var comprasRecientes = compras.Take(6).ToList();
        var reservasDict = reservas.ToDictionary(r => r.Id, r => r);

        // KPIs Flota
        int aeronavesDisponibles = aeronaves.Count(a => a.Estado == "DISPONIBLE");

        // Vuelos activos/próximos para la tabla de monitoreo
        var vuelosProximos = vuelos
            .Where(v => v.Estado is "PROGRAMADO" or "CONFIRMADO")
            .OrderBy(v => v.FechaOperacion)
            .ThenBy(v => v.Frecuencia.HoraSalida)
            .Take(8)
            .ToList();

        ViewBag.Aeronaves = aeronaves;
        ViewBag.AeronavesDisponibles = aeronavesDisponibles;
        ViewBag.TotalVuelos = vuelos.Count;
        ViewBag.VuelosActivos = vuelos.Count(v => v.Estado is "PROGRAMADO" or "CONFIRMADO");
        ViewBag.OcupacionPromedio = porcentajeOcupacionPromedio;
        ViewBag.AsientosOcupadosTotal = asientosOcupadosTotal;
        ViewBag.CapacidadTotal = capacidadTotalFlotaVuelos;
        ViewBag.OcupacionPorVuelo = ocupacionPorVuelo;

        ViewBag.ReservasActivas = reservasConfirmadas + reservasPendientes;
        ViewBag.ReservasConfirmadas = reservasConfirmadas;
        ViewBag.ReservasPendientes = reservasPendientes;
        ViewBag.ReservasCanceladas = reservasCanceladas;
        ViewBag.ReservasExpiradas = reservasExpiradas;

        ViewBag.IngresosPagados = ingresosPagados;
        ViewBag.ComprasPagadasCount = comprasPagadasCount;
        ViewBag.ComprasRecientes = comprasRecientes;
        ViewBag.ReservasDict = reservasDict;

        ViewBag.TotalPasajeros = await pasajerosCountTask;
        ViewBag.TotalRutas = await rutasCountTask;
        ViewBag.TotalAeropuertos = await aeropuertosCountTask;
        ViewBag.TotalUsuarios = await usuariosCountTask;
        ViewBag.TotalRoles = await rolesCountTask;

        return View(vuelosProximos);
    }
}
