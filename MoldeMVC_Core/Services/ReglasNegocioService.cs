using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MongoDB.Driver;

namespace MoldeMVC_Core.Services;

/// <summary>
/// Servicio centralizado de reglas de negocio de Aerolínea VIP (100 % asíncrono).
/// Aplica validaciones de flota (máx. 7 asientos), días de operación por ruta,
/// conflictos horarios por aeronave y prevención de duplicados de pasajero/asiento.
/// </summary>
public class ReglasNegocioService
{
    private readonly MongoDbContext _mongo;

    public ReglasNegocioService(MongoDbContext mongo)
    {
        _mongo = mongo;
    }

    /// <summary>
    /// Valida los días de operación permitidos por ruta según las reglas de Aerolínea VIP:
    /// - Quito ↔ Guayaquil (UIO-GYE / GYE-UIO): Martes (2), Jueves (4), Sábado (6) y Domingo (7 - escala Galápagos).
    /// - Quito ↔ Manta (UIO-MEC / MEC-UIO): Lunes (1), Miércoles (3), Viernes (5).
    /// - Guayaquil ↔ Galápagos (GYE-GPS / GPS-GYE) o Quito ↔ Galápagos: Domingo (7).
    /// </summary>
    public (bool EsValido, string MensajeError) ValidarDiaOperacionRuta(Ruta ruta, DateTime fechaOperacion)
    {
        int diaSemana = Frecuencia.ConvertirDayOfWeek(fechaOperacion.DayOfWeek);
        string origen = (ruta.Origen?.CodigoIATA ?? string.Empty).ToUpperInvariant();
        string destino = (ruta.Destino?.CodigoIATA ?? string.Empty).ToUpperInvariant();
        string diaNombre = Frecuencia.ObtenerNombreDia(diaSemana);

        bool esQuitoGuayaquil = (origen == "UIO" && destino == "GYE") || (origen == "GYE" && destino == "UIO");
        bool esQuitoManta = (origen == "UIO" && destino == "MEC") || (origen == "MEC" && destino == "UIO");
        bool esGalapagos = origen == "GPS" || destino == "GPS";

        if (esQuitoGuayaquil)
        {
            // Martes (2), Jueves (4), Sábado (6) + Domingo (7) como tramo de conexión a Galápagos
            if (diaSemana is not (2 or 4 or 6 or 7))
            {
                return (false, $"La ruta {origen} → {destino} solo opera Martes, Jueves, Sábado (y Domingo en conexión Galápagos). El día seleccionado es {diaNombre}.");
            }
        }
        else if (esQuitoManta)
        {
            if (diaSemana is not (1 or 3 or 5))
            {
                return (false, $"La ruta {origen} → {destino} solo opera Lunes, Miércoles y Viernes. El día seleccionado es {diaNombre}.");
            }
        }
        else if (esGalapagos)
        {
            if (diaSemana != 7)
            {
                return (false, $"La ruta hacia/desde Galápagos ({origen} → {destino}) solo opera los Domingos (itinerario de 4 tramos). El día seleccionado es {diaNombre}.");
            }
        }

        // Si la ruta tiene frecuencias activas configuradas, también verificar que el día exista en sus frecuencias
        var frecuenciasActivas = ruta.Frecuencias?.Where(f => f.Activa).ToList() ?? new List<Frecuencia>();
        if (frecuenciasActivas.Count > 0 && !frecuenciasActivas.Any(f => f.DiaSemana == diaSemana))
        {
            var diasConfigurados = string.Join(", ", frecuenciasActivas.Select(f => f.DiaSemana).Distinct().OrderBy(d => d).Select(Frecuencia.ObtenerNombreDia));
            return (false, $"La ruta {origen} → {destino} no tiene frecuencias activas para {diaNombre}. Días configurados: {diasConfigurados}.");
        }

        return (true, string.Empty);
    }

