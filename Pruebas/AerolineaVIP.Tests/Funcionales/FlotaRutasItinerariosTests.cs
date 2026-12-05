using AerolineaVIP.Tests.Helpers;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Services;

namespace AerolineaVIP.Tests.Funcionales;

/// <summary>
/// Pruebas Funcionales y de Integración de Flota, Rutas, Itinerarios y Asientos (CP-006 a CP-014).
/// </summary>
public class FlotaRutasItinerariosTests
{
    private readonly ReglasNegocioService _reglas = new();

    [Fact]
    [Trait("Caso", "CP-006")]
    [Trait("Modulo", "MOD-02")]
    [Trait("Prioridad", "Critica")]
    public void CP_006_DiaDeOperacionInvalidoPorRutaDebeRechazarse()
    {
        var rutaGye = DatosPruebaOficiales.RutaQuitoGuayaquil();
        var rutaMec = DatosPruebaOficiales.RutaQuitoManta();
        var rutaGps = DatosPruebaOficiales.RutaGuayaquilGalapagos();

        // Lunes 2026-12-07: válido para Manta, inválido para Guayaquil y Galápagos
        Assert.True(_reglas.ValidarDiaOperacionRuta(rutaMec, new DateTime(2026, 12, 7)).EsValido);
        Assert.False(_reglas.ValidarDiaOperacionRuta(rutaGye, new DateTime(2026, 12, 7)).EsValido);
        Assert.False(_reglas.ValidarDiaOperacionRuta(rutaGps, new DateTime(2026, 12, 7)).EsValido);

        // Martes 2026-12-08: válido para Guayaquil, inválido para Manta y Galápagos
        Assert.True(_reglas.ValidarDiaOperacionRuta(rutaGye, new DateTime(2026, 12, 8)).EsValido);
        Assert.False(_reglas.ValidarDiaOperacionRuta(rutaMec, new DateTime(2026, 12, 8)).EsValido);
        Assert.False(_reglas.ValidarDiaOperacionRuta(rutaGps, new DateTime(2026, 12, 8)).EsValido);

        // Domingo 2026-12-13: válido para Galápagos y conexión UIO-GYE, inválido para Manta
        Assert.True(_reglas.ValidarDiaOperacionRuta(rutaGps, new DateTime(2026, 12, 13)).EsValido);
        Assert.True(_reglas.ValidarDiaOperacionRuta(rutaGye, new DateTime(2026, 12, 13)).EsValido);
        Assert.False(_reglas.ValidarDiaOperacionRuta(rutaMec, new DateTime(2026, 12, 13)).EsValido);
    }

    [Fact]
    [Trait("Caso", "CP-007")]
    [Trait("Modulo", "MOD-02")]
    [Trait("Prioridad", "Alta")]
    public void CP_007_BusquedaDeVuelosPorOrigenDestinoYFechaConCupoDisponible()
    {
        var martes = new DateTime(2026, 12, 8);
        var lunes = new DateTime(2026, 12, 7);

        var catalogoVuelos = new List<Vuelo>
        {
            DatosPruebaOficiales.CrearVuelo("v-gye-1", 1, DatosPruebaOficiales.AeropuertoUio(), DatosPruebaOficiales.AeropuertoGye(), martes, "09:00:00", "10:00:00", 450m, "AV-02", "PROGRAMADO"),
            DatosPruebaOficiales.CrearVuelo("v-gye-cancelado", 2, DatosPruebaOficiales.AeropuertoUio(), DatosPruebaOficiales.AeropuertoGye(), martes, "19:00:00", "20:00:00", 450m, "AV-02", "CANCELADO"),
            DatosPruebaOficiales.CrearVuelo("v-mec-1", 3, DatosPruebaOficiales.AeropuertoUio(), DatosPruebaOficiales.AeropuertoMec(), lunes, "09:00:00", "10:00:00", 450m, "AV-01", "CONFIRMADO")
        };

        var resultados = catalogoVuelos
            .Where(v => v.EsComercializable
                && v.Ruta.Origen.CodigoIATA == "UIO"
                && v.Ruta.Destino.CodigoIATA == "GYE"
                && v.FechaOperacion.Date == martes.Date)
            .ToList();

        Assert.Single(resultados);
        Assert.Equal("v-gye-1", resultados[0].Id);
        Assert.Equal(7, resultados[0].CapacidadTotal);
    }

    [Fact]
    [Trait("Caso", "CP-008")]
    [Trait("Modulo", "MOD-02")]
    [Trait("Prioridad", "Critica")]
    public void CP_008_ItinerarioGalapagosDomingoCuatroTramosEnOrdenCorrecto()
    {
        var domingo = new DateTime(2026, 12, 13);
        var tramosValidos = DatosPruebaOficiales.CrearItinerarioGalapagos4Tramos(domingo);

        var resValido = _reglas.ValidarContinuidadItinerario(tramosValidos);
        Assert.True(resValido.EsValido);
        Assert.Equal(4, tramosValidos.Count);

        // Alterar el orden (intercambiar tramo 2 y tramo 3) debe fallar
        var tramosDesordenados = new List<Vuelo> { tramosValidos[0], tramosValidos[2], tramosValidos[1], tramosValidos[3] };
        var resDesordenado = _reglas.ValidarContinuidadItinerario(tramosDesordenados);
        Assert.False(resDesordenado.EsValido);

        // Programar los 4 tramos de Galápagos un Lunes también debe fallar
        var tramosLunes = DatosPruebaOficiales.CrearItinerarioGalapagos4Tramos(new DateTime(2026, 12, 7));
        var resLunes = _reglas.ValidarContinuidadItinerario(tramosLunes);
        Assert.False(resLunes.EsValido);
    }

