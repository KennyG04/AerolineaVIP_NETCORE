using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Services;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MoldeMVC_Core.Controllers;

/// <summary>
/// Pantalla 18 (Vuelos): CRUD administrativo con validación de días por ruta y conflictos horarios de aeronaves.
/// </summary>
[Authorize(Policy = "GestionAdministrativa")]
public class VuelosController : Controller
{
    private readonly MongoDbContext _mongo;
    private readonly ReglasNegocioService _reglas;

    public VuelosController(MongoDbContext mongo, ReglasNegocioService reglas)
    {
        _mongo = mongo;
        _reglas = reglas;
    }

    // GET: Vuelos
    public async Task<IActionResult> Index(string? estado, string? rutaId)
    {
        var filterBuilder = Builders<Vuelo>.Filter;
        var filter = FilterDefinition<Vuelo>.Empty;

        if (!string.IsNullOrWhiteSpace(estado))
        {
            filter &= filterBuilder.Eq(v => v.Estado, estado);
        }

        if (!string.IsNullOrWhiteSpace(rutaId))
        {
            filter &= filterBuilder.Eq(v => v.Ruta.RutaId, rutaId);
        }

        var vuelos = await _mongo.Vuelos
            .Find(filter)
            .SortByDescending(v => v.FechaOperacion)
            .ThenBy(v => v.Frecuencia.HoraSalida)
            .ToListAsync();

        var ocupacionPorVuelo = new Dictionary<string, int>();
        foreach (var vuelo in vuelos)
        {
            ocupacionPorVuelo[vuelo.Id] = await _reglas.ContarAsientosOcupadosAsync(vuelo.Id);
        }

        var rutas = await _mongo.Rutas.Find(FilterDefinition<Ruta>.Empty).SortBy(r => r.IdSql).ToListAsync();
        ViewBag.RutasFiltro = new SelectList(rutas, "Id", "DescripcionRuta", rutaId);
        ViewBag.EstadoFiltro = estado;
        ViewBag.OcupacionPorVuelo = ocupacionPorVuelo;

        return View(vuelos);
    }

    // GET: Vuelos/Details/id
    public async Task<IActionResult> Details(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var vuelo = await _mongo.Vuelos.Find(v => v.Id == id).FirstOrDefaultAsync();
        if (vuelo == null) return NotFound();

        var asignaciones = await _mongo.Asignaciones
            .Find(a => a.VueloId == id && (a.Estado == "CONFIRMADA" || a.Estado == "PENDIENTE"))
            .SortBy(a => a.NumeroAsiento)
            .ToListAsync();

        var pasajeroIds = asignaciones.Select(a => a.PasajeroId).Distinct().ToList();
        var pasajeros = pasajeroIds.Count > 0
            ? await _mongo.Pasajeros.Find(p => pasajeroIds.Contains(p.Id)).ToListAsync()
            : new List<Pasajero>();

        ViewBag.Asignaciones = asignaciones;
        ViewBag.PasajerosDict = pasajeros.ToDictionary(p => p.Id, p => p);
        ViewBag.MapaAsientos = await _reglas.ObtenerMapaEstadosAsientosAsync(id);

        return View(vuelo);
    }

    // GET: Vuelos/Create
    public async Task<IActionResult> Create()
    {
        await CargarCombosAsync();
        return View(new Vuelo
        {
            FechaOperacion = DateTime.Today.AddDays(1),
            Estado = "PROGRAMADO",
            Frecuencia = new FrecuenciaResumenVuelo { HoraSalida = "09:00:00", HoraLlegada = "10:00:00" }
        });
    }

