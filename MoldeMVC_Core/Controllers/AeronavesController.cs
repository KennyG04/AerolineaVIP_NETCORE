using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MoldeMVC_Core.Controllers;

/// <summary>
/// Pantalla 19: Administración de Aeronaves (Flota Embraer Phenom 300E - capacidad máxima estricta de 7 asientos).
/// </summary>
[Authorize(Policy = "GestionAdministrativa")]
public class AeronavesController : Controller
{
    private readonly MongoDbContext _mongo;

    public AeronavesController(MongoDbContext mongo)
    {
        _mongo = mongo;
    }

    // GET: Aeronaves
    public async Task<IActionResult> Index()
    {
        var aeronaves = await _mongo.Aeronaves
            .Find(FilterDefinition<Aeronave>.Empty)
            .SortBy(a => a.IdSql)
            .ToListAsync();

        var vuelosPorAeronave = new Dictionary<string, long>();
        foreach (var aeronave in aeronaves)
        {
            vuelosPorAeronave[aeronave.Id] = await _mongo.Vuelos
                .CountDocumentsAsync(v => v.Aeronave != null && v.Aeronave.AeronaveId == aeronave.Id && v.Estado != "CANCELADO");
        }
        ViewBag.VuelosPorAeronave = vuelosPorAeronave;

        return View(aeronaves);
    }

    // GET: Aeronaves/Details/id
    public async Task<IActionResult> Details(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var aeronave = await _mongo.Aeronaves.Find(a => a.Id == id).FirstOrDefaultAsync();
        if (aeronave == null) return NotFound();

        var vuelosAsignados = await _mongo.Vuelos
            .Find(v => v.Aeronave != null && v.Aeronave.AeronaveId == id)
            .SortByDescending(v => v.FechaOperacion)
            .Limit(10)
            .ToListAsync();
        ViewBag.VuelosAsignados = vuelosAsignados;

        return View(aeronave);
    }

    // GET: Aeronaves/Create
    public IActionResult Create()
    {
        return View(new Aeronave
        {
            Estado = "DISPONIBLE",
            Modelo = new ModeloAeronave
            {
                IdSql = 1,
                Fabricante = "Embraer",
                Nombre = "Phenom 300E",
                CapacidadAsientos = Aeronave.CapacidadMaximaPermitida
            }
        });
    }

    // POST: Aeronaves/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string matricula, string estado, string fabricante, string modeloNombre, int capacidadAsientos)
    {
        matricula = (matricula ?? string.Empty).Trim().ToUpperInvariant();
        fabricante = string.IsNullOrWhiteSpace(fabricante) ? "Embraer" : fabricante.Trim();
        modeloNombre = string.IsNullOrWhiteSpace(modeloNombre) ? "Phenom 300E" : modeloNombre.Trim();
        estado = string.IsNullOrWhiteSpace(estado) ? "DISPONIBLE" : estado.Trim().ToUpperInvariant();

        var aeronave = new Aeronave
        {
            Matricula = matricula,
            Estado = estado,
            Modelo = new ModeloAeronave
            {
                IdSql = 1,
                Fabricante = fabricante,
                Nombre = modeloNombre,
                CapacidadAsientos = capacidadAsientos
            }
        };

        if (string.IsNullOrWhiteSpace(matricula))
        {
            ModelState.AddModelError("Matricula", "La matrícula es obligatoria (ej. AV-04).");
        }

        // REGLA ESTRICTA DE NEGOCIO: Máximo 7 asientos
        if (capacidadAsientos < 1 || capacidadAsientos > Aeronave.CapacidadMaximaPermitida)
        {
            ModelState.AddModelError("Modelo.CapacidadAsientos",
                $"La capacidad máxima estricta de la flota de Aerolínea VIP es de {Aeronave.CapacidadMaximaPermitida} asientos.");
        }

        var duplicada = await _mongo.Aeronaves.Find(a => a.Matricula == matricula).FirstOrDefaultAsync();
        if (duplicada != null)
        {
            ModelState.AddModelError("Matricula", $"Ya existe una aeronave con matrícula '{matricula}'.");
        }

        if (ModelState.IsValid)
        {
            aeronave.Id = ObjectId.GenerateNewId().ToString();
            aeronave.IdSql = await _mongo.GetNextIdSqlAsync("aeronaves");
            aeronave.Asientos = Aeronave.CrearAsientosEstandarPhenom300E()
                .Take(capacidadAsientos)
                .ToList();

            await _mongo.Aeronaves.InsertOneAsync(aeronave);
            TempData["Success"] = $"Aeronave {aeronave.Matricula} ({aeronave.Modelo.Fabricante} {aeronave.Modelo.Nombre}) registrada con {aeronave.Asientos.Count} asientos.";
            return RedirectToAction(nameof(Index));
        }

        return View(aeronave);
    }

