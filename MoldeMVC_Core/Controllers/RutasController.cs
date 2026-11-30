using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MoldeMVC_Core.Controllers;

[Authorize(Policy = "GestionAdministrativa")]
public class RutasController : Controller
{
    private readonly MongoDbContext _mongo;

    public RutasController(MongoDbContext mongo)
    {
        _mongo = mongo;
    }

    // GET: Rutas
    public async Task<IActionResult> Index()
    {
        var rutas = await _mongo.Rutas
            .Find(FilterDefinition<Ruta>.Empty)
            .SortBy(r => r.IdSql)
            .ToListAsync();
        return View(rutas);
    }

    // GET: Rutas/Details/id
    public async Task<IActionResult> Details(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var ruta = await _mongo.Rutas.Find(r => r.Id == id).FirstOrDefaultAsync();
        if (ruta == null) return NotFound();

        return View(ruta);
    }

    // GET: Rutas/Create
    public async Task<IActionResult> Create()
    {
        await CargarAeropuertosViewBagAsync();
        return View(new Ruta { Activa = true, TarifaReferencial = 450.00m });
    }

    // POST: Rutas/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string origenId, string destinoId, decimal tarifaReferencial, bool activa)
    {
        await CargarAeropuertosViewBagAsync(origenId, destinoId);

        if (string.IsNullOrWhiteSpace(origenId) || string.IsNullOrWhiteSpace(destinoId))
        {
            ModelState.AddModelError(string.Empty, "Debe seleccionar el aeropuerto de origen y el aeropuerto de destino.");
            return View(new Ruta { TarifaReferencial = tarifaReferencial, Activa = activa });
        }

        if (origenId == destinoId)
        {
            ModelState.AddModelError(string.Empty, "El aeropuerto de origen y destino no pueden ser iguales.");
            return View(new Ruta { TarifaReferencial = tarifaReferencial, Activa = activa });
        }

        if (tarifaReferencial <= 0)
        {
            ModelState.AddModelError("TarifaReferencial", "La tarifa referencial debe ser mayor a 0.");
            return View(new Ruta { TarifaReferencial = tarifaReferencial, Activa = activa });
        }

        var origen = await _mongo.Aeropuertos.Find(a => a.Id == origenId).FirstOrDefaultAsync();
        var destino = await _mongo.Aeropuertos.Find(a => a.Id == destinoId).FirstOrDefaultAsync();
        if (origen == null || destino == null)
        {
            ModelState.AddModelError(string.Empty, "Los aeropuertos seleccionados no son válidos.");
            return View(new Ruta { TarifaReferencial = tarifaReferencial, Activa = activa });
        }

        var duplicada = await _mongo.Rutas
            .Find(r => r.Origen.AeropuertoId == origenId && r.Destino.AeropuertoId == destinoId)
            .FirstOrDefaultAsync();
        if (duplicada != null)
        {
            ModelState.AddModelError(string.Empty, $"Ya existe una ruta registrada para {origen.CodigoIATA} → {destino.CodigoIATA}.");
            return View(new Ruta { TarifaReferencial = tarifaReferencial, Activa = activa });
        }

        var nuevaRuta = new Ruta
        {
            Id = ObjectId.GenerateNewId().ToString(),
            IdSql = await _mongo.GetNextIdSqlAsync("rutas"),
            Origen = new AeropuertoResumen
            {
                AeropuertoId = origen.Id,
                CodigoIATA = origen.CodigoIATA,
                Nombre = origen.Nombre,
                Localidad = origen.Localidad
            },
            Destino = new AeropuertoResumen
            {
                AeropuertoId = destino.Id,
                CodigoIATA = destino.CodigoIATA,
                Nombre = destino.Nombre,
                Localidad = destino.Localidad
            },
            TarifaReferencial = tarifaReferencial,
            Activa = activa,
            Frecuencias = new List<Frecuencia>()
        };

        await _mongo.Rutas.InsertOneAsync(nuevaRuta);
        TempData["Success"] = $"Ruta {nuevaRuta.DescripcionRuta} creada correctamente. Puede agregar frecuencias desde Detalles.";
        return RedirectToAction(nameof(Details), new { id = nuevaRuta.Id });
    }

    // GET: Rutas/Edit/id
    public async Task<IActionResult> Edit(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var ruta = await _mongo.Rutas.Find(r => r.Id == id).FirstOrDefaultAsync();
        if (ruta == null) return NotFound();

        await CargarAeropuertosViewBagAsync(ruta.Origen.AeropuertoId, ruta.Destino.AeropuertoId);
        return View(ruta);
    }

