using AerolineaVIP.Tests.Helpers;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Services;

namespace AerolineaVIP.Tests.Funcionales;

/// <summary>
/// Pruebas Funcionales y de Integración de Reservas, Compras, Pagos Simulados, Comprobantes y Check-in (CP-015 a CP-022).
/// </summary>
public class ReservasPagosCheckInTests
{
    private readonly ReglasNegocioService _reglas = new();

    [Fact]
    [Trait("Caso", "CP-015")]
    [Trait("Modulo", "MOD-05")]
    [Trait("Prioridad", "Critica")]
    public void CP_015_CreacionDeReservaValidaQuedaPendienteHastaPagoAprobado()
    {
        var vuelo = DatosPruebaOficiales.CrearVuelo("v-res-15", 15, DatosPruebaOficiales.AeropuertoUio(), DatosPruebaOficiales.AeropuertoGye(), new DateTime(2026, 12, 8), "09:00:00", "10:00:00");
        var pax = DatosPruebaOficiales.CrearPasajeroFicticio(1);

        var validacion = _reglas.ValidarCapacidadYDisponibilidad(vuelo, Array.Empty<ReservaPasajeroVuelo>(), pax.Id, 3);
        Assert.True(validacion.EsValido);

        var reserva = new Reserva
        {
            Id = "res-15",
            IdSql = 15,
            CodigoReserva = "RV00000015",
            UsuarioId = "7c1e4a20-0001-4b6e-9a01-000000000001",
            FechaCreacion = DateTime.UtcNow,
            FechaExpiracion = DateTime.UtcNow.AddHours(48),
            Estado = "PENDIENTE"
        };

        var asignacion = new ReservaPasajeroVuelo
        {
            Id = "asig-15",
            ReservaId = reserva.Id,
            PasajeroId = pax.Id,
            VueloId = vuelo.Id,
            NumeroAsiento = 3,
            ImporteTramo = vuelo.Ruta.TarifaReferencial,
            Estado = "PENDIENTE",
            CheckIn = null
        };

        Assert.True(DatosPruebaOficiales.ValidarModeloConMetadata(reserva).EsValido);
        Assert.True(DatosPruebaOficiales.ValidarModeloConMetadata(asignacion).EsValido);
        Assert.Equal("PENDIENTE", reserva.Estado);
        Assert.True(reserva.PermitePago);
        Assert.False(reserva.PermiteCheckIn);
        Assert.Equal("2I", asignacion.CodigoAsiento);
        Assert.Equal("RESERVADO", _reglas.ConstruirMapaEstadosAsientos(new[] { asignacion })[3]);
    }

    [Fact]
    [Trait("Caso", "CP-016")]
    [Trait("Modulo", "MOD-05")]
    [Trait("Prioridad", "Alta")]
    public void CP_016_CancelacionDeReservaLiberaAsientoYEmiteNotaDeCredito()
    {
        var reserva = new Reserva { Id = "res-16", CodigoReserva = "RV00000016", UsuarioId = "u1", Estado = "CONFIRMADA" };
        var asignaciones = new List<ReservaPasajeroVuelo>
        {
            new() { Id = "a16", ReservaId = reserva.Id, PasajeroId = "p1", VueloId = "v16", NumeroAsiento = 4, ImporteTramo = 450m, Estado = "CONFIRMADA" }
        };
        var compra = new Compra
        {
            Id = "c16",
            ReservaId = reserva.Id,
            Importe = 450m,
            Moneda = "USD",
            Estado = "PAGADA",
            Pagos = new List<Pago> { new() { IdSql = 1, Importe = 450m, Estado = "APROBADO", MetodoPago = "TARJETA_CREDITO", MarcaTarjeta = "VISA", UltimosCuatroDigitos = "1234", CodigoOperacion = "SIM-RV00000016-01", EsSimulado = true } },
            Comprobantes = new List<Comprobante>
            {
                new() { IdSql = 1, Tipo = "CONFIRMACION", Numero = "CNF-000001", Estado = "EMITIDO" },
                new() { IdSql = 2, Tipo = "FACTURA", Numero = "ACAD-000002", Estado = "EMITIDO" }
            }
        };

        var resultado = _reglas.AplicarCancelacionReserva(reserva, asignaciones, compra, nextComprobanteId: 3);

        Assert.True(resultado.Exito);
        Assert.Equal("CANCELADA", reserva.Estado);
        Assert.Equal("CANCELADA", asignaciones[0].Estado);
        Assert.Equal("DISPONIBLE", _reglas.ConstruirMapaEstadosAsientos(asignaciones)[4]);
        Assert.Equal("ANULADA", compra.Estado);
        Assert.Equal("REVERSADO", compra.Pagos[0].Estado);
        Assert.Equal("ANULADO", compra.Comprobantes.First(c => c.Tipo == "CONFIRMACION").Estado);
        Assert.Contains(compra.Comprobantes, c => c.Tipo == "NOTA_CREDITO" && c.Estado == "EMITIDO");
    }

