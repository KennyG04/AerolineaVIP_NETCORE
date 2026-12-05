using AerolineaVIP.Tests.Helpers;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Services;

namespace AerolineaVIP.Tests.Unitarias;

/// <summary>
/// Pruebas Unitarias Conceptuales (PU-01 a PU-08) de la lógica de negocio de Aerolínea VIP.
/// </summary>
public class PruebasUnitariasNegocioTests
{
    private readonly ReglasNegocioService _reglas = new();

    [Fact]
    [Trait("Caso", "PU-01")]
    [Trait("Tipo", "Unitaria")]
    [Trait("Prioridad", "Critica")]
    public void PU_01_DebeRechazarOcupacionSuperiorA7Asientos()
    {
        var vuelo = DatosPruebaOficiales.CrearVuelo(
            "6a0005000000000000000023", 23,
            DatosPruebaOficiales.AeropuertoUio(),
            DatosPruebaOficiales.AeropuertoGye(),
            new DateTime(2026, 12, 8), "09:00:00", "10:00:00");

        // Ocupar los 7 asientos de la aeronave Embraer Phenom 300E (AV-01)
        var asignaciones = Enumerable.Range(1, 7).Select(i => new ReservaPasajeroVuelo
        {
            Id = $"asig-{i}",
            ReservaId = "res-1",
            VueloId = vuelo.Id,
            PasajeroId = DatosPruebaOficiales.CrearPasajeroFicticio(i).Id,
            NumeroAsiento = i,
            ImporteTramo = 450m,
            Estado = "CONFIRMADA"
        }).ToList();

        var octavoPasajero = DatosPruebaOficiales.CrearPasajeroFicticio(8);
        var resultado = _reglas.ValidarCapacidadYDisponibilidad(vuelo, asignaciones, octavoPasajero.Id, numeroAsiento: 1);

        Assert.False(resultado.EsValido);
        Assert.Contains("Capacidad máxima", resultado.MensajeError);
    }

    [Fact]
    [Trait("Caso", "PU-02")]
    [Trait("Tipo", "Unitaria")]
    [Trait("Prioridad", "Critica")]
    public void PU_02_DebeRechazarFechaIncompatibleConDiaOperacionRuta()
    {
        var rutaUioGye = DatosPruebaOficiales.RutaQuitoGuayaquil();
        var rutaUioMec = DatosPruebaOficiales.RutaQuitoManta();
        var rutaGyeGps = DatosPruebaOficiales.RutaGuayaquilGalapagos();

        // 2026-12-07 es Lunes (inválido para UIO-GYE que opera Mar/Jue/Sáb/Dom)
        var resGyeLunes = _reglas.ValidarDiaOperacionRuta(rutaUioGye, new DateTime(2026, 12, 7));
        // 2026-12-08 es Martes (inválido para UIO-MEC que opera Lun/Mié/Vie)
        var resMecMartes = _reglas.ValidarDiaOperacionRuta(rutaUioMec, new DateTime(2026, 12, 8));
        // 2026-12-09 es Miércoles (inválido para GYE-GPS que opera únicamente Domingos)
        var resGpsMiercoles = _reglas.ValidarDiaOperacionRuta(rutaGyeGps, new DateTime(2026, 12, 9));

        Assert.False(resGyeLunes.EsValido);
        Assert.False(resMecMartes.EsValido);
        Assert.False(resGpsMiercoles.EsValido);
    }

