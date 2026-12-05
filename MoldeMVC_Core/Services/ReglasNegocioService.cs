using System.Collections.Concurrent;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MongoDB.Driver;

namespace MoldeMVC_Core.Services;

/// <summary>
/// Servicio centralizado de reglas de negocio de Aerolínea VIP (100 % asíncrono).
/// Implementa todas las reglas del Apartado 15 y DP-01 a DP-15:
/// - Flota Embraer Phenom 300E (AV-01, AV-02, AV-03, máx. 7 asientos 1D..4I).
/// - Días de operación por ruta y continuidad geográfica/cronológica de itinerarios (4 tramos Galápagos).
/// - Prevención de solapamiento horario y asignación de aeronaves no disponibles.
/// - Control de concurrencia por vuelo para el último asiento disponible.
/// - Transiciones válidas de estado en reservas, pagos simulados idempotentes y ventana temporal de check-in.
/// </summary>
public class ReglasNegocioService
{
    private readonly MongoDbContext? _mongo;
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> _semaforosPorVuelo = new();
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> _semaforosPorReservaPago = new();

    public const int HorasAperturaCheckIn = 48;
    public const int HorasCierreCheckIn = 1;

    /// <summary>
    /// Constructor sin parámetros para validación pura de reglas de dominio.
    /// </summary>
    public ReglasNegocioService()
    {
    }

    public ReglasNegocioService(MongoDbContext mongo)
    {
        _mongo = mongo;
    }

    private MongoDbContext RequireMongo() =>
        _mongo ?? throw new InvalidOperationException("MongoDbContext no está configurado en esta instancia de ReglasNegocioService.");

