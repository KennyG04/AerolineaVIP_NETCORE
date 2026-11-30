using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MoldeMVC_Core.Controllers;

[Authorize(Policy = "GestionAdministrativa")]
public class AeropuertosController : Controller
{
    private readonly MongoDbContext _mongo;

    public AeropuertosController(MongoDbContext mongo)
    {
        _mongo = mongo;
    }

    // GET: Aeropuertos
    public async Task<IActionResult> Index()
    {
        var aeropuertos = await _mongo.Aeropuertos
            .Find(FilterDefinition<Aeropuerto>.Empty)
            .SortBy(a => a.IdSql)
            .ToListAsync();
        return View(aeropuertos);
    }

    // GET: Aeropuertos/Details/id
    public async Task<IActionResult> Details(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var aeropuerto = await _mongo.Aeropuertos
            .Find(a => a.Id == id)
            .FirstOrDefaultAsync();
        if (aeropuerto == null) return NotFound();

        return View(aeropuerto);
    }

    // GET: Aeropuertos/Create
    public IActionResult Create()
    {
        return View(new Aeropuerto { Activo = true });
    }

    // POST: Aeropuertos/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("CodigoIATA,Nombre,Localidad,Activo")] Aeropuerto aeropuerto)
    {
        aeropuerto.CodigoIATA = (aeropuerto.CodigoIATA ?? string.Empty).Trim().ToUpperInvariant();

        var existente = await _mongo.Aeropuertos
            .Find(a => a.CodigoIATA == aeropuerto.CodigoIATA)
            .FirstOrDefaultAsync();
        if (existente != null)
        {
            ModelState.AddModelError("CodigoIATA", $"Ya existe un aeropuerto con código IATA '{aeropuerto.CodigoIATA}'.");
        }

        if (ModelState.IsValid)
        {
            aeropuerto.Id = ObjectId.GenerateNewId().ToString();
            aeropuerto.IdSql = await _mongo.GetNextIdSqlAsync("aeropuertos");

            await _mongo.Aeropuertos.InsertOneAsync(aeropuerto);
            TempData["Success"] = $"Aeropuerto {aeropuerto.CodigoIATA} - {aeropuerto.Localidad} registrado correctamente.";
            return RedirectToAction(nameof(Index));
        }

        return View(aeropuerto);
    }

    // GET: Aeropuertos/Edit/id
    public async Task<IActionResult> Edit(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var aeropuerto = await _mongo.Aeropuertos
            .Find(a => a.Id == id)
            .FirstOrDefaultAsync();
        if (aeropuerto == null) return NotFound();

        return View(aeropuerto);
    }

    // POST: Aeropuertos/Edit/id
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, [Bind("Id,IdSql,CodigoIATA,Nombre,Localidad,Activo")] Aeropuerto aeropuerto)
    {
        if (id != aeropuerto.Id) return NotFound();

        aeropuerto.CodigoIATA = (aeropuerto.CodigoIATA ?? string.Empty).Trim().ToUpperInvariant();

        var duplicado = await _mongo.Aeropuertos
            .Find(a => a.CodigoIATA == aeropuerto.CodigoIATA && a.Id != id)
            .FirstOrDefaultAsync();
        if (duplicado != null)
        {
            ModelState.AddModelError("CodigoIATA", $"El código IATA '{aeropuerto.CodigoIATA}' ya pertenece a otro aeropuerto.");
        }

        if (ModelState.IsValid)
        {
            var update = Builders<Aeropuerto>.Update
                .Set(a => a.CodigoIATA, aeropuerto.CodigoIATA)
                .Set(a => a.Nombre, aeropuerto.Nombre)
                .Set(a => a.Localidad, aeropuerto.Localidad)
                .Set(a => a.Activo, aeropuerto.Activo);

            await _mongo.Aeropuertos.UpdateOneAsync(a => a.Id == id, update);
            TempData["Success"] = $"Aeropuerto {aeropuerto.CodigoIATA} actualizado correctamente.";
            return RedirectToAction(nameof(Index));
        }

        return View(aeropuerto);
    }

    // GET: Aeropuertos/Delete/id
    public async Task<IActionResult> Delete(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var aeropuerto = await _mongo.Aeropuertos
            .Find(a => a.Id == id)
            .FirstOrDefaultAsync();
        if (aeropuerto == null) return NotFound();

        var rutasRelacionadas = await _mongo.Rutas
            .CountDocumentsAsync(r => r.Origen.AeropuertoId == id || r.Destino.AeropuertoId == id);
        ViewBag.RutasRelacionadas = rutasRelacionadas;

        return View(aeropuerto);
    }

    // POST: Aeropuertos/Delete/id
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var rutasRelacionadas = await _mongo.Rutas
            .CountDocumentsAsync(r => r.Origen.AeropuertoId == id || r.Destino.AeropuertoId == id);
        if (rutasRelacionadas > 0)
        {
            TempData["Error"] = $"No se puede eliminar el aeropuerto porque está referenciado en {rutasRelacionadas} ruta(s). Puede desactivarlo desde Editar.";
            return RedirectToAction(nameof(Index));
        }

        await _mongo.Aeropuertos.DeleteOneAsync(a => a.Id == id);
        TempData["Success"] = "Aeropuerto eliminado correctamente.";
        return RedirectToAction(nameof(Index));
    }
}
