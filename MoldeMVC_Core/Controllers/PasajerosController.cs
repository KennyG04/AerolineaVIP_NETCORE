using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MoldeMVC_Core.Controllers;

/// <summary>
/// Pantalla 9 y CRUD Scaffolding de Pasajeros (colección MongoDB: pasajeros).
/// </summary>
[Authorize(Policy = "AccesoPasajero")]
public class PasajerosController : Controller
{
    private readonly MongoDbContext _mongo;

    public PasajerosController(MongoDbContext mongo)
    {
        _mongo = mongo;
    }

    // GET: Pasajeros
    [Authorize(Policy = "OperacionCounter")]
    public async Task<IActionResult> Index(string? buscar)
    {
        var filter = FilterDefinition<Pasajero>.Empty;
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var regex = new BsonRegularExpression(buscar.Trim(), "i");
            filter = Builders<Pasajero>.Filter.Or(
                Builders<Pasajero>.Filter.Regex(p => p.NumeroDocumento, regex),
                Builders<Pasajero>.Filter.Regex(p => p.Nombres, regex),
                Builders<Pasajero>.Filter.Regex(p => p.Apellidos, regex),
                Builders<Pasajero>.Filter.Regex(p => p.Correo, regex)
            );
        }

        var pasajeros = await _mongo.Pasajeros
            .Find(filter)
            .SortByDescending(p => p.IdSql)
            .ToListAsync();