    // POST: Vuelos/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        string rutaId,
        DateTime fechaOperacion,
        string horaSalida,
        string horaLlegada,
        string? aeronaveId,
        string estado)
    {
        await CargarCombosAsync(rutaId, aeronaveId);

        var hSalida = NormalizarHora(horaSalida);
        var hLlegada = NormalizarHora(horaLlegada);

        var modeloRetorno = new Vuelo
        {
            FechaOperacion = fechaOperacion,
            Estado = string.IsNullOrWhiteSpace(estado) ? "PROGRAMADO" : estado,
            Frecuencia = new FrecuenciaResumenVuelo { HoraSalida = hSalida, HoraLlegada = hLlegada }
        };

        var ruta = await _mongo.Rutas.Find(r => r.Id == rutaId).FirstOrDefaultAsync();
        if (ruta == null)
        {
            ModelState.AddModelError(string.Empty, "Debe seleccionar una ruta válida.");
            return View(modeloRetorno);
        }

        // Regla de negocio: Validar días de operación por ruta
        var validacionDia = _reglas.ValidarDiaOperacionRuta(ruta, fechaOperacion);
        if (!validacionDia.EsValido)
        {
            ModelState.AddModelError("FechaOperacion", validacionDia.MensajeError);
        }

        AeronaveResumenVuelo? aeronaveEmb = null;
        if (!string.IsNullOrWhiteSpace(aeronaveId))
        {
            var aeronave = await _mongo.Aeronaves.Find(a => a.Id == aeronaveId).FirstOrDefaultAsync();
            if (aeronave == null)
            {
                ModelState.AddModelError(string.Empty, "La aeronave seleccionada no existe.");
            }
            else if (aeronave.Estado != "DISPONIBLE")
            {
                ModelState.AddModelError(string.Empty, $"La aeronave {aeronave.Matricula} se encuentra en estado {aeronave.Estado} y no es elegible para asignación.");
            }
            else
            {
                // Regla de negocio: Sin conflictos horarios para una misma aeronave
                var conflicto = await _reglas.ValidarConflictoHorarioAeronaveAsync(aeronave.Id, fechaOperacion, hSalida, hLlegada);
                if (conflicto.TieneConflicto)
                {
                    ModelState.AddModelError(string.Empty, conflicto.MensajeError);
                }

                aeronaveEmb = new AeronaveResumenVuelo
                {
                    AeronaveId = aeronave.Id,
                    Matricula = aeronave.Matricula,
                    Modelo = aeronave.Modelo.Nombre,
                    Fabricante = aeronave.Modelo.Fabricante,
                    CapacidadAsientos = Math.Min(aeronave.Modelo.CapacidadAsientos, Aeronave.CapacidadMaximaPermitida)
                };
            }
        }

        if (!TimeSpan.TryParse(hSalida, out var tsSalida) || !TimeSpan.TryParse(hLlegada, out var tsLlegada) || tsLlegada <= tsSalida)
        {
            ModelState.AddModelError(string.Empty, "La hora de llegada debe ser posterior a la hora de salida.");
        }

        if (ModelState.IsValid)
        {
            int diaSemana = Frecuencia.ConvertirDayOfWeek(fechaOperacion.DayOfWeek);
            var frecCoincidente = ruta.Frecuencias.FirstOrDefault(f => f.DiaSemana == diaSemana && f.HoraSalida == hSalida);

            var nuevoVuelo = new Vuelo
            {
                Id = ObjectId.GenerateNewId().ToString(),
                IdSql = await _mongo.GetNextIdSqlAsync("vuelos"),
                FechaOperacion = DateTime.SpecifyKind(fechaOperacion.Date, DateTimeKind.Utc),
                Estado = modeloRetorno.Estado,
                Ruta = new RutaResumenVuelo
                {
                    RutaId = ruta.Id,
                    TarifaReferencial = ruta.TarifaReferencial,
                    Origen = ruta.Origen,
                    Destino = ruta.Destino
                },
                Frecuencia = new FrecuenciaResumenVuelo
                {
                    IdSql = frecCoincidente?.IdSql ?? 0,
                    DiaSemana = diaSemana,
                    HoraSalida = hSalida,
                    HoraLlegada = hLlegada
                },
                Aeronave = aeronaveEmb
            };

            await _mongo.Vuelos.InsertOneAsync(nuevoVuelo);
            TempData["Success"] = $"Vuelo {nuevoVuelo.CodigoVuelo} ({nuevoVuelo.RutaCorta} · {fechaOperacion:dd/MM/yyyy} {nuevoVuelo.HorarioCorto}) programado correctamente.";
            return RedirectToAction(nameof(Index));
        }

        return View(modeloRetorno);
    }

    // GET: Vuelos/Edit/id
    public async Task<IActionResult> Edit(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var vuelo = await _mongo.Vuelos.Find(v => v.Id == id).FirstOrDefaultAsync();
        if (vuelo == null) return NotFound();

        await CargarCombosAsync(vuelo.Ruta.RutaId, vuelo.Aeronave?.AeronaveId);
        return View(vuelo);
    }

    // POST: Vuelos/Edit/id
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        string id,
        string rutaId,
        DateTime fechaOperacion,
        string horaSalida,
        string horaLlegada,
        string? aeronaveId,
        string estado)
    {
        var existente = await _mongo.Vuelos.Find(v => v.Id == id).FirstOrDefaultAsync();
        if (existente == null) return NotFound();

        await CargarCombosAsync(rutaId, aeronaveId);

        var hSalida = NormalizarHora(horaSalida);
        var hLlegada = NormalizarHora(horaLlegada);

        var ruta = await _mongo.Rutas.Find(r => r.Id == rutaId).FirstOrDefaultAsync();
        if (ruta == null)
        {
            ModelState.AddModelError(string.Empty, "Ruta no encontrada.");
            return View(existente);
        }

        if (estado != "CANCELADO")
        {
            var validacionDia = _reglas.ValidarDiaOperacionRuta(ruta, fechaOperacion);
            if (!validacionDia.EsValido)
            {
                ModelState.AddModelError("FechaOperacion", validacionDia.MensajeError);
            }
        }

        AeronaveResumenVuelo? aeronaveEmb = null;
        if (!string.IsNullOrWhiteSpace(aeronaveId))
        {
            var aeronave = await _mongo.Aeronaves.Find(a => a.Id == aeronaveId).FirstOrDefaultAsync();
            if (aeronave == null)
            {
                ModelState.AddModelError(string.Empty, "La aeronave seleccionada no existe.");
            }
            else if (aeronave.Estado != "DISPONIBLE" && existente.Aeronave?.AeronaveId != aeronaveId)
            {
                ModelState.AddModelError(string.Empty, $"La aeronave {aeronave.Matricula} está {aeronave.Estado}.");
            }
            else
            {
                if (estado != "CANCELADO")
                {
                    var conflicto = await _reglas.ValidarConflictoHorarioAeronaveAsync(aeronave.Id, fechaOperacion, hSalida, hLlegada, id);
                    if (conflicto.TieneConflicto)
                    {
                        ModelState.AddModelError(string.Empty, conflicto.MensajeError);
                    }
                }

                aeronaveEmb = new AeronaveResumenVuelo
                {
                    AeronaveId = aeronave.Id,
                    Matricula = aeronave.Matricula,
                    Modelo = aeronave.Modelo.Nombre,
                    Fabricante = aeronave.Modelo.Fabricante,
                    CapacidadAsientos = Math.Min(aeronave.Modelo.CapacidadAsientos, Aeronave.CapacidadMaximaPermitida)
                };
            }
        }

        if (ModelState.IsValid)
        {
            int diaSemana = Frecuencia.ConvertirDayOfWeek(fechaOperacion.DayOfWeek);
            var frecCoincidente = ruta.Frecuencias.FirstOrDefault(f => f.DiaSemana == diaSemana && f.HoraSalida == hSalida);

            var update = Builders<Vuelo>.Update
                .Set(v => v.FechaOperacion, DateTime.SpecifyKind(fechaOperacion.Date, DateTimeKind.Utc))
                .Set(v => v.Estado, estado)
                .Set(v => v.Ruta, new RutaResumenVuelo
                {
                    RutaId = ruta.Id,
                    TarifaReferencial = ruta.TarifaReferencial,
                    Origen = ruta.Origen,
                    Destino = ruta.Destino
                })
                .Set(v => v.Frecuencia, new FrecuenciaResumenVuelo
                {
                    IdSql = frecCoincidente?.IdSql ?? existente.Frecuencia.IdSql,
                    DiaSemana = diaSemana,
                    HoraSalida = hSalida,
                    HoraLlegada = hLlegada
                })
                .Set(v => v.Aeronave, aeronaveEmb);

            await _mongo.Vuelos.UpdateOneAsync(v => v.Id == id, update);
            TempData["Success"] = $"Vuelo {existente.CodigoVuelo} actualizado correctamente.";
            return RedirectToAction(nameof(Index));
        }

        existente.FechaOperacion = fechaOperacion;
        existente.Estado = estado;
        existente.Frecuencia.HoraSalida = hSalida;
        existente.Frecuencia.HoraLlegada = hLlegada;
        return View(existente);
    }

    // GET: Vuelos/Delete/id
    public async Task<IActionResult> Delete(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var vuelo = await _mongo.Vuelos.Find(v => v.Id == id).FirstOrDefaultAsync();
        if (vuelo == null) return NotFound();

        var asignacionesActivas = await _mongo.Asignaciones
            .CountDocumentsAsync(a => a.VueloId == id && (a.Estado == "CONFIRMADA" || a.Estado == "PENDIENTE"));
        ViewBag.AsignacionesActivas = asignacionesActivas;

        return View(vuelo);
    }

    // POST: Vuelos/Delete/id
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var asignacionesActivas = await _mongo.Asignaciones
            .CountDocumentsAsync(a => a.VueloId == id && (a.Estado == "CONFIRMADA" || a.Estado == "PENDIENTE"));

        if (asignacionesActivas > 0)
        {
            TempData["Error"] = $"No se puede eliminar el vuelo porque tiene {asignacionesActivas} asiento(s) reservado(s)/confirmado(s). Cámbielo a estado CANCELADO.";
            return RedirectToAction(nameof(Index));
        }

        await _mongo.Vuelos.DeleteOneAsync(v => v.Id == id);
        TempData["Success"] = "Vuelo eliminado correctamente.";
        return RedirectToAction(nameof(Index));
    }

    private async Task CargarCombosAsync(string? rutaId = null, string? aeronaveId = null)
    {
        var rutas = await _mongo.Rutas.Find(r => r.Activa).SortBy(r => r.IdSql).ToListAsync();
        var aeronaves = await _mongo.Aeronaves.Find(FilterDefinition<Aeronave>.Empty).SortBy(a => a.IdSql).ToListAsync();

        ViewBag.Rutas = new SelectList(rutas, "Id", "DescripcionRuta", rutaId);
        ViewBag.Aeronaves = new SelectList(aeronaves, "Id", "DescripcionCompleta", aeronaveId);
    }

    private static string NormalizarHora(string hora)
    {
        hora = (hora ?? string.Empty).Trim();
        return hora.Length == 5 ? $"{hora}:00" : hora;
    }
}
