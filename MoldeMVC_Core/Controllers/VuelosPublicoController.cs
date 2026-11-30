using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Services;
using MongoDB.Driver;

namespace MoldeMVC_Core.Controllers;

/// <summary>
/// Área Pública (Pantallas 5, 6 y 7):
/// 5. Búsqueda de vuelos, 6. Resultados y horarios, 7. Consulta de disponibilidad (mapa de 7 asientos).
/// </summary>
[AllowAnonymous]
public class VuelosPublicoController : Controller
{
    private readonly MongoDbContext _mongo;
    private readonly ReglasNegocioService _reglas;

    public VuelosPublicoController(MongoDbContext mongo, ReglasNegocioService reglas)
    {
        _mongo = mongo;
        _reglas = reglas;
    }

    // Pantalla 5: GET VuelosPublico/Buscar
    public async Task<IActionResult> Buscar()
    {
        var aeropuertos = await _mongo.Aeropuertos
            .Find(a => a.Activo)
            .SortBy(a => a.IdSql)
            .ToListAsync();

        var rutas = await _mongo.Rutas
            .Find(r => r.Activa)
            .SortBy(r => r.IdSql)
            .ToListAsync();

        var itinerariosActivos = await _mongo.Itinerarios
            .Find(i => i.Estado == "ACTIVO")
            .SortBy(i => i.IdSql)
            .ToListAsync();

        ViewBag.Aeropuertos = aeropuertos;
        ViewBag.Rutas = rutas;
        ViewBag.ItinerariosActivos = itinerariosActivos;

        return View(rutas);
    }

    // Pantalla 6: GET VuelosPublico/Resultados
    public async Task<IActionResult> Resultados(string? origenIATA, string? destinoIATA, DateTime? fecha, int pasajeros = 1)
    {
        if (pasajeros < 1) pasajeros = 1;
        if (pasajeros > Aeronave.CapacidadMaximaPermitida)
        {
            TempData["Error"] = $"La capacidad máxima por vuelo es de {Aeronave.CapacidadMaximaPermitida} asientos. Se ajustó la búsqueda a 7 pasajeros.";
            pasajeros = Aeronave.CapacidadMaximaPermitida;
        }

        var filterBuilder = Builders<Vuelo>.Filter;
        var filter = filterBuilder.In(v => v.Estado, new[] { "PROGRAMADO", "CONFIRMADO" });

        if (!string.IsNullOrWhiteSpace(origenIATA))
        {
            var iata = origenIATA.Trim().ToUpperInvariant();
            filter &= filterBuilder.Eq(v => v.Ruta.Origen.CodigoIATA, iata);
        }

        if (!string.IsNullOrWhiteSpace(destinoIATA))
        {
            var iata = destinoIATA.Trim().ToUpperInvariant();
            filter &= filterBuilder.Eq(v => v.Ruta.Destino.CodigoIATA, iata);
        }

        if (fecha.HasValue)
        {
            var fInicio = DateTime.SpecifyKind(fecha.Value.Date, DateTimeKind.Utc);
            var fFin = fInicio.AddDays(1);
            filter &= filterBuilder.Gte(v => v.FechaOperacion, fInicio) & filterBuilder.Lt(v => v.FechaOperacion, fFin);
        }

        var vuelos = await _mongo.Vuelos
            .Find(filter)
            .SortBy(v => v.FechaOperacion)
            .ThenBy(v => v.Frecuencia.HoraSalida)
            .ToListAsync();

        var disponiblesPorVuelo = new Dictionary<string, int>();
        var filtrados = new List<Vuelo>();

        foreach (var v in vuelos)
        {
            int ocupados = await _reglas.ContarAsientosOcupadosAsync(v.Id);
            int libres = Math.Max(0, v.CapacidadTotal - ocupados);
            disponiblesPorVuelo[v.Id] = libres;
            if (libres >= pasajeros)
            {
                filtrados.Add(v);
            }
        }

        var aeropuertos = await _mongo.Aeropuertos.Find(a => a.Activo).SortBy(a => a.IdSql).ToListAsync();
        var rutas = await _mongo.Rutas.Find(r => r.Activa).SortBy(r => r.IdSql).ToListAsync();
        var itinerarios = await _mongo.Itinerarios.Find(i => i.Estado == "ACTIVO").SortBy(i => i.IdSql).ToListAsync();

        ViewBag.Aeropuertos = aeropuertos;
        ViewBag.Rutas = rutas;
        ViewBag.Itinerarios = itinerarios;
        ViewBag.DisponiblesPorVuelo = disponiblesPorVuelo;
        ViewBag.OrigenIATA = origenIATA;
        ViewBag.DestinoIATA = destinoIATA;
        ViewBag.Fecha = fecha?.ToString("yyyy-MM-dd");
        ViewBag.Pasajeros = pasajeros;

        return View(filtrados);
    }

    // Pantalla 7: GET VuelosPublico/Disponibilidad/id
    public async Task<IActionResult> Disponibilidad(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var vuelo = await _mongo.Vuelos.Find(v => v.Id == id).FirstOrDefaultAsync();
        if (vuelo == null) return NotFound();

        var mapaEstados = await _reglas.ObtenerMapaEstadosAsientosAsync(id);
        var aeronave = vuelo.Aeronave != null
            ? await _mongo.Aeronaves.Find(a => a.Id == vuelo.Aeronave.AeronaveId).FirstOrDefaultAsync()
            : null;

        var asientos = aeronave?.Asientos?.OrderBy(a => a.NumeroAsiento).ToList()
            ?? Aeronave.CrearAsientosEstandarPhenom300E();

        var itinerarioRelacionado = await _mongo.Itinerarios
            .Find(i => i.Tramos.Any(t => t.VueloId == id))
            .FirstOrDefaultAsync();

        ViewBag.MapaEstados = mapaEstados;
        ViewBag.Asientos = asientos;
        ViewBag.Disponibles = mapaEstados.Values.Count(v => v == "DISPONIBLE");
        ViewBag.Reservados = mapaEstados.Values.Count(v => v == "RESERVADO");
        ViewBag.Ocupados = mapaEstados.Values.Count(v => v == "OCUPADO");
        ViewBag.ItinerarioRelacionado = itinerarioRelacionado;

        return View(vuelo);
    }
}