    [Fact]
    [Trait("Caso", "PU-03")]
    [Trait("Tipo", "Unitaria")]
    [Trait("Prioridad", "Critica")]
    public void PU_03_DebeRechazarItinerarioSinContinuidadDeTramos()
    {
        var domingo = new DateTime(2026, 12, 13);
        // Tramo 1 llega a GYE, pero Tramo 2 sale desde MEC (destino N != origen N+1)
        var tramo1 = DatosPruebaOficiales.CrearVuelo("v1", 1, DatosPruebaOficiales.AeropuertoUio(), DatosPruebaOficiales.AeropuertoGye(), domingo, "09:00:00", "10:00:00");
        var tramo2Discontinuo = DatosPruebaOficiales.CrearVuelo("v2", 2, DatosPruebaOficiales.AeropuertoMec(), DatosPruebaOficiales.AeropuertoUio(), domingo, "14:00:00", "15:00:00");

        var resultado = _reglas.ValidarContinuidadItinerario(new[] { tramo1, tramo2Discontinuo });

        Assert.False(resultado.EsValido);
        Assert.Contains("Discontinuidad", resultado.MensajeError);
    }

    [Fact]
    [Trait("Caso", "PU-04")]
    [Trait("Tipo", "Unitaria")]
    [Trait("Prioridad", "Critica")]
    public void PU_04_DebeRechazarAsignacionAAsientoInvalido()
    {
        var vuelo = DatosPruebaOficiales.CrearVuelo(
            "v-asiento", 10,
            DatosPruebaOficiales.AeropuertoUio(),
            DatosPruebaOficiales.AeropuertoMec(),
            new DateTime(2026, 12, 7), "09:00:00", "10:00:00");

        var pax = DatosPruebaOficiales.CrearPasajeroFicticio(1);

        var asientoCero = _reglas.ValidarCapacidadYDisponibilidad(vuelo, Array.Empty<ReservaPasajeroVuelo>(), pax.Id, 0);
        var asientoNegativo = _reglas.ValidarCapacidadYDisponibilidad(vuelo, Array.Empty<ReservaPasajeroVuelo>(), pax.Id, -3);
        var asientoOcho = _reglas.ValidarCapacidadYDisponibilidad(vuelo, Array.Empty<ReservaPasajeroVuelo>(), pax.Id, 8);

        Assert.False(asientoCero.EsValido);
        Assert.False(asientoNegativo.EsValido);
        Assert.False(asientoOcho.EsValido);
    }

    [Fact]
    [Trait("Caso", "PU-05")]
    [Trait("Tipo", "Unitaria")]
    [Trait("Prioridad", "Critica")]
    public void PU_05_DebeRechazarTransicionDeEstadoReservaNoPermitida()
    {
        // Confirmar sin pago aprobado debe rechazarse
        var pendienteSinPago = _reglas.ValidarTransicionEstadoReserva("PENDIENTE", "CONFIRMADA", tienePagoAprobado: false);
        // Reactivar una reserva CANCELADA o EXPIRADA debe rechazarse
        var canceladaAConfirmada = _reglas.ValidarTransicionEstadoReserva("CANCELADA", "CONFIRMADA", tienePagoAprobado: true);
        var expiradaAPendiente = _reglas.ValidarTransicionEstadoReserva("EXPIRADA", "PENDIENTE");
        // Confirmada -> Expirada no está permitida
        var confirmadaAExpirada = _reglas.ValidarTransicionEstadoReserva("CONFIRMADA", "EXPIRADA");

        Assert.False(pendienteSinPago.EsValida);
        Assert.False(canceladaAConfirmada.EsValida);
        Assert.False(expiradaAPendiente.EsValida);
        Assert.False(confirmadaAExpirada.EsValida);
    }