    [Fact]
    [Trait("Caso", "CP-009")]
    [Trait("Modulo", "MOD-03")]
    [Trait("Prioridad", "Critica")]
    public void CP_009_LimiteEstrictoDeSieteAsientosEnFlotaEmbraerPhenom300E()
    {
        var flota = DatosPruebaOficiales.CrearFlotaOficial();
        Assert.Equal(3, flota.Count);
        Assert.All(flota, a =>
        {
            Assert.Equal(7, a.Modelo.CapacidadAsientos);
            Assert.Equal(7, a.Asientos.Count);
            Assert.True(_reglas.ValidarAeronaveElegible(a).EsValido);
        });

        // Aeronave con capacidad 8 debe ser rechazada
        var aeronaveExcedida = new Aeronave
        {
            Matricula = "AV-04",
            Estado = "DISPONIBLE",
            Modelo = new ModeloAeronave { Fabricante = "Embraer", Nombre = "Phenom 300E", CapacidadAsientos = 8 }
        };
        Assert.False(_reglas.ValidarAeronaveElegible(aeronaveExcedida).EsValido);

        // En un vuelo con 7 asientos ocupados, rechazar 8vo asiento
        var vuelo = DatosPruebaOficiales.CrearVuelo("v-cap", 9, DatosPruebaOficiales.AeropuertoUio(), DatosPruebaOficiales.AeropuertoGye(), new DateTime(2026, 12, 8), "09:00:00", "10:00:00");
        var ocupados = Enumerable.Range(1, 7).Select(i => new ReservaPasajeroVuelo
        {
            Id = $"a-{i}",
            VueloId = vuelo.Id,
            PasajeroId = $"p-{i}",
            NumeroAsiento = i,
            Estado = "CONFIRMADA",
            ImporteTramo = 450m
        }).ToList();

        Assert.False(_reglas.ValidarCapacidadYDisponibilidad(vuelo, ocupados, "p-8", 1).EsValido);
    }

    [Fact]
    [Trait("Caso", "CP-010")]
    [Trait("Modulo", "MOD-03")]
    [Trait("Prioridad", "Critica")]
    public void CP_010_ConflictoHorarioDeMismaAeronaveDebeSerRechazado()
    {
        var martes = new DateTime(2026, 12, 8);
        var vuelosExistentes = new List<Vuelo>
        {
            DatosPruebaOficiales.CrearVuelo("v1", 1, DatosPruebaOficiales.AeropuertoUio(), DatosPruebaOficiales.AeropuertoGye(), martes, "09:00:00", "10:00:00", 450m, "AV-02")
        };

        // Solapamiento parcial (09:30 - 10:30) debe rechazarse
        var conflicto = _reglas.ValidarSolapamientoHorario(vuelosExistentes, martes, "09:30:00", "10:30:00");
        Assert.True(conflicto.TieneConflicto);
        Assert.Contains("Conflicto horario", conflicto.MensajeError);

        // Franja posterior sin solapamiento (14:00 - 15:00) debe permitirse
        var sinConflicto = _reglas.ValidarSolapamientoHorario(vuelosExistentes, martes, "14:00:00", "15:00:00");
        Assert.False(sinConflicto.TieneConflicto);
    }

    [Fact]
    [Trait("Caso", "CP-011")]
    [Trait("Modulo", "MOD-03")]
    [Trait("Prioridad", "Critica")]
    public void CP_011_AeronaveNoDisponibleNoPuedeSerAsignadaAVuelo()
    {
        var aeronaveMantenimiento = DatosPruebaOficiales.CrearFlotaOficial()[2]; // AV-03
        aeronaveMantenimiento.Estado = "NO_DISPONIBLE";

        var resultado = _reglas.ValidarAeronaveElegible(aeronaveMantenimiento);

        Assert.False(resultado.EsValido);
        Assert.Contains("NO_DISPONIBLE", resultado.MensajeError);
    }