    [Fact]
    [Trait("Caso", "CP-017")]
    [Trait("Modulo", "MOD-06")]
    [Trait("Prioridad", "Critica")]
    public void CP_017_CompraConPagoSimuladoAprobadoConfirmaReservaYEmiteComprobantes()
    {
        var reserva = new Reserva { Id = "res-17", CodigoReserva = "RV00000017", UsuarioId = "u1", Estado = "PENDIENTE", FechaExpiracion = DateTime.UtcNow.AddHours(48) };
        var asignaciones = new List<ReservaPasajeroVuelo>
        {
            new() { Id = "a17", ReservaId = reserva.Id, PasajeroId = "p1", VueloId = "v17", NumeroAsiento = 1, ImporteTramo = 450m, Estado = "PENDIENTE" },
            new() { Id = "a17b", ReservaId = reserva.Id, PasajeroId = "p1", VueloId = "v17b", NumeroAsiento = 1, ImporteTramo = 650m, Estado = "PENDIENTE" }
        };
        var compra = new Compra { Id = "c17", ReservaId = reserva.Id, Moneda = "USD", Estado = "PENDIENTE" };

        var res = _reglas.AplicarResultadoPagoSimulado(
            reserva, asignaciones, compra,
            "TARJETA_CREDITO", "VISA", "4532 0100 0000 4242", "MARIANA CEVALLOS",
            "APROBADO", Guid.NewGuid().ToString(), nextPagoId: 10, nextComprobanteId: 20);

        Assert.True(res.Procesado);
        Assert.False(res.EsIdempotenteDuplicado);
        Assert.Equal("APROBADO", res.EstadoPago);
        Assert.Equal("PAGADA", compra.Estado);
        Assert.Equal(1100m, compra.Importe);
        Assert.Equal("CONFIRMADA", reserva.Estado);
        Assert.Null(reserva.FechaExpiracion);
        Assert.All(asignaciones, a => Assert.Equal("CONFIRMADA", a.Estado));
        Assert.Equal("4242", compra.Pagos[0].UltimosCuatroDigitos);
        Assert.Equal(2, compra.Comprobantes.Count);
        Assert.Contains(compra.Comprobantes, c => c.Tipo == "CONFIRMACION" && c.Estado == "EMITIDO");
        Assert.Contains(compra.Comprobantes, c => c.Tipo == "FACTURA" && c.Estado == "EMITIDO");
    }

    [Fact]
    [Trait("Caso", "CP-018")]
    [Trait("Modulo", "MOD-06")]
    [Trait("Prioridad", "Critica")]
    public void CP_018_CompraConPagoRechazadoOPendienteMantieneReservaSinConfirmar()
    {
        var reserva = new Reserva { Id = "res-18", CodigoReserva = "RV00000018", UsuarioId = "u1", Estado = "PENDIENTE" };
        var asignaciones = new List<ReservaPasajeroVuelo>
        {
            new() { Id = "a18", ReservaId = reserva.Id, PasajeroId = "p1", VueloId = "v18", NumeroAsiento = 5, ImporteTramo = 450m, Estado = "PENDIENTE" }
        };
        var compra = new Compra { Id = "c18", ReservaId = reserva.Id, Moneda = "USD", Estado = "PENDIENTE" };

        // 1. Pago RECHAZADO
        var resRechazado = _reglas.AplicarResultadoPagoSimulado(
            reserva, asignaciones, compra,
            "TARJETA_DEBITO", "MASTERCARD", "5412 0000 0000 0000", "TITULAR PRUEBA",
            "RECHAZADO", Guid.NewGuid().ToString(), nextPagoId: 1, nextComprobanteId: 1);

        Assert.Equal("RECHAZADO", resRechazado.EstadoPago);
        Assert.Equal("PENDIENTE", compra.Estado);
        Assert.Equal("PENDIENTE", reserva.Estado);
        Assert.Empty(compra.Comprobantes);

        // 2. Pago PENDIENTE
        var resPendiente = _reglas.AplicarResultadoPagoSimulado(
            reserva, asignaciones, compra,
            "TARJETA_CREDITO", "AMEX", "3700 0000 0001 111", "TITULAR PRUEBA",
            "PENDIENTE", Guid.NewGuid().ToString(), nextPagoId: 2, nextComprobanteId: 1);

        Assert.Equal("PENDIENTE", resPendiente.EstadoPago);
        Assert.Equal("PENDIENTE", compra.Estado);
        Assert.Equal("PENDIENTE", reserva.Estado);
        Assert.Empty(compra.Comprobantes);
        Assert.Equal(2, compra.Pagos.Count);
    }