    // GET: Aeronaves/Edit/id
    public async Task<IActionResult> Edit(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var aeronave = await _mongo.Aeronaves.Find(a => a.Id == id).FirstOrDefaultAsync();
        if (aeronave == null) return NotFound();

        return View(aeronave);
    }

    // POST: Aeronaves/Edit/id
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, string matricula, string estado, string fabricante, string modeloNombre, int capacidadAsientos)
    {
        var existente = await _mongo.Aeronaves.Find(a => a.Id == id).FirstOrDefaultAsync();
        if (existente == null) return NotFound();

        matricula = (matricula ?? string.Empty).Trim().ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(matricula))
        {
            ModelState.AddModelError("Matricula", "La matrícula es obligatoria.");
        }

        if (capacidadAsientos < 1 || capacidadAsientos > Aeronave.CapacidadMaximaPermitida)
        {
            ModelState.AddModelError("Modelo.CapacidadAsientos",
                $"Capacidad inválida: máximo permitido {Aeronave.CapacidadMaximaPermitida} asientos.");
        }

        var duplicada = await _mongo.Aeronaves.Find(a => a.Matricula == matricula && a.Id != id).FirstOrDefaultAsync();
        if (duplicada != null)
        {
            ModelState.AddModelError("Matricula", $"La matrícula '{matricula}' ya está asignada a otra aeronave.");
        }

        if (ModelState.IsValid)
        {
            var asientosActualizados = Aeronave.CrearAsientosEstandarPhenom300E()
                .Take(capacidadAsientos)
                .ToList();

            var update = Builders<Aeronave>.Update
                .Set(a => a.Matricula, matricula)
                .Set(a => a.Estado, estado)
                .Set(a => a.Modelo.Fabricante, fabricante.Trim())
                .Set(a => a.Modelo.Nombre, modeloNombre.Trim())
                .Set(a => a.Modelo.CapacidadAsientos, capacidadAsientos)
                .Set(a => a.Asientos, asientosActualizados);

            await _mongo.Aeronaves.UpdateOneAsync(a => a.Id == id, update);
            TempData["Success"] = $"Aeronave {matricula} actualizada correctamente.";
            return RedirectToAction(nameof(Index));
        }

        existente.Matricula = matricula;
        existente.Estado = estado;
        existente.Modelo.Fabricante = fabricante;
        existente.Modelo.Nombre = modeloNombre;
        existente.Modelo.CapacidadAsientos = capacidadAsientos;
        return View(existente);
    }

    // GET: Aeronaves/Delete/id
    public async Task<IActionResult> Delete(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var aeronave = await _mongo.Aeronaves.Find(a => a.Id == id).FirstOrDefaultAsync();
        if (aeronave == null) return NotFound();

        var vuelosRelacionados = await _mongo.Vuelos
            .CountDocumentsAsync(v => v.Aeronave != null && v.Aeronave.AeronaveId == id);
        ViewBag.VuelosRelacionados = vuelosRelacionados;

        return View(aeronave);
    }

    // POST: Aeronaves/Delete/id
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var vuelosRelacionados = await _mongo.Vuelos
            .CountDocumentsAsync(v => v.Aeronave != null && v.Aeronave.AeronaveId == id);
        if (vuelosRelacionados > 0)
        {
            TempData["Error"] = $"No se puede eliminar la aeronave porque está asignada a {vuelosRelacionados} vuelo(s). Cambie su estado a NO_DISPONIBLE.";
            return RedirectToAction(nameof(Index));
        }

        await _mongo.Aeronaves.DeleteOneAsync(a => a.Id == id);
        TempData["Success"] = "Aeronave eliminada correctamente.";
        return RedirectToAction(nameof(Index));
    }
}