    /// <summary>
    /// Verifica de forma asíncrona si una aeronave tiene un conflicto horario en la misma fecha de operación.
    /// </summary>
    public async Task<(bool TieneConflicto, string MensajeError)> ValidarConflictoHorarioAeronaveAsync(
        string aeronaveId,
        DateTime fechaOperacion,
        string horaSalida,
        string horaLlegada,
        string? vueloIdExcluir = null)
    {
        if (string.IsNullOrWhiteSpace(aeronaveId))
        {
            return (false, string.Empty);
        }

        var fechaInicio = DateTime.SpecifyKind(fechaOperacion.Date, DateTimeKind.Utc);
        var fechaFin = fechaInicio.AddDays(1);

        var filterBuilder = Builders<Vuelo>.Filter;
        var filter = filterBuilder.Eq("aeronave.aeronaveId", MongoDB.Bson.ObjectId.Parse(aeronaveId))
            & filterBuilder.Gte(v => v.FechaOperacion, fechaInicio)
            & filterBuilder.Lt(v => v.FechaOperacion, fechaFin)
            & filterBuilder.Ne(v => v.Estado, "CANCELADO");

        if (!string.IsNullOrWhiteSpace(vueloIdExcluir))
        {
            filter &= filterBuilder.Ne(v => v.Id, vueloIdExcluir);
        }

        var vuelosMismoDia = await _mongo.Vuelos.Find(filter).ToListAsync();

        if (!TimeSpan.TryParse(horaSalida, out var nuevaSalida) || !TimeSpan.TryParse(horaLlegada, out var nuevaLlegada))
        {
            return (true, "El formato de hora de salida o llegada no es válido (use HH:mm:ss).");
        }

        if (nuevaLlegada <= nuevaSalida)
        {
            return (true, "La hora de llegada debe ser posterior a la hora de salida.");
        }

        foreach (var vuelo in vuelosMismoDia)
        {
            if (TimeSpan.TryParse(vuelo.Frecuencia.HoraSalida, out var salidaExistente) &&
                TimeSpan.TryParse(vuelo.Frecuencia.HoraLlegada, out var llegadaExistente))
            {
                // Solapamiento estricto: [nuevaSalida, nuevaLlegada) interseca [salidaExistente, llegadaExistente)
                bool seSolapan = nuevaSalida < llegadaExistente && nuevaLlegada > salidaExistente;
                if (seSolapan)
                {
                    return (true, $"Conflicto horario: la aeronave {vuelo.Aeronave?.Matricula} ya está asignada al vuelo {vuelo.CodigoVuelo} ({vuelo.RutaCorta}) de {vuelo.HorarioCorto} el {fechaOperacion:dd/MM/yyyy}.");
                }
            }
        }

        return (false, string.Empty);
    }

    /// <summary>
    /// Retorna los estados visuales por número de asiento (1..7) para un vuelo dado:
    /// DISPONIBLE, RESERVADO (PENDIENTE) o OCUPADO (CONFIRMADA).
    /// </summary>
    public async Task<Dictionary<int, string>> ObtenerMapaEstadosAsientosAsync(string vueloId)
    {
        var mapa = new Dictionary<int, string>();
        for (int i = 1; i <= Aeronave.CapacidadMaximaPermitida; i++)
        {
            mapa[i] = "DISPONIBLE";
        }

        var asignacionesActivas = await _mongo.Asignaciones
            .Find(a => a.VueloId == vueloId && (a.Estado == "CONFIRMADA" || a.Estado == "PENDIENTE"))
            .ToListAsync();

        foreach (var asignacion in asignacionesActivas)
        {
            if (asignacion.NumeroAsiento >= 1 && asignacion.NumeroAsiento <= Aeronave.CapacidadMaximaPermitida)
            {
                mapa[asignacion.NumeroAsiento] = asignacion.Estado == "CONFIRMADA" ? "OCUPADO" : "RESERVADO";
            }
        }

        return mapa;
    }