    // =========================================================================
    // 1. CONTROL DE CONCURRENCIA ASÍNCRONO POR VUELO Y POR PAGO (CP-013, CP-028)
    // =========================================================================
    public async Task<T> EjecutarConBloqueoVueloAsync<T>(string vueloId, Func<Task<T>> operacion)
    {
        var sem = _semaforosPorVuelo.GetOrAdd(vueloId, _ => new SemaphoreSlim(1, 1));
        await sem.WaitAsync();
        try
        {
            return await operacion();
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<T> EjecutarConBloqueoPagoReservaAsync<T>(string reservaId, Func<Task<T>> operacion)
    {
        var sem = _semaforosPorReservaPago.GetOrAdd(reservaId, _ => new SemaphoreSlim(1, 1));
        await sem.WaitAsync();
        try
        {
            return await operacion();
        }
        finally
        {
            sem.Release();
        }
    }

    // =========================================================================
    // 2. FLOTA Y AERONAVES (PU-01, CP-009, CP-011)
    // =========================================================================
    public (bool EsValido, string MensajeError) ValidarAeronaveElegible(Aeronave? aeronave)
    {
        if (aeronave == null)
        {
            return (false, "La aeronave seleccionada no existe.");
        }

        if (!string.Equals(aeronave.Estado, "DISPONIBLE", StringComparison.OrdinalIgnoreCase))
        {
            return (false, $"La aeronave {aeronave.Matricula} se encuentra en estado {aeronave.Estado} y no es elegible para nuevas asignaciones.");
        }

        if (aeronave.Modelo == null || aeronave.Modelo.CapacidadAsientos < 1 || aeronave.Modelo.CapacidadAsientos > Aeronave.CapacidadMaximaPermitida)
        {
            return (false, $"La aeronave {aeronave.Matricula} incumple la capacidad máxima permitida de {Aeronave.CapacidadMaximaPermitida} asientos.");
        }

        return (true, string.Empty);
    }

    public (bool EsValido, string MensajeError) ValidarNumeroAsiento(int numeroAsiento)
    {
        if (numeroAsiento < 1 || numeroAsiento > Aeronave.CapacidadMaximaPermitida)
        {
            return (false, $"Número de asiento inválido ({numeroAsiento}). La flota Embraer Phenom 300E solo admite asientos del 1 al {Aeronave.CapacidadMaximaPermitida} (1D..4I).");
        }

        return (true, string.Empty);
    }

    // =========================================================================
    // 3. DÍAS DE OPERACIÓN POR RUTA (PU-02, CP-006, CP-007)
    // =========================================================================
    public (bool EsValido, string MensajeError) ValidarDiaOperacionRuta(Ruta ruta, DateTime fechaOperacion)
    {
        if (ruta == null)
        {
            return (false, "La ruta no es válida.");
        }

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

        var frecuenciasActivas = ruta.Frecuencias?.Where(f => f.Activa).ToList() ?? new List<Frecuencia>();
        if (frecuenciasActivas.Count > 0 && !frecuenciasActivas.Any(f => f.DiaSemana == diaSemana))
        {
            var diasConfigurados = string.Join(", ", frecuenciasActivas.Select(f => f.DiaSemana).Distinct().OrderBy(d => d).Select(Frecuencia.ObtenerNombreDia));
            return (false, $"La ruta {origen} → {destino} no tiene frecuencias activas para {diaNombre}. Días configurados: {diasConfigurados}.");
        }

        return (true, string.Empty);
    }

    // =========================================================================
    // 4. CONTINUIDAD DE ITINERARIOS Y GALÁPAGOS 4 TRAMOS (PU-03, CP-008)
    // =========================================================================
    public (bool EsValido, string MensajeError) ValidarContinuidadItinerario(IReadOnlyList<Vuelo> tramosOrdenados)
    {
        if (tramosOrdenados == null || tramosOrdenados.Count == 0)
        {
            return (false, "El itinerario debe contener al menos un tramo de vuelo.");
        }

        for (int i = 0; i < tramosOrdenados.Count; i++)
        {
            var tramo = tramosOrdenados[i];
            if (tramo.Estado == "CANCELADO")
            {
                return (false, $"El tramo #{i + 1} ({tramo.CodigoVuelo}) está CANCELADO y no puede formar parte del itinerario.");
            }

            if (i < tramosOrdenados.Count - 1)
            {
                var siguiente = tramosOrdenados[i + 1];
                var destinoActual = (tramo.Ruta?.Destino?.CodigoIATA ?? string.Empty).ToUpperInvariant();
                var origenSiguiente = (siguiente.Ruta?.Origen?.CodigoIATA ?? string.Empty).ToUpperInvariant();

                if (string.IsNullOrWhiteSpace(destinoActual) || destinoActual != origenSiguiente)
                {
                    return (false, $"Discontinuidad de tramos en itinerario: el tramo #{i + 1} llega a {destinoActual} pero el tramo #{i + 2} sale desde {origenSiguiente}.");
                }

                if (TimeSpan.TryParse(tramo.Frecuencia?.HoraLlegada, out var llegadaActual) &&
                    TimeSpan.TryParse(siguiente.Frecuencia?.HoraSalida, out var salidaSiguiente))
                {
                    var dtLlegadaActual = tramo.FechaOperacion.Date.Add(llegadaActual);
                    var dtSalidaSiguiente = siguiente.FechaOperacion.Date.Add(salidaSiguiente);

                    if (dtSalidaSiguiente < dtLlegadaActual)
                    {
                        return (false, $"Inconsistencia horaria: el tramo #{i + 2} ({dtSalidaSiguiente:dd/MM/yyyy HH:mm}) sale antes de la llegada del tramo #{i + 1} ({dtLlegadaActual:dd/MM/yyyy HH:mm}).");
                    }
                }
            }
        }

        // Validación específica del itinerario dominical a Galápagos (4 tramos con escala en Guayaquil)
        bool involucraGalapagos = tramosOrdenados.Any(t =>
            string.Equals(t.Ruta?.Origen?.CodigoIATA, "GPS", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(t.Ruta?.Destino?.CodigoIATA, "GPS", StringComparison.OrdinalIgnoreCase));

        if (involucraGalapagos)
        {
            if (tramosOrdenados.Any(t => t.FechaOperacion.DayOfWeek != DayOfWeek.Sunday))
            {
                return (false, "El itinerario hacia Galápagos solo opera los días Domingo.");
            }

            if (tramosOrdenados.Count == 4)
            {
                var paresEsperados = new (string Origen, string Destino)[]
                {
                    ("UIO", "GYE"),
                    ("GYE", "GPS"),
                    ("GPS", "GYE"),
                    ("GYE", "UIO")
                };

                for (int i = 0; i < 4; i++)
                {
                    var o = (tramosOrdenados[i].Ruta?.Origen?.CodigoIATA ?? string.Empty).ToUpperInvariant();
                    var d = (tramosOrdenados[i].Ruta?.Destino?.CodigoIATA ?? string.Empty).ToUpperInvariant();
                    if (o != paresEsperados[i].Origen || d != paresEsperados[i].Destino)
                    {
                        return (false, $"El itinerario dominical Galápagos de 4 tramos debe seguir el orden UIO→GYE→GPS→GYE→UIO (tramo #{i + 1} recibido: {o}→{d}).");
                    }
                }
            }
        }

        return (true, string.Empty);
    }

    // =========================================================================
    // 5. CONFLICTOS HORARIOS DE AERONAVES (CP-010)
    // =========================================================================
    public (bool TieneConflicto, string MensajeError) ValidarSolapamientoHorario(
        IReadOnlyCollection<Vuelo> vuelosExistentesMismoDia,
        DateTime fechaOperacion,
        string horaSalida,
        string horaLlegada,
        string? vueloIdExcluir = null)
    {
        if (!TimeSpan.TryParse(horaSalida, out var nuevaSalida) || !TimeSpan.TryParse(horaLlegada, out var nuevaLlegada))
        {
            return (true, "El formato de hora de salida o llegada no es válido (use HH:mm:ss).");
        }

        if (nuevaLlegada <= nuevaSalida)
        {
            return (true, "La hora de llegada debe ser posterior a la hora de salida.");
        }

        foreach (var vuelo in vuelosExistentesMismoDia)
        {
            if (vuelo.Estado == "CANCELADO") continue;
            if (!string.IsNullOrWhiteSpace(vueloIdExcluir) && vuelo.Id == vueloIdExcluir) continue;
            if (vuelo.FechaOperacion.Date != fechaOperacion.Date) continue;

            if (TimeSpan.TryParse(vuelo.Frecuencia?.HoraSalida, out var salidaExistente) &&
                TimeSpan.TryParse(vuelo.Frecuencia?.HoraLlegada, out var llegadaExistente))
            {
                bool seSolapan = nuevaSalida < llegadaExistente && nuevaLlegada > salidaExistente;
                if (seSolapan)
                {
                    return (true, $"Conflicto horario: la aeronave {vuelo.Aeronave?.Matricula} ya está asignada al vuelo {vuelo.CodigoVuelo} ({vuelo.RutaCorta}) de {vuelo.HorarioCorto} el {fechaOperacion:dd/MM/yyyy}.");
                }
            }
        }

        return (false, string.Empty);
    }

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

        var mongo = RequireMongo();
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

        var vuelosMismoDia = await mongo.Vuelos.Find(filter).ToListAsync();
        return ValidarSolapamientoHorario(vuelosMismoDia, fechaOperacion, horaSalida, horaLlegada, vueloIdExcluir);
    }

    // =========================================================================
    // 6. INVENTARIO DE 7 ASIENTOS Y REVALIDACIÓN EN SERVIDOR (PU-01, PU-04, CP-009, CP-012)
    // =========================================================================
    public Dictionary<int, string> ConstruirMapaEstadosAsientos(IEnumerable<ReservaPasajeroVuelo> asignaciones)
    {
        var mapa = new Dictionary<int, string>();
        for (int i = 1; i <= Aeronave.CapacidadMaximaPermitida; i++)
        {
            mapa[i] = "DISPONIBLE";
        }

        foreach (var asignacion in asignaciones.Where(a => a.OcupaInventario))
        {
            if (asignacion.NumeroAsiento >= 1 && asignacion.NumeroAsiento <= Aeronave.CapacidadMaximaPermitida)
            {
                mapa[asignacion.NumeroAsiento] = asignacion.Estado == "CONFIRMADA" ? "OCUPADO" : "RESERVADO";
            }
        }

        return mapa;
    }

    public async Task<Dictionary<int, string>> ObtenerMapaEstadosAsientosAsync(string vueloId)
    {
        var mongo = RequireMongo();
        var asignacionesActivas = await mongo.Asignaciones
            .Find(a => a.VueloId == vueloId && (a.Estado == "CONFIRMADA" || a.Estado == "PENDIENTE"))
            .ToListAsync();

        return ConstruirMapaEstadosAsientos(asignacionesActivas);
    }

    public async Task<int> ContarAsientosOcupadosAsync(string vueloId)
    {
        var mongo = RequireMongo();
        var count = await mongo.Asignaciones
            .CountDocumentsAsync(a => a.VueloId == vueloId && (a.Estado == "CONFIRMADA" || a.Estado == "PENDIENTE"));
        return (int)count;
    }

    public (bool EsValido, string MensajeError) ValidarCapacidadYDisponibilidad(
        Vuelo? vuelo,
        IReadOnlyCollection<ReservaPasajeroVuelo> asignacionesExistentes,
        string pasajeroId,
        int numeroAsiento,
        string? asignacionIdExcluir = null)
    {
        var validacionAsiento = ValidarNumeroAsiento(numeroAsiento);
        if (!validacionAsiento.EsValido)
        {
            return validacionAsiento;
        }

        if (vuelo == null)
        {
            return (false, "El vuelo seleccionado no existe.");
        }

        if (!vuelo.EsComercializable)
        {
            return (false, $"El vuelo {vuelo.CodigoVuelo} se encuentra en estado {vuelo.Estado} y no admite nuevas reservas.");
        }

        if (string.IsNullOrWhiteSpace(pasajeroId))
        {
            return (false, "Debe especificar un pasajero válido.");
        }

        var activas = asignacionesExistentes
            .Where(a => a.VueloId == vuelo.Id && a.OcupaInventario)
            .Where(a => string.IsNullOrWhiteSpace(asignacionIdExcluir) || a.Id != asignacionIdExcluir)
            .ToList();

        int capacidadMaxima = Math.Min(vuelo.CapacidadTotal, Aeronave.CapacidadMaximaPermitida);
        if (activas.Count >= capacidadMaxima)
        {
            return (false, $"Capacidad máxima alcanzada en el vuelo {vuelo.CodigoVuelo}: ya se encuentran ocupados los {capacidadMaxima} asientos permitidos (no se permite un 8vo asiento).");
        }

        if (activas.Any(a => a.NumeroAsiento == numeroAsiento))
        {
            return (false, $"El asiento #{numeroAsiento} ya se encuentra reservado u ocupado en el vuelo {vuelo.CodigoVuelo}.");
        }

        if (activas.Any(a => a.PasajeroId == pasajeroId))
        {
            return (false, $"El pasajero seleccionado ya cuenta con un asiento asignado en el vuelo {vuelo.CodigoVuelo}. No se permite duplicación.");
        }

        return (true, string.Empty);
    }

    public async Task<(bool EsValido, string MensajeError)> ValidarAsignacionAsientoAsync(
        string vueloId,
        string pasajeroId,
        int numeroAsiento,
        string? asignacionIdExcluir = null)
    {
        var validacionAsiento = ValidarNumeroAsiento(numeroAsiento);
        if (!validacionAsiento.EsValido)
        {
            return validacionAsiento;
        }

        var mongo = RequireMongo();
        var vuelo = await mongo.Vuelos.Find(v => v.Id == vueloId).FirstOrDefaultAsync();
        if (vuelo == null)
        {
            return (false, "El vuelo seleccionado no existe.");
        }

        var asignacionesActivas = await mongo.Asignaciones
            .Find(a => a.VueloId == vueloId && (a.Estado == "CONFIRMADA" || a.Estado == "PENDIENTE"))
            .ToListAsync();

        return ValidarCapacidadYDisponibilidad(vuelo, asignacionesActivas, pasajeroId, numeroAsiento, asignacionIdExcluir);
    }

    // =========================================================================
    // 7. MÁQUINA DE ESTADOS DE RESERVAS Y CANCELACIONES (PU-05, CP-016)
    // =========================================================================
    public (bool EsValida, string MensajeError) ValidarTransicionEstadoReserva(
        string estadoActual,
        string estadoNuevo,
        bool tienePagoAprobado = false)
    {
        var actual = (estadoActual ?? string.Empty).Trim().ToUpperInvariant();
        var nuevo = (estadoNuevo ?? string.Empty).Trim().ToUpperInvariant();

        var estadosValidos = new[] { "PENDIENTE", "CONFIRMADA", "CANCELADA", "EXPIRADA" };
        if (!estadosValidos.Contains(nuevo))
        {
            return (false, $"El estado destino '{estadoNuevo}' no es un estado de reserva reconocido.");
        }

        if (actual == nuevo)
        {
            return (true, string.Empty);
        }

        return (actual, nuevo) switch
        {
            ("PENDIENTE", "CONFIRMADA") when tienePagoAprobado => (true, string.Empty),
            ("PENDIENTE", "CONFIRMADA") => (false, "No se puede confirmar una reserva PENDIENTE sin un pago simulado APROBADO."),
            ("PENDIENTE", "CANCELADA") => (true, string.Empty),
            ("PENDIENTE", "EXPIRADA") => (true, string.Empty),
            ("CONFIRMADA", "CANCELADA") => (true, string.Empty),
            ("CANCELADA", _) => (false, $"Transición no permitida: una reserva CANCELADA es terminal y no puede cambiar a {nuevo}."),
            ("EXPIRADA", _) => (false, $"Transición no permitida: una reserva EXPIRADA es terminal y no puede cambiar a {nuevo}."),
            _ => (false, $"Transición de estado de reserva no permitida: {actual} → {nuevo}.")
        };
    }

    public (bool Exito, string Mensaje) AplicarCancelacionReserva(
        Reserva reserva,
        IList<ReservaPasajeroVuelo> asignaciones,
        Compra? compra,
        int nextComprobanteId)
    {
        var transicion = ValidarTransicionEstadoReserva(reserva.Estado, "CANCELADA");
        if (!transicion.EsValida)
        {
            return (false, transicion.MensajeError);
        }

        reserva.Estado = "CANCELADA";
        reserva.FechaExpiracion = null;

        foreach (var asig in asignaciones)
        {
            asig.Estado = "CANCELADA";
        }

        if (compra != null && compra.Estado == "PAGADA")
        {
            foreach (var p in compra.Pagos.Where(p => p.Estado == "APROBADO"))
            {
                p.Estado = "REVERSADO";
                p.MensajeResultado = "Pago simulado reversado por cancelación de reserva.";
            }

            foreach (var comp in compra.Comprobantes.Where(c => c.Tipo == "CONFIRMACION"))
            {
                comp.Estado = "ANULADO";
            }

            compra.Comprobantes.Add(new Comprobante
            {
                IdSql = nextComprobanteId,
                Tipo = "NOTA_CREDITO",
                Numero = $"NC-ACAD-{nextComprobanteId:D6}",
                FechaEmision = DateTime.UtcNow,
                Estado = "EMITIDO"
            });

            compra.Estado = "ANULADA";
        }

        return (true, $"Reserva {reserva.CodigoReserva} cancelada correctamente. Inventario de asientos liberado.");
    }

    // =========================================================================
    // 8. PAGOS SIMULADOS E IDEMPOTENCIA (PU-06, CP-017, CP-018, CP-028)
    // =========================================================================
    public (bool Procesado, bool EsIdempotenteDuplicado, string EstadoPago, string Mensaje) AplicarResultadoPagoSimulado(
        Reserva reserva,
        IList<ReservaPasajeroVuelo> asignacionesPendientes,
        Compra compra,
        string metodoPago,
        string marcaTarjeta,
        string numeroTarjeta,
        string nombreTitular,
        string resultadoSimulado,
        string? claveIdempotencia,
        int nextPagoId,
        int nextComprobanteId)
    {
        // Idempotencia: si la compra ya fue pagada o ya existe pago aprobado con la misma clave, no duplicar cobro
        if (compra.Estado == "PAGADA" || reserva.Estado == "CONFIRMADA" || compra.Pagos.Any(p => p.Estado == "APROBADO"))
        {
            return (true, true, "APROBADO", "Solicitud repetida detectada (idempotencia): la compra ya se encuentra PAGADA y no se generó un cobro duplicado.");
        }

        if (!string.IsNullOrWhiteSpace(claveIdempotencia)
            && string.Equals(compra.ClaveIdempotencia, claveIdempotencia, StringComparison.Ordinal)
            && compra.Pagos.Any(p => p.CodigoOperacion.EndsWith($"-{claveIdempotencia[..Math.Min(6, claveIdempotencia.Length)].ToUpperInvariant()}")))
        {
            return (true, true, compra.UltimoPago?.Estado ?? "PENDIENTE", "Solicitud repetida con la misma clave de idempotencia; no se duplicó la transacción.");
        }

        if (!reserva.PermitePago)
        {
            return (false, false, "RECHAZADO", $"La reserva {reserva.CodigoReserva} no admite pagos en estado {reserva.Estado}.");
        }

        if (asignacionesPendientes.Count == 0)
        {
            return (false, false, "RECHAZADO", "La reserva no tiene tramos pendientes para cobrar.");
        }

        var soloDigitos = new string((numeroTarjeta ?? string.Empty).Where(char.IsDigit).ToArray());
        if (soloDigitos.Length < 4 || string.IsNullOrWhiteSpace(nombreTitular))
        {
            return (false, false, "RECHAZADO", "Ingrese un número de tarjeta simulado válido (mínimo 4 dígitos) y el nombre del titular.");
        }

        var estadoSolicitado = (resultadoSimulado ?? "APROBADO").Trim().ToUpperInvariant();
        if (estadoSolicitado is not ("APROBADO" or "RECHAZADO" or "PENDIENTE"))
        {
            estadoSolicitado = "RECHAZADO";
        }

        decimal importeTotal = asignacionesPendientes.Sum(a => a.ImporteTramo);
        string ultimos4 = soloDigitos[^4..];
        int intento = compra.Pagos.Count + 1;

        var nuevoPago = new Pago
        {
            IdSql = nextPagoId,
            FechaPago = DateTime.UtcNow,
            Importe = importeTotal,
            Estado = estadoSolicitado,
            MetodoPago = string.IsNullOrWhiteSpace(metodoPago) ? "TARJETA_CREDITO" : metodoPago.Trim().ToUpperInvariant(),
            MarcaTarjeta = string.IsNullOrWhiteSpace(marcaTarjeta) ? "VISA" : marcaTarjeta.Trim().ToUpperInvariant(),
            UltimosCuatroDigitos = ultimos4,
            NombreTitular = nombreTitular.Trim().ToUpperInvariant(),
            CodigoOperacion = $"SIM-{reserva.CodigoReserva}-{intento:D2}",
            EsSimulado = true,
            MensajeResultado = estadoSolicitado switch
            {
                "APROBADO" => "Pago simulado aprobado correctamente.",
                "PENDIENTE" => "Pago simulado en estado PENDIENTE de validación. La reserva permanece pendiente.",
                _ => "Pago simulado rechazado por la pasarela académica. La reserva continúa pendiente."
            }
        };

        if (!string.IsNullOrWhiteSpace(claveIdempotencia))
        {
            compra.ClaveIdempotencia = claveIdempotencia;
        }

        compra.Importe = importeTotal;
        compra.Pagos.Add(nuevoPago);

        if (estadoSolicitado == "APROBADO")
        {
            var transicion = ValidarTransicionEstadoReserva(reserva.Estado, "CONFIRMADA", tienePagoAprobado: true);
            if (!transicion.EsValida)
            {
                return (false, false, "RECHAZADO", transicion.MensajeError);
            }

            compra.Estado = "PAGADA";
            compra.Comprobantes.Add(new Comprobante
            {
                IdSql = nextComprobanteId,
                Tipo = "CONFIRMACION",
                Numero = $"CNF-{nextComprobanteId:D6}",
                FechaEmision = DateTime.UtcNow,
                Estado = "EMITIDO"
            });
            compra.Comprobantes.Add(new Comprobante
            {
                IdSql = nextComprobanteId + 1,
                Tipo = "FACTURA",
                Numero = $"ACAD-{nextComprobanteId + 1:D6}",
                FechaEmision = DateTime.UtcNow,
                Estado = "EMITIDO"
            });

            reserva.Estado = "CONFIRMADA";
            reserva.FechaExpiracion = null;
            foreach (var asig in asignacionesPendientes)
            {
                asig.Estado = "CONFIRMADA";
            }

            return (true, false, "APROBADO", $"Pago aprobado ({nuevoPago.CodigoOperacion}). Reserva {reserva.CodigoReserva} confirmada y comprobantes emitidos.");
        }

        // RECHAZADO o PENDIENTE: nunca marcar compra como PAGADA ni reserva como CONFIRMADA
        compra.Estado = "PENDIENTE";
        return (true, false, estadoSolicitado, nuevoPago.MensajeResultado ?? "El pago no fue aprobado.");
    }

    // =========================================================================
    // 9. ELEGIBILIDAD DE CHECK-IN, TITULARIDAD Y VENTANA TEMPORAL (MOD-07, CP-021, CP-022)
    // =========================================================================
    public (bool EsElegible, string Motivo) ValidarElegibilidadCheckIn(
        Reserva reserva,
        Vuelo vuelo,
        ReservaPasajeroVuelo asignacion,
        string? usuarioSolicitanteId = null,
        bool esStaff = false,
        DateTime? ahoraUtc = null,
        bool validarVentanaTemporal = false)
    {
        if (!esStaff && !string.IsNullOrWhiteSpace(usuarioSolicitanteId) && reserva.UsuarioId != usuarioSolicitanteId)
        {
            return (false, "No autorizado: solo el titular de la reserva o personal de Counter/Administración puede realizar el check-in.");
        }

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
            return (false, "El check-in ya se encuentra COMPLETADO para este tramo (no se permite duplicar check-in).");
        }

        if (validarVentanaTemporal || ahoraUtc.HasValue)
        {
            var referenciaAhora = ahoraUtc ?? DateTime.UtcNow;
            if (TimeSpan.TryParse(vuelo.Frecuencia?.HoraSalida, out var horaSalida))
            {
                var fechaHoraSalida = DateTime.SpecifyKind(vuelo.FechaOperacion.Date.Add(horaSalida), DateTimeKind.Utc);
                var apertura = fechaHoraSalida.AddHours(-HorasAperturaCheckIn);
                var cierre = fechaHoraSalida.AddHours(-HorasCierreCheckIn);

                if (referenciaAhora < apertura)
                {
                    return (false, $"Ventana temporal no habilitada: el check-in abre {HorasAperturaCheckIn} horas antes de la salida ({apertura:dd/MM/yyyy HH:mm} UTC).");
                }

                if (referenciaAhora > cierre)
                {
                    return (false, $"Ventana temporal cerrada: el check-in cierra {HorasCierreCheckIn} hora antes de la salida del vuelo ({cierre:dd/MM/yyyy HH:mm} UTC).");
                }
            }
        }

        return (true, string.Empty);
    }

    // =========================================================================
    // 10. VALIDACIÓN DE POLÍTICAS POR ROL (PU-07, CP-004, CP-023)
    // =========================================================================
    public bool ValidarAccesoPorRol(string? rolUsuario, string politica)
    {
        var rol = (rolUsuario ?? string.Empty).Trim();
        return politica switch
        {
            "SoloSuperusuario" => string.Equals(rol, IdentitySeeder.RolSuperusuario, StringComparison.OrdinalIgnoreCase),
            "GestionAdministrativa" => string.Equals(rol, IdentitySeeder.RolSuperusuario, StringComparison.OrdinalIgnoreCase)
                || string.Equals(rol, IdentitySeeder.RolAdministrador, StringComparison.OrdinalIgnoreCase),
            "OperacionCounter" => string.Equals(rol, IdentitySeeder.RolSuperusuario, StringComparison.OrdinalIgnoreCase)
                || string.Equals(rol, IdentitySeeder.RolAdministrador, StringComparison.OrdinalIgnoreCase)
                || string.Equals(rol, IdentitySeeder.RolCounter, StringComparison.OrdinalIgnoreCase),
            "AccesoPasajero" => IdentitySeeder.RolesSistema.Contains(rol, StringComparer.OrdinalIgnoreCase),
            _ => false
        };
    }

    public (bool EsPermitido, string MensajeError) ValidarRegistroPublicoRol(string? rolSolicitado)
    {
        var rol = (rolSolicitado ?? string.Empty).Trim();
        if (string.Equals(rol, IdentitySeeder.RolPasajero, StringComparison.OrdinalIgnoreCase))
        {
            return (true, string.Empty);
        }

        return (false, "Acceso denegado: no está permitido registrarse públicamente como Superusuario, Administrador ni Counter. Solo se permite el rol Pasajero.");
    }
}
