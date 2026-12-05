using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Services;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MoldeMVC_Core.Controllers;

/// <summary>
/// Pantalla 18 (Itinerarios y Tramos): Gestión de itinerarios comerciales de 2 tramos y 4 tramos (Galápagos Domingo)
/// con validación estricta de continuidad geográfica y cronológica entre tramos.
/// </summary>
[Authorize(Policy = "GestionAdministrativa")]
public class ItinerariosController : Controller
{
    private readonly MongoDbContext _mongo;
    private readonly ReglasNegocioService _reglas;

    public ItinerariosController(MongoDbContext mongo, ReglasNegocioService reglas)
    {
        _mongo = mongo;
        _reglas = reglas;
    }

    // GET: Itinerarios
    public async Task<IActionResult> Index()
    {
        var itinerarios = await _mongo.Itinerarios
            .Find(FilterDefinition<Itinerario>.Empty)
            .SortByDescending(i => i.IdSql)
            .ToListAsync();

        var vuelos = await _mongo.Vuelos.Find(FilterDefinition<Vuelo>.Empty).ToListAsync();
        ViewBag.VuelosDict = vuelos.ToDictionary(v => v.Id, v => v);

        return View(itinerarios);
    }

    // GET: Itinerarios/Details/id
    public async Task<IActionResult> Details(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var itinerario = await _mongo.Itinerarios.Find(i => i.Id == id).FirstOrDefaultAsync();
        if (itinerario == null) return NotFound();

        var todosVuelos = await _mongo.Vuelos
            .Find(v => v.Estado != "CANCELADO")
            .SortByDescending(v => v.FechaOperacion)
            .ThenBy(v => v.Frecuencia.HoraSalida)
            .ToListAsync();

        ViewBag.VuelosDict = todosVuelos.ToDictionary(v => v.Id, v => v);
        ViewBag.VuelosDisponibles = todosVuelos;

        return View(itinerario);
    }

    // GET: Itinerarios/Create
    public async Task<IActionResult> Create()
    {
        ViewBag.VuelosDisponibles = await _mongo.Vuelos
            .Find(v => v.Estado == "PROGRAMADO" || v.Estado == "CONFIRMADO")
            .SortBy(v => v.FechaOperacion)
            .ThenBy(v => v.Frecuencia.HoraSalida)
            .ToListAsync();

        return View(new Itinerario
        {
            Referencia = $"IT-{DateTime.Today:yyyyMMdd}",
            Estado = "ACTIVO"
        });
    }

    // POST: Itinerarios/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Referencia,Nombre,Estado")] Itinerario itinerario, List<string>? vueloIds)
    {
        itinerario.Referencia = (itinerario.Referencia ?? string.Empty).Trim().ToUpperInvariant();

        var duplicado = await _mongo.Itinerarios
            .Find(i => i.Referencia == itinerario.Referencia)
            .FirstOrDefaultAsync();
        if (duplicado != null)
        {
            ModelState.AddModelError("Referencia", $"Ya existe un itinerario con referencia '{itinerario.Referencia}'.");
        }

        var idsLimpios = vueloIds?.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList() ?? new List<string>();
        if (idsLimpios.Count > 0)
        {
            var vuelosDb = await _mongo.Vuelos.Find(v => idsLimpios.Contains(v.Id)).ToListAsync();
            var vuelosOrdenados = idsLimpios
                .Select(vid => vuelosDb.FirstOrDefault(v => v.Id == vid))
                .Where(v => v != null)
                .Cast<Vuelo>()
                .ToList();

            var continuidad = _reglas.ValidarContinuidadItinerario(vuelosOrdenados);
            if (!continuidad.EsValido)
            {
                ModelState.AddModelError(string.Empty, continuidad.MensajeError);
            }
        }

        if (ModelState.IsValid)
        {
            itinerario.Id = ObjectId.GenerateNewId().ToString();
            itinerario.IdSql = await _mongo.GetNextIdSqlAsync("itinerarios");
            itinerario.Tramos = new List<TramoItinerario>();

            if (idsLimpios.Count > 0)
            {
                int nextTramoId = await _mongo.GetNextSubdocumentIdAsync("itinerarios", "tramos");
                int orden = 1;
                foreach (var vId in idsLimpios)
                {
                    itinerario.Tramos.Add(new TramoItinerario
                    {
                        IdSql = nextTramoId++,
                        Orden = orden++,
                        VueloId = vId
                    });
                }
            }

            await _mongo.Itinerarios.InsertOneAsync(itinerario);
            TempData["Success"] = $"Itinerario {itinerario.Referencia} creado con {itinerario.Tramos.Count} tramo(s).";
            return RedirectToAction(nameof(Details), new { id = itinerario.Id });
        }

        ViewBag.VuelosDisponibles = await _mongo.Vuelos
            .Find(v => v.Estado == "PROGRAMADO" || v.Estado == "CONFIRMADO")
            .SortBy(v => v.FechaOperacion)
            .ThenBy(v => v.Frecuencia.HoraSalida)
            .ToListAsync();

        return View(itinerario);
    }