        ViewBag.Buscar = buscar;
        return View(pasajeros);
    }

    // GET: Pasajeros/Details/id
    [Authorize(Policy = "OperacionCounter")]
    public async Task<IActionResult> Details(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var pasajero = await _mongo.Pasajeros.Find(p => p.Id == id).FirstOrDefaultAsync();
        if (pasajero == null) return NotFound();

        var asignaciones = await _mongo.Asignaciones
            .Find(a => a.PasajeroId == id)
            .SortByDescending(a => a.FechaAsignacion)
            .ToListAsync();

        var vueloIds = asignaciones.Select(a => a.VueloId).Distinct().ToList();
        var vuelos = vueloIds.Count > 0
            ? await _mongo.Vuelos.Find(v => vueloIds.Contains(v.Id)).ToListAsync()
            : new List<Vuelo>();

        ViewBag.Asignaciones = asignaciones;
        ViewBag.VuelosDict = vuelos.ToDictionary(v => v.Id, v => v);
        return View(pasajero);
    }

    // Pantalla 9: GET Pasajeros/Create
    public IActionResult Create(string? returnUrl)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View(new Pasajero
        {
            TipoDocumento = new TipoDocumentoEmb { Codigo = "CEDULA", Descripcion = "Cédula de identidad" }
        });
    }

    // POST: Pasajeros/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        string tipoDocumentoCodigo,
        [Bind("NumeroDocumento,Nombres,Apellidos,FechaNacimiento,Correo,Telefono")] Pasajero pasajero,
        string? returnUrl)
    {
        ViewBag.ReturnUrl = returnUrl;

        tipoDocumentoCodigo = string.Equals(tipoDocumentoCodigo, "PASAPORTE", StringComparison.OrdinalIgnoreCase)
            ? "PASAPORTE"
            : "CEDULA";

        pasajero.TipoDocumento = new TipoDocumentoEmb
        {
            Codigo = tipoDocumentoCodigo,
            Descripcion = tipoDocumentoCodigo == "PASAPORTE" ? "Pasaporte" : "Cédula de identidad"
        };
        pasajero.NumeroDocumento = (pasajero.NumeroDocumento ?? string.Empty).Trim().ToUpperInvariant();
        pasajero.Nombres = (pasajero.Nombres ?? string.Empty).Trim();
        pasajero.Apellidos = (pasajero.Apellidos ?? string.Empty).Trim();
        pasajero.Correo = string.IsNullOrWhiteSpace(pasajero.Correo) ? null : pasajero.Correo.Trim();
        pasajero.Telefono = string.IsNullOrWhiteSpace(pasajero.Telefono) ? null : pasajero.Telefono.Trim();

        var duplicado = await _mongo.Pasajeros
            .Find(p => p.TipoDocumento.Codigo == pasajero.TipoDocumento.Codigo && p.NumeroDocumento == pasajero.NumeroDocumento)
            .FirstOrDefaultAsync();
        if (duplicado != null)
        {
            ModelState.AddModelError("NumeroDocumento",
                $"Ya existe un pasajero registrado con {pasajero.TipoDocumento.Descripcion} N.º {pasajero.NumeroDocumento} ({duplicado.NombreCompleto}).");
        }

        if (ModelState.IsValid)
        {
            pasajero.Id = ObjectId.GenerateNewId().ToString();
            pasajero.IdSql = await _mongo.GetNextIdSqlAsync("pasajeros");
            pasajero.FechaRegistro = DateTime.UtcNow;
            if (pasajero.FechaNacimiento.HasValue)
            {
                pasajero.FechaNacimiento = DateTime.SpecifyKind(pasajero.FechaNacimiento.Value.Date, DateTimeKind.Utc);
            }

            await _mongo.Pasajeros.InsertOneAsync(pasajero);
            TempData["Success"] = $"Pasajero {pasajero.NombreCompleto} ({pasajero.DocumentoFormateado}) registrado correctamente.";

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            if (User.IsInRole(IdentitySeeder.RolSuperusuario) || User.IsInRole(IdentitySeeder.RolAdministrador) || User.IsInRole(IdentitySeeder.RolCounter))
            {
                return RedirectToAction(nameof(Index));
            }

            return RedirectToAction("Buscar", "VuelosPublico");
        }

        return View(pasajero);
    }

    // GET: Pasajeros/Edit/id
    [Authorize(Policy = "OperacionCounter")]
    public async Task<IActionResult> Edit(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var pasajero = await _mongo.Pasajeros.Find(p => p.Id == id).FirstOrDefaultAsync();
        if (pasajero == null) return NotFound();

        return View(pasajero);
    }

    // POST: Pasajeros/Edit/id
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "OperacionCounter")]
    public async Task<IActionResult> Edit(
        string id,
        string tipoDocumentoCodigo,
        [Bind("Id,IdSql,NumeroDocumento,Nombres,Apellidos,FechaNacimiento,Correo,Telefono")] Pasajero pasajero)
    {
        if (id != pasajero.Id) return NotFound();

        tipoDocumentoCodigo = string.Equals(tipoDocumentoCodigo, "PASAPORTE", StringComparison.OrdinalIgnoreCase)
            ? "PASAPORTE"
            : "CEDULA";

        pasajero.TipoDocumento = new TipoDocumentoEmb
        {
            Codigo = tipoDocumentoCodigo,
            Descripcion = tipoDocumentoCodigo == "PASAPORTE" ? "Pasaporte" : "Cédula de identidad"
        };
        pasajero.NumeroDocumento = (pasajero.NumeroDocumento ?? string.Empty).Trim().ToUpperInvariant();
        pasajero.Correo = string.IsNullOrWhiteSpace(pasajero.Correo) ? null : pasajero.Correo.Trim();
        pasajero.Telefono = string.IsNullOrWhiteSpace(pasajero.Telefono) ? null : pasajero.Telefono.Trim();

        var duplicado = await _mongo.Pasajeros
            .Find(p => p.TipoDocumento.Codigo == pasajero.TipoDocumento.Codigo
                && p.NumeroDocumento == pasajero.NumeroDocumento
                && p.Id != id)
            .FirstOrDefaultAsync();
        if (duplicado != null)
        {
            ModelState.AddModelError("NumeroDocumento", $"Ya existe otro pasajero con documento {pasajero.NumeroDocumento}.");
        }

        if (ModelState.IsValid)
        {
            DateTime? fnac = pasajero.FechaNacimiento.HasValue
                ? DateTime.SpecifyKind(pasajero.FechaNacimiento.Value.Date, DateTimeKind.Utc)
                : null;

            var update = Builders<Pasajero>.Update
                .Set(p => p.TipoDocumento, pasajero.TipoDocumento)
                .Set(p => p.NumeroDocumento, pasajero.NumeroDocumento)
                .Set(p => p.Nombres, pasajero.Nombres.Trim())
                .Set(p => p.Apellidos, pasajero.Apellidos.Trim())
                .Set(p => p.FechaNacimiento, fnac)
                .Set(p => p.Correo, pasajero.Correo)
                .Set(p => p.Telefono, pasajero.Telefono);

            await _mongo.Pasajeros.UpdateOneAsync(p => p.Id == id, update);
            TempData["Success"] = $"Datos del pasajero {pasajero.NombreCompleto} actualizados.";
            return RedirectToAction(nameof(Index));
        }

        return View(pasajero);
    }

    // GET: Pasajeros/Delete/id
    [Authorize(Policy = "GestionAdministrativa")]
    public async Task<IActionResult> Delete(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var pasajero = await _mongo.Pasajeros.Find(p => p.Id == id).FirstOrDefaultAsync();
        if (pasajero == null) return NotFound();

        var asignaciones = await _mongo.Asignaciones.CountDocumentsAsync(a => a.PasajeroId == id);
        ViewBag.AsignacionesRelacionadas = asignaciones;

        return View(pasajero);
    }

    // POST: Pasajeros/Delete/id
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "GestionAdministrativa")]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var asignaciones = await _mongo.Asignaciones.CountDocumentsAsync(a => a.PasajeroId == id);
        if (asignaciones > 0)
        {
            TempData["Error"] = $"No se puede eliminar el pasajero porque cuenta con {asignaciones} registro(s) de vuelo/reserva asociados.";
            return RedirectToAction(nameof(Index));
        }

        await _mongo.Pasajeros.DeleteOneAsync(p => p.Id == id);
        TempData["Success"] = "Pasajero eliminado correctamente.";
        return RedirectToAction(nameof(Index));
    }
}