    [Fact]
    [Trait("Caso", "PU-06")]
    [Trait("Tipo", "Unitaria")]
    [Trait("Prioridad", "Critica")]
    public void PU_06_PagoRechazadoNoDebeMarcarCompraNiReservaComoPagada()
    {
        var reserva = new Reserva { Id = "res-pu06", CodigoReserva = "RV00000106", UsuarioId = "u1", Estado = "PENDIENTE" };
        var asignaciones = new List<ReservaPasajeroVuelo>
        {
            new() { Id = "a1", ReservaId = reserva.Id, PasajeroId = "p1", VueloId = "v1", NumeroAsiento = 1, ImporteTramo = 450m, Estado = "PENDIENTE" }
        };
        var compra = new Compra { Id = "c-pu06", ReservaId = reserva.Id, Estado = "PENDIENTE", Moneda = "USD", ClaveIdempotencia = Guid.NewGuid().ToString() };

        var resultado = _reglas.AplicarResultadoPagoSimulado(
            reserva, asignaciones, compra,
            "TARJETA_CREDITO", "VISA", "4532010000001234", "TITULAR PRUEBA",
            "RECHAZADO", compra.ClaveIdempotencia, nextPagoId: 1, nextComprobanteId: 1);

        Assert.True(resultado.Procesado);
        Assert.Equal("RECHAZADO", resultado.EstadoPago);
        Assert.Equal("PENDIENTE", compra.Estado);
        Assert.Equal("PENDIENTE", reserva.Estado);
        Assert.Equal("PENDIENTE", asignaciones[0].Estado);
        Assert.Empty(compra.Comprobantes);
        Assert.Single(compra.Pagos);
        Assert.Equal("RECHAZADO", compra.Pagos[0].Estado);
    }

    [Fact]
    [Trait("Caso", "PU-07")]
    [Trait("Tipo", "Unitaria")]
    [Trait("Prioridad", "Critica")]
    public void PU_07_AccionFueraDelRolAsignadoDebeSerDenegada()
    {
        Assert.False(_reglas.ValidarAccesoPorRol(IdentitySeeder.RolPasajero, "GestionAdministrativa"));
        Assert.False(_reglas.ValidarAccesoPorRol(IdentitySeeder.RolPasajero, "OperacionCounter"));
        Assert.False(_reglas.ValidarAccesoPorRol(IdentitySeeder.RolCounter, "GestionAdministrativa"));
        Assert.False(_reglas.ValidarAccesoPorRol(IdentitySeeder.RolAdministrador, "SoloSuperusuario"));

        // Roles válidos sí tienen acceso a sus políticas
        Assert.True(_reglas.ValidarAccesoPorRol(IdentitySeeder.RolSuperusuario, "SoloSuperusuario"));
        Assert.True(_reglas.ValidarAccesoPorRol(IdentitySeeder.RolAdministrador, "GestionAdministrativa"));
        Assert.True(_reglas.ValidarAccesoPorRol(IdentitySeeder.RolCounter, "OperacionCounter"));
        Assert.True(_reglas.ValidarAccesoPorRol(IdentitySeeder.RolPasajero, "AccesoPasajero"));
    }

    [Fact]
    [Trait("Caso", "PU-08")]
    [Trait("Tipo", "Unitaria")]
    [Trait("Prioridad", "Critica")]
    public void PU_08_CamposObligatoriosAusentesDebenFallarValidacionDeModelo()
    {
        var aeropuertoInvalido = new Aeropuerto { CodigoIATA = "", Nombre = "", Localidad = "" };
        var pasajeroInvalido = new Pasajero { NumeroDocumento = "", Nombres = "", Apellidos = "", Correo = "correo-invalido" };
        var modeloAeronaveInvalido = new ModeloAeronave { Fabricante = "", Nombre = "", CapacidadAsientos = 8 };

        var valAeropuerto = DatosPruebaOficiales.ValidarModeloConMetadata(aeropuertoInvalido);
        var valPasajero = DatosPruebaOficiales.ValidarModeloConMetadata(pasajeroInvalido);
        var valModelo = DatosPruebaOficiales.ValidarModeloConMetadata(modeloAeronaveInvalido);

        Assert.False(valAeropuerto.EsValido);
        Assert.True(valAeropuerto.Errores.Count >= 3);

        Assert.False(valPasajero.EsValido);
        Assert.True(valPasajero.Errores.Count >= 3);

        Assert.False(valModelo.EsValido);
        Assert.Contains(valModelo.Errores, e => e.ErrorMessage != null && e.ErrorMessage.Contains("7 asientos"));
    }
}