    // GET: Itinerarios/Edit/id
    public async Task<IActionResult> Edit(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var itinerario = await _mongo.Itinerarios.Find(i => i.Id == id).FirstOrDefaultAsync();
        if (itinerario == null) return NotFound();

        return View(itinerario);
    }

    // POST: Itinerarios/Edit/id
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, [Bind("Id,IdSql,Referencia,Nombre,Estado")] Itinerario itinerario)
    {
        if (id != itinerario.Id) return NotFound();

        itinerario.Referencia = (itinerario.Referencia ?? string.Empty).Trim().ToUpperInvariant();

        var duplicado = await _mongo.Itinerarios
            .Find(i => i.Referencia == itinerario.Referencia && i.Id != id)
            .FirstOrDefaultAsync();
        if (duplicado != null)
        {
            ModelState.AddModelError("Referencia", $"La referencia '{itinerario.Referencia}' ya pertenece a otro itinerario.");
        }

        if (ModelState.IsValid)
        {
            var update = Builders<Itinerario>.Update
                .Set(i => i.Referencia, itinerario.Referencia)
                .Set(i => i.Nombre, itinerario.Nombre)
                .Set(i => i.Estado, itinerario.Estado);

            await _mongo.Itinerarios.UpdateOneAsync(i => i.Id == id, update);
            TempData["Success"] = $"Itinerario {itinerario.Referencia} actualizado.";
            return RedirectToAction(nameof(Index));
        }

        return View(itinerario);
    }

    // POST: Itinerarios/AgregarTramo
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AgregarTramo(string itinerarioId, string vueloId, int orden)
    {
        var itinerario = await _mongo.Itinerarios.Find(i => i.Id == itinerarioId).FirstOrDefaultAsync();
        if (itinerario == null) return NotFound();

        if (string.IsNullOrWhiteSpace(vueloId))
        {
            TempData["Error"] = "Seleccione un vuelo válido para agregar al itinerario.";
            return RedirectToAction(nameof(Details), new { id = itinerarioId });
        }

        if (itinerario.Tramos.Any(t => t.VueloId == vueloId))
        {
            TempData["Error"] = "Ese vuelo ya está incluido en el itinerario.";
            return RedirectToAction(nameof(Details), new { id = itinerarioId });
        }

        var nuevoTramo = new TramoItinerario
        {
            IdSql = await _mongo.GetNextSubdocumentIdAsync("itinerarios", "tramos"),
            Orden = orden > 0 ? orden : itinerario.Tramos.Count + 1,
            VueloId = vueloId
        };

        // Validar continuidad geográfica y cronológica con el nuevo tramo incorporado
        var tramosPropuestos = itinerario.Tramos.Concat(new[] { nuevoTramo }).OrderBy(t => t.Orden).ToList();
        var idsVuelos = tramosPropuestos.Select(t => t.VueloId).Distinct().ToList();
        var vuelosDb = await _mongo.Vuelos.Find(v => idsVuelos.Contains(v.Id)).ToListAsync();
        var vuelosOrdenados = tramosPropuestos
            .Select(t => vuelosDb.FirstOrDefault(v => v.Id == t.VueloId))
            .Where(v => v != null)
            .Cast<Vuelo>()
            .ToList();

        var continuidad = _reglas.ValidarContinuidadItinerario(vuelosOrdenados);
        if (!continuidad.EsValido)
        {
            TempData["Error"] = continuidad.MensajeError;
            return RedirectToAction(nameof(Details), new { id = itinerarioId });
        }

        var update = Builders<Itinerario>.Update.Push(i => i.Tramos, nuevoTramo);
        await _mongo.Itinerarios.UpdateOneAsync(i => i.Id == itinerarioId, update);

        TempData["Success"] = $"Tramo #{nuevoTramo.Orden} agregado al itinerario.";
        return RedirectToAction(nameof(Details), new { id = itinerarioId });
    }

    // POST: Itinerarios/EliminarTramo
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EliminarTramo(string itinerarioId, int tramoIdSql)
    {
        var update = Builders<Itinerario>.Update.PullFilter(i => i.Tramos, t => t.IdSql == tramoIdSql);
        await _mongo.Itinerarios.UpdateOneAsync(i => i.Id == itinerarioId, update);

        TempData["Success"] = "Tramo retirado del itinerario.";
        return RedirectToAction(nameof(Details), new { id = itinerarioId });
    }

    // GET: Itinerarios/Delete/id
    public async Task<IActionResult> Delete(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var itinerario = await _mongo.Itinerarios.Find(i => i.Id == id).FirstOrDefaultAsync();
        if (itinerario == null) return NotFound();

        return View(itinerario);
    }

    // POST: Itinerarios/Delete/id
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        await _mongo.Itinerarios.DeleteOneAsync(i => i.Id == id);
        TempData["Success"] = "Itinerario eliminado correctamente.";
        return RedirectToAction(nameof(Index));
    }
}