    // POST: Rutas/Edit/id
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, string origenId, string destinoId, decimal tarifaReferencial, bool activa)
    {
        var existente = await _mongo.Rutas.Find(r => r.Id == id).FirstOrDefaultAsync();
        if (existente == null) return NotFound();

        await CargarAeropuertosViewBagAsync(origenId, destinoId);

        if (origenId == destinoId)
        {
            ModelState.AddModelError(string.Empty, "El aeropuerto de origen y destino no pueden ser iguales.");
            return View(existente);
        }

        if (tarifaReferencial <= 0)
        {
            ModelState.AddModelError("TarifaReferencial", "La tarifa referencial debe ser mayor a 0.");
            return View(existente);
        }

        var origen = await _mongo.Aeropuertos.Find(a => a.Id == origenId).FirstOrDefaultAsync();
        var destino = await _mongo.Aeropuertos.Find(a => a.Id == destinoId).FirstOrDefaultAsync();
        if (origen == null || destino == null)
        {
            ModelState.AddModelError(string.Empty, "Los aeropuertos seleccionados no son válidos.");
            return View(existente);
        }

        var update = Builders<Ruta>.Update
            .Set(r => r.Origen, new AeropuertoResumen
            {
                AeropuertoId = origen.Id,
                CodigoIATA = origen.CodigoIATA,
                Nombre = origen.Nombre,
                Localidad = origen.Localidad
            })
            .Set(r => r.Destino, new AeropuertoResumen
            {
                AeropuertoId = destino.Id,
                CodigoIATA = destino.CodigoIATA,
                Nombre = destino.Nombre,
                Localidad = destino.Localidad
            })
            .Set(r => r.TarifaReferencial, tarifaReferencial)
            .Set(r => r.Activa, activa);

        await _mongo.Rutas.UpdateOneAsync(r => r.Id == id, update);
        TempData["Success"] = "Ruta actualizada correctamente.";
        return RedirectToAction(nameof(Index));
    }

    // POST: Rutas/AgregarFrecuencia
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AgregarFrecuencia(string rutaId, int diaSemana, string horaSalida, string horaLlegada)
    {
        var ruta = await _mongo.Rutas.Find(r => r.Id == rutaId).FirstOrDefaultAsync();
        if (ruta == null) return NotFound();

        if (diaSemana < 1 || diaSemana > 7)
        {
            TempData["Error"] = "El día de la semana debe estar entre 1 (Lunes) y 7 (Domingo).";
            return RedirectToAction(nameof(Details), new { id = rutaId });
        }

        var hSalida = NormalizarHora(horaSalida);
        var hLlegada = NormalizarHora(horaLlegada);

        if (!TimeSpan.TryParse(hSalida, out var tsSalida) || !TimeSpan.TryParse(hLlegada, out var tsLlegada) || tsLlegada <= tsSalida)
        {
            TempData["Error"] = "Las horas de salida y llegada son inválidas (la llegada debe ser posterior a la salida).";
            return RedirectToAction(nameof(Details), new { id = rutaId });
        }

        var nuevaFrecuencia = new Frecuencia
        {
            IdSql = await _mongo.GetNextSubdocumentIdAsync("rutas", "frecuencias"),
            DiaSemana = diaSemana,
            HoraSalida = hSalida,
            HoraLlegada = hLlegada,
            Activa = true
        };

        var update = Builders<Ruta>.Update.Push(r => r.Frecuencias, nuevaFrecuencia);
        await _mongo.Rutas.UpdateOneAsync(r => r.Id == rutaId, update);

        TempData["Success"] = $"Frecuencia ({nuevaFrecuencia.DiaSemanaNombre} {nuevaFrecuencia.HorarioResumen}) agregada correctamente.";
        return RedirectToAction(nameof(Details), new { id = rutaId });
    }

    // POST: Rutas/EliminarFrecuencia
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EliminarFrecuencia(string rutaId, int frecuenciaIdSql)
    {
        var update = Builders<Ruta>.Update.PullFilter(r => r.Frecuencias, f => f.IdSql == frecuenciaIdSql);
        await _mongo.Rutas.UpdateOneAsync(r => r.Id == rutaId, update);

        TempData["Success"] = "Frecuencia eliminada de la ruta.";
        return RedirectToAction(nameof(Details), new { id = rutaId });
    }

    // GET: Rutas/Delete/id
    public async Task<IActionResult> Delete(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var ruta = await _mongo.Rutas.Find(r => r.Id == id).FirstOrDefaultAsync();
        if (ruta == null) return NotFound();

        var vuelosRelacionados = await _mongo.Vuelos.CountDocumentsAsync(v => v.Ruta.RutaId == id);
        ViewBag.VuelosRelacionados = vuelosRelacionados;
        return View(ruta);
    }

    // POST: Rutas/Delete/id
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var vuelosRelacionados = await _mongo.Vuelos.CountDocumentsAsync(v => v.Ruta.RutaId == id);
        if (vuelosRelacionados > 0)
        {
            TempData["Error"] = $"No se puede eliminar la ruta porque tiene {vuelosRelacionados} vuelo(s) asociado(s). Puede desactivarla desde Editar.";
            return RedirectToAction(nameof(Index));
        }

        await _mongo.Rutas.DeleteOneAsync(r => r.Id == id);
        TempData["Success"] = "Ruta eliminada correctamente.";
        return RedirectToAction(nameof(Index));
    }

    private async Task CargarAeropuertosViewBagAsync(string? origenId = null, string? destinoId = null)
    {
        var aeropuertos = await _mongo.Aeropuertos
            .Find(a => a.Activo)
            .SortBy(a => a.IdSql)
            .ToListAsync();

        ViewBag.AeropuertosOrigen = new SelectList(aeropuertos, "Id", "EtiquetaCompleta", origenId);
        ViewBag.AeropuertosDestino = new SelectList(aeropuertos, "Id", "EtiquetaCompleta", destinoId);
    }

    private static string NormalizarHora(string hora)
    {
        hora = (hora ?? string.Empty).Trim();
        return hora.Length == 5 ? $"{hora}:00" : hora;
    }
}