    [Fact]
    [Trait("Caso", "CP-012")]
    [Trait("Modulo", "MOD-03")]
    [Trait("Prioridad", "Critica")]
    public void CP_012_AsientoYaOcupadoOReservadoDebeRechazarseYReflejarseEnMapa()
    {
        var vuelo = DatosPruebaOficiales.CrearVuelo("v-mapa", 12, DatosPruebaOficiales.AeropuertoUio(), DatosPruebaOficiales.AeropuertoGye(), new DateTime(2026, 12, 8), "09:00:00", "10:00:00");
        var asignaciones = new List<ReservaPasajeroVuelo>
        {
            new() { Id = "a1", VueloId = vuelo.Id, PasajeroId = "p1", NumeroAsiento = 1, Estado = "CONFIRMADA", ImporteTramo = 450m },
            new() { Id = "a2", VueloId = vuelo.Id, PasajeroId = "p2", NumeroAsiento = 2, Estado = "PENDIENTE", ImporteTramo = 450m }
        };

        var mapa = _reglas.ConstruirMapaEstadosAsientos(asignaciones);
        Assert.Equal("OCUPADO", mapa[1]);
        Assert.Equal("RESERVADO", mapa[2]);
        Assert.Equal("DISPONIBLE", mapa[3]);

        // Intentar ocupar asiento #1 (OCUPADO) o #2 (RESERVADO) debe rechazarse
        Assert.False(_reglas.ValidarCapacidadYDisponibilidad(vuelo, asignaciones, "p3", 1).EsValido);
        Assert.False(_reglas.ValidarCapacidadYDisponibilidad(vuelo, asignaciones, "p3", 2).EsValido);
        // Asiento #3 libre sí es válido
        Assert.True(_reglas.ValidarCapacidadYDisponibilidad(vuelo, asignaciones, "p3", 3).EsValido);
    }

    [Fact]
    [Trait("Caso", "CP-013")]
    [Trait("Modulo", "MOD-05")]
    [Trait("Prioridad", "Critica")]
    public async Task CP_013_SolicitudesConcurrentesDelUltimoAsientoSoloPermitenUnaReserva()
    {
        var vuelo = DatosPruebaOficiales.CrearVuelo(
            $"v-conc-{Guid.NewGuid():N}", 13,
            DatosPruebaOficiales.AeropuertoUio(),
            DatosPruebaOficiales.AeropuertoGye(),
            new DateTime(2026, 12, 8), "09:00:00", "10:00:00");

        // 6 asientos ya ocupados -> únicamente queda libre el asiento #7 (4I)
        var asignacionesEnVuelo = Enumerable.Range(1, 6).Select(i => new ReservaPasajeroVuelo
        {
            Id = $"asig-{i}",
            VueloId = vuelo.Id,
            PasajeroId = $"pax-{i}",
            NumeroAsiento = i,
            Estado = "CONFIRMADA",
            ImporteTramo = 450m
        }).ToList();

        // 5 solicitudes concurrentes compitiendo simultáneamente por el último asiento (#7)
        var tareas = Enumerable.Range(7, 5).Select(paxIdx => Task.Run(async () =>
            await _reglas.EjecutarConBloqueoVueloAsync(vuelo.Id, async () =>
            {
                await Task.Delay(15); // Simular latencia de E/S en MongoDB
                var validacion = _reglas.ValidarCapacidadYDisponibilidad(vuelo, asignacionesEnVuelo, $"pax-{paxIdx}", 7);
                if (!validacion.EsValido)
                {
                    return false;
                }

                asignacionesEnVuelo.Add(new ReservaPasajeroVuelo
                {
                    Id = $"asig-ultimo-{paxIdx}",
                    VueloId = vuelo.Id,
                    PasajeroId = $"pax-{paxIdx}",
                    NumeroAsiento = 7,
                    Estado = "PENDIENTE",
                    ImporteTramo = 450m
                });
                return true;
            }))).ToArray();

        var resultados = await Task.WhenAll(tareas);

        Assert.Equal(1, resultados.Count(r => r));
        Assert.Equal(4, resultados.Count(r => !r));
        Assert.Equal(7, asignacionesEnVuelo.Count);
    }

    [Fact]
    [Trait("Caso", "CP-014")]
    [Trait("Modulo", "MOD-04")]
    [Trait("Prioridad", "Alta")]
    public void CP_014_RegistroDePasajeroValidoYPrevencionDeDuplicadoEnMismoVuelo()
    {
        var pasajero = DatosPruebaOficiales.CrearPasajeroFicticio(1);
        var valModelo = DatosPruebaOficiales.ValidarModeloConMetadata(pasajero);
        Assert.True(valModelo.EsValido);

        var vuelo = DatosPruebaOficiales.CrearVuelo("v-dup", 14, DatosPruebaOficiales.AeropuertoUio(), DatosPruebaOficiales.AeropuertoMec(), new DateTime(2026, 12, 7), "09:00:00", "10:00:00");
        var asignaciones = new List<ReservaPasajeroVuelo>
        {
            new() { Id = "a1", VueloId = vuelo.Id, PasajeroId = pasajero.Id, NumeroAsiento = 1, Estado = "PENDIENTE", ImporteTramo = 450m }
        };

        // Intentar asignar al mismo pasajero en otro asiento del mismo vuelo debe rechazarse
        var duplicado = _reglas.ValidarCapacidadYDisponibilidad(vuelo, asignaciones, pasajero.Id, 2);
        Assert.False(duplicado.EsValido);
        Assert.Contains("duplicación", duplicado.MensajeError, StringComparison.OrdinalIgnoreCase);
    }
}