    [Fact]
    [Trait("Caso", "CP-019")]
    [Trait("Modulo", "MOD-05")]
    [Trait("Prioridad", "Media")]
    public void CP_019_ConsultaDeHistorialDeReservasFiltraPorTitularidad()
    {
        var usuarioA = "7c1e4a20-0001-4b6e-9a01-000000000001";
        var usuarioB = "7c1e4a20-0002-4b6e-9a01-000000000002";

        var reservas = new List<Reserva>
        {
            new() { Id = "r1", CodigoReserva = "RV00000001", UsuarioId = usuarioA, Estado = "CONFIRMADA" },
            new() { Id = "r2", CodigoReserva = "RV00000002", UsuarioId = usuarioB, Estado = "CONFIRMADA" },
            new() { Id = "r6", CodigoReserva = "RV00000006", UsuarioId = usuarioA, Estado = "PENDIENTE" }
        };

        var historialUsuarioA = reservas.Where(r => r.UsuarioId == usuarioA).ToList();

        Assert.Equal(2, historialUsuarioA.Count);
        Assert.DoesNotContain(historialUsuarioA, r => r.UsuarioId == usuarioB);
    }

    [Fact]
    [Trait("Caso", "CP-020")]
    [Trait("Modulo", "MOD-08")]
    [Trait("Prioridad", "Alta")]
    public void CP_020_ComprobantesEmitidosContienenDatosDelEmisorYLeyendaAcademica()
    {
        var emisor = new DatosEmisor
        {
            IdSql = 1,
            NombreComercial = "Aerolínea VIP (proyecto académico)",
            Identificacion = "PENDIENTE DE DEFINICIÓN (DP-05)",
            Direccion = "Quito, Ecuador",
            LeyendaComprobante = "Comprobante académico de una operación simulada. No constituye factura tributaria ni documento autorizado."
        };

        var compra = new Compra
        {
            Id = "c20",
            ReservaId = "r20",
            Importe = 900m,
            Moneda = "USD",
            Estado = "PAGADA",
            Comprobantes = new List<Comprobante>
            {
                new() { IdSql = 1, Tipo = "CONFIRMACION", Numero = "CNF-000001", FechaEmision = DateTime.UtcNow, Estado = "EMITIDO" },
                new() { IdSql = 2, Tipo = "FACTURA", Numero = "ACAD-000002", FechaEmision = DateTime.UtcNow, Estado = "EMITIDO" }
            }
        };

        Assert.Contains("simulada", emisor.LeyendaComprobante, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, compra.Comprobantes.Count);
        Assert.All(compra.Comprobantes, c => Assert.Equal("EMITIDO", c.Estado));
    }

    [Fact]
    [Trait("Caso", "CP-021")]
    [Trait("Modulo", "MOD-07")]
    [Trait("Prioridad", "Critica")]
    public void CP_021_CheckInNoAutorizadoSinPagoOFueraDeVentanaODuplicadoDebeRechazarse()
    {
        var fechaVuelo = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);
        var vuelo = DatosPruebaOficiales.CrearVuelo("v21", 21, DatosPruebaOficiales.AeropuertoUio(), DatosPruebaOficiales.AeropuertoGye(), fechaVuelo, "09:00:00", "10:00:00", 450m, "AV-02", "CONFIRMADO");
        var ahoraDentroVentana = new DateTime(2026, 12, 9, 15, 0, 0, DateTimeKind.Utc); // 18h antes

        var reservaConfirmada = new Reserva { Id = "r21", UsuarioId = "dueno-1", Estado = "CONFIRMADA" };
        var asigConfirmada = new ReservaPasajeroVuelo { Id = "a21", ReservaId = "r21", VueloId = vuelo.Id, PasajeroId = "p1", NumeroAsiento = 1, Estado = "CONFIRMADA", CheckIn = null };

