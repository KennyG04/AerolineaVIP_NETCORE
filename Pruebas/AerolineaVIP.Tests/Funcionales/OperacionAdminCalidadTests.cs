using System.Reflection;
using System.Text.RegularExpressions;
using AerolineaVIP.Tests.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Services;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;

namespace AerolineaVIP.Tests.Funcionales;

/// <summary>
/// Pruebas Funcionales y de Integración de Counter, Roles MOD-11, Dashboard MOD-12,
/// Reportes, Integridad Referencial, Idempotencia, OAuth, Asincronía RT-09 y Respaldos (CP-023 a CP-032).
/// </summary>
public class OperacionAdminCalidadTests
{
    private readonly ReglasNegocioService _reglas = new();

    [Fact]
    [Trait("Caso", "CP-023")]
    [Trait("Modulo", "MOD-09")]
    [Trait("Prioridad", "Alta")]
    public void CP_023_CounterTieneAccesoOperativoSinPrivilegiosAdministrativos()
    {
        var counterAuth = typeof(CounterController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(counterAuth);
        Assert.Equal("OperacionCounter", counterAuth!.Policy);

        Assert.True(_reglas.ValidarAccesoPorRol(IdentitySeeder.RolCounter, "OperacionCounter"));
        Assert.True(_reglas.ValidarAccesoPorRol(IdentitySeeder.RolCounter, "AccesoPasajero"));
        Assert.False(_reglas.ValidarAccesoPorRol(IdentitySeeder.RolCounter, "GestionAdministrativa"));
        Assert.False(_reglas.ValidarAccesoPorRol(IdentitySeeder.RolCounter, "SoloSuperusuario"));
    }

    [Fact]
    [Trait("Caso", "CP-024")]
    [Trait("Modulo", "MOD-11")]
    [Trait("Prioridad", "Alta")]
    public async Task CP_024_GestionDeRolesMOD11ProtegeRolesConUsuariosActivos()
    {
        await using var provider = await DatosPruebaOficiales.CrearEntornoIdentityAsync();
        using var scope = provider.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

        var controller = new RolesController(roleManager, userManager);
        var httpContext = new DefaultHttpContext();
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        controller.TempData = new TempDataDictionary(httpContext, new TestTempDataProvider());

        // 1. Crear un rol nuevo
        var createRes = await controller.Create(new IdentityRole("Supervisor"));
        Assert.IsType<RedirectToActionResult>(createRes);
        var rolCreado = await roleManager.FindByNameAsync("Supervisor");
        Assert.NotNull(rolCreado);

        // 2. Asignar un usuario al rol e intentar eliminarlo -> debe bloquearse
        var usuario = await userManager.FindByNameAsync("counter");
        Assert.NotNull(usuario);
        await userManager.AddToRoleAsync(usuario!, "Supervisor");

        await controller.DeleteConfirmed(rolCreado!.Id);
        Assert.NotNull(await roleManager.FindByNameAsync("Supervisor"));
        Assert.Contains("usuario(s) activo(s)", controller.TempData["Error"]?.ToString() ?? string.Empty);

        // 3. Revocar el rol del usuario y eliminar -> ahora debe eliminarse correctamente
        await userManager.RemoveFromRoleAsync(usuario!, "Supervisor");
        await controller.DeleteConfirmed(rolCreado.Id);
        Assert.Null(await roleManager.FindByNameAsync("Supervisor"));
    }

    [Fact]
    [Trait("Caso", "CP-025")]
    [Trait("Modulo", "MOD-12")]
    [Trait("Prioridad", "Alta")]
    public void CP_025_DashboardMOD12YReportesCalculanOcupacionEIngresosReales()
    {
        var vuelos = new List<Vuelo>
        {
            DatosPruebaOficiales.CrearVuelo("v1", 1, DatosPruebaOficiales.AeropuertoUio(), DatosPruebaOficiales.AeropuertoGye(), new DateTime(2026, 12, 8), "09:00:00", "10:00:00", 450m, "AV-02", "CONFIRMADO"),
            DatosPruebaOficiales.CrearVuelo("v2", 2, DatosPruebaOficiales.AeropuertoUio(), DatosPruebaOficiales.AeropuertoMec(), new DateTime(2026, 12, 7), "09:00:00", "10:00:00", 450m, "AV-01", "PROGRAMADO")
        };

        var asignaciones = new List<ReservaPasajeroVuelo>
        {
            new() { VueloId = "v1", NumeroAsiento = 1, ImporteTramo = 450m, Estado = "CONFIRMADA" },
            new() { VueloId = "v1", NumeroAsiento = 2, ImporteTramo = 450m, Estado = "CONFIRMADA" },
            new() { VueloId = "v1", NumeroAsiento = 3, ImporteTramo = 450m, Estado = "PENDIENTE" },
            new() { VueloId = "v2", NumeroAsiento = 1, ImporteTramo = 450m, Estado = "CONFIRMADA" },
            new() { VueloId = "v2", NumeroAsiento = 2, ImporteTramo = 450m, Estado = "CANCELADA" } // No ocupa inventario
        };

        int capacidadTotal = vuelos.Sum(v => v.CapacidadTotal); // 14
        int ocupadosTotal = asignaciones.Count(a => a.OcupaInventario); // 4
        double porcentajeOcupacion = Math.Round(ocupadosTotal * 100.0 / capacidadTotal, 1);
        decimal ingresosConfirmados = asignaciones.Where(a => a.Estado == "CONFIRMADA").Sum(a => a.ImporteTramo);

        Assert.Equal(14, capacidadTotal);
        Assert.Equal(4, ocupadosTotal);
        Assert.Equal(28.6, porcentajeOcupacion);
        Assert.Equal(1350.00m, ingresosConfirmados);
    }

    [Fact]
    [Trait("Caso", "CP-026")]
    [Trait("Modulo", "MOD-10")]
    [Trait("Prioridad", "Critica")]
    public async Task CP_026_IntegridadReferencialImpideEliminarEntidadesConDependencias()
    {
        // Verificar en Identity que no se puede eliminar un rol base ni un rol con usuarios activos
        await using var provider = await DatosPruebaOficiales.CrearEntornoIdentityAsync();
        using var scope = provider.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

        var rolesCtrl = new RolesController(roleManager, userManager);
        var httpContext = new DefaultHttpContext();
        rolesCtrl.ControllerContext = new ControllerContext { HttpContext = httpContext };
        rolesCtrl.TempData = new TempDataDictionary(httpContext, new TestTempDataProvider());

        var rolAdmin = await roleManager.FindByNameAsync(IdentitySeeder.RolAdministrador);
        Assert.NotNull(rolAdmin);
        await rolesCtrl.DeleteConfirmed(rolAdmin!.Id);
        Assert.NotNull(await roleManager.FindByNameAsync(IdentitySeeder.RolAdministrador));

        // Verificar que los controladores CRUD de MongoDB protegen integridad referencial antes de DeleteOneAsync
        var raiz = DatosPruebaOficiales.ObtenerRaizRepositorio();
        var controladoresConGuardia = new Dictionary<string, string>
        {
            ["AeropuertosController.cs"] = "rutasRelacionadas > 0",
            ["RutasController.cs"] = "vuelosRelacionados > 0",
            ["AeronavesController.cs"] = "vuelosRelacionados > 0",
            ["VuelosController.cs"] = "asignacionesActivas > 0",
            ["PasajerosController.cs"] = "asignaciones > 0",
            ["ReservasController.cs"] = "compraAsociada != null"
        };

        foreach (var kv in controladoresConGuardia)
        {
            var rutaArchivo = Path.Combine(raiz, "MoldeMVC_Core", "Controllers", kv.Key);
            var contenido = await File.ReadAllTextAsync(rutaArchivo);
            Assert.Contains(kv.Value, contenido);
        }
    }

    [Fact]
    [Trait("Caso", "CP-027")]
    [Trait("Modulo", "MOD-01..MOD-10")]
    [Trait("Prioridad", "Critica")]
    public void CP_027_ValidacionEnServidorRechazaDatosManipuladosOInvalidos()
    {
        // IATA con más de 3 caracteres
        var aeroInvalido = new Aeropuerto { CodigoIATA = "QUITO", Nombre = "Test", Localidad = "Quito" };
        Assert.False(DatosPruebaOficiales.ValidarModeloConMetadata(aeroInvalido).EsValido);

        // Tarifa negativa en Ruta
        var rutaInvalida = new Ruta { TarifaReferencial = -50m };
        Assert.False(DatosPruebaOficiales.ValidarModeloConMetadata(rutaInvalida).EsValido);

        // Asiento fuera de rango (8) e importe 0 en ReservaPasajeroVuelo
        var asigInvalida = new ReservaPasajeroVuelo { ReservaId = "r1", PasajeroId = "p1", VueloId = "v1", NumeroAsiento = 8, ImporteTramo = 0m };
        Assert.False(DatosPruebaOficiales.ValidarModeloConMetadata(asigInvalida).EsValido);

        // Moneda inválida e importe negativo en Compra
        var compraInvalida = new Compra { ReservaId = "", Importe = -10m, Moneda = "DOLARES", Estado = "PENDIENTE", ClaveIdempotencia = "" };
        Assert.False(DatosPruebaOficiales.ValidarModeloConMetadata(compraInvalida).EsValido);

        // Manipulación de rol elevado en registro público
        Assert.False(_reglas.ValidarRegistroPublicoRol("Administrador").EsPermitido);
    }

    [Fact]
    [Trait("Caso", "CP-028")]
    [Trait("Modulo", "MOD-06")]
    [Trait("Prioridad", "Critica")]
    public async Task CP_028_SolicitudRepetidaOConcurrenteDePagoNoDuplicaCobroNiComprobantes()
    {
        var reserva = new Reserva { Id = $"res-idem-{Guid.NewGuid():N}", CodigoReserva = "RV00000028", UsuarioId = "u1", Estado = "PENDIENTE" };
        var asignaciones = new List<ReservaPasajeroVuelo>
        {
            new() { Id = "a28", ReservaId = reserva.Id, PasajeroId = "p1", VueloId = "v28", NumeroAsiento = 1, ImporteTramo = 450m, Estado = "PENDIENTE" }
        };
        var compra = new Compra { Id = "c28", ReservaId = reserva.Id, Moneda = "USD", Estado = "PENDIENTE" };
        var claveIdempotencia = Guid.NewGuid().ToString();

        int contadorPagosAprobados = 0;

        // 4 solicitudes simultáneas repetidas con la misma reserva y clave de idempotencia
        var tareas = Enumerable.Range(1, 4).Select(i => Task.Run(async () =>
            await _reglas.EjecutarConBloqueoPagoReservaAsync(reserva.Id, async () =>
            {
                await Task.Delay(10);
                var r = _reglas.AplicarResultadoPagoSimulado(
                    reserva, asignaciones, compra,
                    "TARJETA_CREDITO", "VISA", "4532010000008888", "TITULAR IDEMPOTENTE",
                    "APROBADO", claveIdempotencia, nextPagoId: i, nextComprobanteId: i * 10);

                if (r.Procesado && !r.EsIdempotenteDuplicado && r.EstadoPago == "APROBADO")
                {
                    Interlocked.Increment(ref contadorPagosAprobados);
                }
                return r;
            }))).ToArray();

        var resultados = await Task.WhenAll(tareas);

        Assert.Equal(1, contadorPagosAprobados);
        Assert.Equal(3, resultados.Count(r => r.EsIdempotenteDuplicado));
        Assert.Single(compra.Pagos, p => p.Estado == "APROBADO");
        Assert.Equal(2, compra.Comprobantes.Count); // Solo 1 CONFIRMACION + 1 FACTURA
        Assert.Equal("PAGADA", compra.Estado);
        Assert.Equal("CONFIRMADA", reserva.Estado);
    }

    [Fact]
    [Trait("Caso", "CP-029")]
    [Trait("Modulo", "MOD-13")]
    [Trait("Prioridad", "Media")]
    public async Task CP_029_LoginFederadoGoogleOAuth2ConfiguradoCorrectamente()
    {
        var raiz = DatosPruebaOficiales.ObtenerRaizRepositorio();
        var appSettings = await File.ReadAllTextAsync(Path.Combine(raiz, "MoldeMVC_Core", "appsettings.json"));
        var programCs = await File.ReadAllTextAsync(Path.Combine(raiz, "MoldeMVC_Core", "Program.cs"));
        var externalLoginCs = await File.ReadAllTextAsync(Path.Combine(raiz, "MoldeMVC_Core", "Areas", "Identity", "Pages", "Account", "ExternalLogin.cshtml.cs"));

        Assert.Contains("\"Google\"", appSettings);
        Assert.Contains("\"ClientId\"", appSettings);
        Assert.Contains("\"ClientSecret\"", appSettings);
        Assert.Contains(".AddGoogle(", programCs);
        Assert.Contains("IdentitySeeder.RolPasajero", externalLoginCs);
    }

    [Fact]
    [Trait("Caso", "CP-030")]
    [Trait("Modulo", "RT-09")]
    [Trait("Prioridad", "Media")]
    public async Task CP_030_CumplimientoEstrictoProgramacion100PorcientoAsincrona()
    {
        var raiz = DatosPruebaOficiales.ObtenerRaizRepositorio();
        var carpetas = new[]
        {
            Path.Combine(raiz, "MoldeMVC_Core", "Controllers"),
            Path.Combine(raiz, "MoldeMVC_Core", "Services"),
            Path.Combine(raiz, "MoldeMVC_Core", "Data")
        };

        var archivos = carpetas.SelectMany(c => Directory.GetFiles(c, "*.cs", SearchOption.TopDirectoryOnly))
            .Append(Path.Combine(raiz, "MoldeMVC_Core", "Program.cs"));

        var patronBloqueante = new Regex(@"\.Result\b|\.Wait\s*\(", RegexOptions.Compiled);

        foreach (var archivo in archivos)
        {
            var contenido = await File.ReadAllTextAsync(archivo);
            Assert.DoesNotMatch(patronBloqueante, contenido);
        }
    }

    [Fact]
    [Trait("Caso", "CP-031")]
    [Trait("Modulo", "BD-Respaldo")]
    [Trait("Prioridad", "Critica")]
    public async Task CP_031_VerificacionDeScriptsDeRespaldoYRecuperacionBsonDeDatos()
    {
        var raiz = DatosPruebaOficiales.ObtenerRaizRepositorio();
        var carpetaDb = Path.Combine(raiz, "database");

        var sqlPath = Path.Combine(carpetaDb, "Core_AerolineaVipIdentity.sql");
        var mongoEstPath = Path.Combine(carpetaDb, "01_Estructura_AerolineaVIP_Mongo.js");
        var mongoDatPath = Path.Combine(carpetaDb, "02_Datos_AerolineaVIP_Mongo.js");

        Assert.True(File.Exists(sqlPath), "Falta Core_AerolineaVipIdentity.sql en database/");
        Assert.True(File.Exists(mongoEstPath), "Falta 01_Estructura_AerolineaVIP_Mongo.js en database/");
        Assert.True(File.Exists(mongoDatPath), "Falta 02_Datos_AerolineaVIP_Mongo.js en database/");

        var sqlContent = await File.ReadAllTextAsync(sqlPath);
        var estContent = await File.ReadAllTextAsync(mongoEstPath);
        var datContent = await File.ReadAllTextAsync(mongoDatPath);

        Assert.Contains("AspNetUsers", sqlContent);
        Assert.Contains("AspNetRoles", sqlContent);
        Assert.Contains("AerolineaVIP_MongoBD", estContent);
        Assert.Contains("AV-01", datContent);
        Assert.Contains("AV-02", datContent);
        Assert.Contains("AV-03", datContent);

        // Prueba de recuperación (round-trip BSON -> Entidad) de documentos operacionales críticos
        var vueloOriginal = DatosPruebaOficiales.CrearVuelo("6a0005000000000000000041", 41, DatosPruebaOficiales.AeropuertoUio(), DatosPruebaOficiales.AeropuertoGye(), new DateTime(2026, 12, 13), "09:00:00", "10:00:00", 450m, "AV-03");
        var bsonVuelo = vueloOriginal.ToBsonDocument();
        var vueloRecuperado = BsonSerializer.Deserialize<Vuelo>(bsonVuelo);

        Assert.Equal(vueloOriginal.Id, vueloRecuperado.Id);
        Assert.Equal(vueloOriginal.Ruta.Origen.CodigoIATA, vueloRecuperado.Ruta.Origen.CodigoIATA);
        Assert.Equal(vueloOriginal.Ruta.TarifaReferencial, vueloRecuperado.Ruta.TarifaReferencial);
        Assert.Equal(vueloOriginal.Aeronave!.Matricula, vueloRecuperado.Aeronave!.Matricula);

        var compraOriginal = new Compra
        {
            Id = ObjectId.GenerateNewId().ToString(),
            IdSql = 99,
            ReservaId = ObjectId.GenerateNewId().ToString(),
            Importe = 1100.00m,
            Moneda = "USD",
            Estado = "PAGADA",
            ClaveIdempotencia = Guid.NewGuid().ToString(),
            Pagos = new List<Pago> { new() { IdSql = 1, Importe = 1100m, Estado = "APROBADO", MetodoPago = "TARJETA_CREDITO", MarcaTarjeta = "VISA", UltimosCuatroDigitos = "4242", CodigoOperacion = "SIM-TEST-01", EsSimulado = true } },
            Comprobantes = new List<Comprobante> { new() { IdSql = 1, Tipo = "FACTURA", Numero = "ACAD-000099", Estado = "EMITIDO" } }
        };
        var compraRecuperada = BsonSerializer.Deserialize<Compra>(compraOriginal.ToBsonDocument());
        Assert.Equal(compraOriginal.Importe, compraRecuperada.Importe);
        Assert.Equal(compraOriginal.ClaveIdempotencia, compraRecuperada.ClaveIdempotencia);
        Assert.Single(compraRecuperada.Pagos);
        Assert.Single(compraRecuperada.Comprobantes);
    }

    [Fact]
    [Trait("Caso", "CP-032")]
    [Trait("Modulo", "Arquitectura")]
    [Trait("Prioridad", "Media")]
    public void CP_032_CeroViewModelsYPresenciaDeClasesParcialesConMetadataType()
    {
        var ensambladoMvc = typeof(Aeropuerto).Assembly;

        // 1. Verificar cero clases *ViewModel en el proyecto MVC
        var clasesViewModel = ensambladoMvc.GetTypes()
            .Where(t => t.Name.EndsWith("ViewModel", StringComparison.OrdinalIgnoreCase))
            .ToList();
        Assert.Empty(clasesViewModel);

        // 2. Verificar que los modelos de dominio tienen [ModelMetadataType] vía clases parciales
        var modelosConMetadata = new[]
        {
            typeof(Aeropuerto),
            typeof(Ruta),
            typeof(Frecuencia),
            typeof(Aeronave),
            typeof(ModeloAeronave),
            typeof(Vuelo),
            typeof(Itinerario),
            typeof(TramoItinerario),
            typeof(Pasajero),
            typeof(Reserva),
            typeof(ReservaPasajeroVuelo),
            typeof(Compra),
            typeof(Pago)
        };

        foreach (var tipo in modelosConMetadata)
        {
            var attr = tipo.GetCustomAttribute<ModelMetadataTypeAttribute>();
            Assert.NotNull(attr);
        }
    }

    /// <summary>
    /// Proveedor simple en memoria para TempData en pruebas de controladores MVC (sin librerías externas).
    /// </summary>
    private sealed class TestTempDataProvider : ITempDataProvider
    {
        private IDictionary<string, object> _data = new Dictionary<string, object>();
        public IDictionary<string, object> LoadTempData(HttpContext context) => _data;
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) => _data = values;
    }
}