    /// <summary>
    /// Calcula cuántos asientos disponibles quedan en un vuelo (máximo 7).
    /// </summary>
    public async Task<int> ContarAsientosOcupadosAsync(string vueloId)
    {
        var count = await _mongo.Asignaciones
            .CountDocumentsAsync(a => a.VueloId == vueloId && (a.Estado == "CONFIRMADA" || a.Estado == "PENDIENTE"));
        return (int)count;
    }

    /// <summary>
    /// Valida de forma estricta en servidor la asignación de un asiento para un pasajero en un vuelo:
    /// - Máximo 7 asientos totales por vuelo (rechaza el 8vo asiento).
    /// - Asiento dentro del rango 1..7 y libre.
    /// - Pasajero no duplicado en el mismo vuelo.
    /// </summary>
    public async Task<(bool EsValido, string MensajeError)> ValidarAsignacionAsientoAsync(
        string vueloId,
        string pasajeroId,
        int numeroAsiento,
        string? asignacionIdExcluir = null)
    {
        if (numeroAsiento < 1 || numeroAsiento > Aeronave.CapacidadMaximaPermitida)
        {
            return (false, $"Número de asiento inválido ({numeroAsiento}). La flota Embraer Phenom 300E tiene capacidad máxima estricta de 7 asientos (1 al 7).");
        }

        var vuelo = await _mongo.Vuelos.Find(v => v.Id == vueloId).FirstOrDefaultAsync();
        if (vuelo == null)
        {
            return (false, "El vuelo seleccionado no existe.");
        }

        if (!vuelo.EsComercializable)
        {
            return (false, $"El vuelo {vuelo.CodigoVuelo} se encuentra en estado {vuelo.Estado} y no admite nuevas reservas.");
        }

        var asignacionesActivas = await _mongo.Asignaciones
            .Find(a => a.VueloId == vueloId && (a.Estado == "CONFIRMADA" || a.Estado == "PENDIENTE"))
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(asignacionIdExcluir))
        {
            asignacionesActivas = asignacionesActivas.Where(a => a.Id != asignacionIdExcluir).ToList();
        }

        if (asignacionesActivas.Count >= Aeronave.CapacidadMaximaPermitida)
        {
            return (false, $"Capacidad máxima alcanzada en el vuelo {vuelo.CodigoVuelo}: ya se encuentran ocupados los 7 asientos permitidos (no se permite un 8vo asiento).");
        }

        if (asignacionesActivas.Any(a => a.NumeroAsiento == numeroAsiento))
        {
            return (false, $"El asiento #{numeroAsiento} ya se encuentra reservado u ocupado en el vuelo {vuelo.CodigoVuelo}.");
        }

        if (asignacionesActivas.Any(a => a.PasajeroId == pasajeroId))
        {
            return (false, $"El pasajero seleccionado ya cuenta con un asiento asignado en el vuelo {vuelo.CodigoVuelo}. No se permite duplicación.");
        }

        return (true, string.Empty);
    }

    /// <summary>
    /// Valida si una asignación cumple todos los requisitos para realizar Check-in.
    /// </summary>
    public (bool EsElegible, string Motivo) ValidarElegibilidadCheckIn(Reserva reserva, Vuelo vuelo, ReservaPasajeroVuelo asignacion)
    {
        if (reserva.Estado != "CONFIRMADA")
        {
            return (false, "Solo se permite check-in para reservas CONFIRMADAS con pago aprobado.");
        }

        if (asignacion.Estado != "CONFIRMADA")
        {
            return (false, $"La asignación se encuentra en estado {asignacion.Estado} y no es elegible para check-in.");
        }

        if (vuelo.Estado == "CANCELADO")
        {
            return (false, "El vuelo fue CANCELADO; no se puede realizar check-in.");
        }

        if (vuelo.Estado == "COMPLETADO")
        {
            return (false, "El vuelo ya fue COMPLETADO.");
        }

        if (asignacion.CheckIn != null && asignacion.CheckIn.Estado == "COMPLETADO")
        {
            return (false, "El check-in ya se encuentra COMPLETADO para este tramo.");
        }

        return (true, string.Empty);
    }
}