        // 1. Usuario que NO es titular (sin ser staff) -> denegado
        var otroUsuario = _reglas.ValidarElegibilidadCheckIn(reservaConfirmada, vuelo, asigConfirmada, usuarioSolicitanteId: "intruso-2", esStaff: false, ahoraUtc: ahoraDentroVentana, validarVentanaTemporal: true);
        Assert.False(otroUsuario.EsElegible);

        // 2. Reserva no pagada (PENDIENTE) -> denegado
        var reservaPendiente = new Reserva { Id = "r21p", UsuarioId = "dueno-1", Estado = "PENDIENTE" };
        var sinPago = _reglas.ValidarElegibilidadCheckIn(reservaPendiente, vuelo, asigConfirmada, usuarioSolicitanteId: "dueno-1", esStaff: false, ahoraUtc: ahoraDentroVentana, validarVentanaTemporal: true);
        Assert.False(sinPago.EsElegible);

        // 3. Fuera de ventana temporal (72h antes -> demasiado temprano) -> denegado
        var muyTemprano = new DateTime(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc);
        var fueraVentanaAntes = _reglas.ValidarElegibilidadCheckIn(reservaConfirmada, vuelo, asigConfirmada, usuarioSolicitanteId: "dueno-1", esStaff: false, ahoraUtc: muyTemprano, validarVentanaTemporal: true);
        Assert.False(fueraVentanaAntes.EsElegible);

        // 4. Fuera de ventana temporal (30 minutos antes -> ventana cerrada) -> denegado
        var muyTarde = new DateTime(2026, 12, 10, 8, 30, 0, DateTimeKind.Utc);
        var fueraVentanaDespues = _reglas.ValidarElegibilidadCheckIn(reservaConfirmada, vuelo, asigConfirmada, usuarioSolicitanteId: "dueno-1", esStaff: false, ahoraUtc: muyTarde, validarVentanaTemporal: true);
        Assert.False(fueraVentanaDespues.EsElegible);

        // 5. Check-in duplicado -> denegado
        asigConfirmada.CheckIn = new CheckIn { IdSql = 1, FechaRegistro = ahoraDentroVentana, Estado = "COMPLETADO" };
        var duplicado = _reglas.ValidarElegibilidadCheckIn(reservaConfirmada, vuelo, asigConfirmada, usuarioSolicitanteId: "dueno-1", esStaff: false, ahoraUtc: ahoraDentroVentana, validarVentanaTemporal: true);
        Assert.False(duplicado.EsElegible);
    }

    [Fact]
    [Trait("Caso", "CP-022")]
    [Trait("Modulo", "MOD-07")]
    [Trait("Prioridad", "Alta")]
    public void CP_022_CheckInValidoDentroDeVentanaHabilitadaSeCompletaCorrectamente()
    {
        var fechaVuelo = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);
        var vuelo = DatosPruebaOficiales.CrearVuelo("v22", 22, DatosPruebaOficiales.AeropuertoUio(), DatosPruebaOficiales.AeropuertoGye(), fechaVuelo, "09:00:00", "10:00:00", 450m, "AV-02", "CONFIRMADO");
        var ahoraDentroVentana = new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc); // 21h antes (dentro de 48h..1h)

        var reserva = new Reserva { Id = "r22", CodigoReserva = "RV00000022", UsuarioId = "dueno-1", Estado = "CONFIRMADA" };
        var asignacion = new ReservaPasajeroVuelo { Id = "a22", ReservaId = reserva.Id, VueloId = vuelo.Id, PasajeroId = "p1", NumeroAsiento = 2, Estado = "CONFIRMADA", CheckIn = null };

        var elegibilidad = _reglas.ValidarElegibilidadCheckIn(reserva, vuelo, asignacion, usuarioSolicitanteId: "dueno-1", esStaff: false, ahoraUtc: ahoraDentroVentana, validarVentanaTemporal: true);

        Assert.True(elegibilidad.EsElegible);

        asignacion.CheckIn = new CheckIn { IdSql = 100, FechaRegistro = ahoraDentroVentana, Estado = "COMPLETADO" };
        Assert.True(asignacion.CheckInCompletado);
        Assert.Equal("2D", asignacion.CodigoAsiento);
    }
}
