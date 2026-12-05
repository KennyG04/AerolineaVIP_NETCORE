using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MongoDB.Bson;

namespace AerolineaVIP.Tests.Helpers;

/// <summary>
/// Datos oficiales de prueba de Aerolínea VIP (flota AV-01..AV-03 de 7 asientos,
/// rutas Guayaquil / Manta / Galápagos 4 tramos y pasajeros ficticios) + utilidades de validación e Identity.
/// </summary>
public static class DatosPruebaOficiales
{
    public static readonly string OidUio = "6a0002000000000000000001";
    public static readonly string OidGye = "6a0002000000000000000002";
    public static readonly string OidMec = "6a0002000000000000000003";
    public static readonly string OidGps = "6a0002000000000000000004";

    public static AeropuertoResumen AeropuertoUio() => new()
    {
        AeropuertoId = OidUio,
        CodigoIATA = "UIO",
        Nombre = "Aeropuerto Internacional Mariscal Sucre",
        Localidad = "Quito"
    };

    public static AeropuertoResumen AeropuertoGye() => new()
    {
        AeropuertoId = OidGye,
        CodigoIATA = "GYE",
        Nombre = "Aeropuerto Internacional José Joaquín de Olmedo",
        Localidad = "Guayaquil"
    };

    public static AeropuertoResumen AeropuertoMec() => new()
    {
        AeropuertoId = OidMec,
        CodigoIATA = "MEC",
        Nombre = "Aeropuerto Internacional Eloy Alfaro",
        Localidad = "Manta"
    };

    public static AeropuertoResumen AeropuertoGps() => new()
    {
        AeropuertoId = OidGps,
        CodigoIATA = "GPS",
        Nombre = "Aeropuerto Ecológico Seymour",
        Localidad = "Galápagos"
    };

    public static List<Aeronave> CrearFlotaOficial() => new()
    {
        new Aeronave
        {
            Id = "6a0004000000000000000001",
            IdSql = 1,
            Matricula = "AV-01",
            Estado = "DISPONIBLE",
            Modelo = new ModeloAeronave { IdSql = 1, Fabricante = "Embraer", Nombre = "Phenom 300E", CapacidadAsientos = 7 },
            Asientos = Aeronave.CrearAsientosEstandarPhenom300E()
        },
        new Aeronave
        {
            Id = "6a0004000000000000000002",
            IdSql = 2,
            Matricula = "AV-02",
            Estado = "DISPONIBLE",
            Modelo = new ModeloAeronave { IdSql = 1, Fabricante = "Embraer", Nombre = "Phenom 300E", CapacidadAsientos = 7 },
            Asientos = Aeronave.CrearAsientosEstandarPhenom300E()
        },
        new Aeronave
        {
            Id = "6a0004000000000000000003",
            IdSql = 3,
            Matricula = "AV-03",
            Estado = "DISPONIBLE",
            Modelo = new ModeloAeronave { IdSql = 1, Fabricante = "Embraer", Nombre = "Phenom 300E", CapacidadAsientos = 7 },
            Asientos = Aeronave.CrearAsientosEstandarPhenom300E()
        }
    };

    public static Ruta RutaQuitoGuayaquil() => new()
    {
        Id = "6a0003000000000000000001",
        IdSql = 1,
        Origen = AeropuertoUio(),
        Destino = AeropuertoGye(),
        TarifaReferencial = 450.00m,
        Activa = true,
        Frecuencias = new List<Frecuencia>
        {
            new() { IdSql = 1, DiaSemana = 2, HoraSalida = "09:00:00", HoraLlegada = "10:00:00", Activa = true },
            new() { IdSql = 4, DiaSemana = 4, HoraSalida = "09:00:00", HoraLlegada = "10:00:00", Activa = true },
            new() { IdSql = 7, DiaSemana = 6, HoraSalida = "09:00:00", HoraLlegada = "10:00:00", Activa = true },
            new() { IdSql = 19, DiaSemana = 7, HoraSalida = "09:00:00", HoraLlegada = "10:00:00", Activa = true }
        }
    };

    public static Ruta RutaQuitoManta() => new()
    {
        Id = "6a0003000000000000000003",
        IdSql = 3,
        Origen = AeropuertoUio(),
        Destino = AeropuertoMec(),
        TarifaReferencial = 450.00m,
        Activa = true,
        Frecuencias = new List<Frecuencia>
        {
            new() { IdSql = 10, DiaSemana = 1, HoraSalida = "09:00:00", HoraLlegada = "10:00:00", Activa = true },
            new() { IdSql = 13, DiaSemana = 3, HoraSalida = "09:00:00", HoraLlegada = "10:00:00", Activa = true },
            new() { IdSql = 16, DiaSemana = 5, HoraSalida = "09:00:00", HoraLlegada = "10:00:00", Activa = true }
        }
    };

    public static Ruta RutaGuayaquilGalapagos() => new()
    {
        Id = "6a0003000000000000000005",
        IdSql = 5,
        Origen = AeropuertoGye(),
        Destino = AeropuertoGps(),
        TarifaReferencial = 650.00m,
        Activa = true,
        Frecuencias = new List<Frecuencia>
        {
            new() { IdSql = 20, DiaSemana = 7, HoraSalida = "11:00:00", HoraLlegada = "13:00:00", Activa = true }
        }
    };

    public static Vuelo CrearVuelo(
        string id,
        int idSql,
        AeropuertoResumen origen,
        AeropuertoResumen destino,
        DateTime fechaOperacion,
        string horaSalida,
        string horaLlegada,
        decimal tarifa = 450.00m,
        string matricula = "AV-01",
        string estado = "PROGRAMADO")
    {
        return new Vuelo
        {
            Id = id,
            IdSql = idSql,
            FechaOperacion = DateTime.SpecifyKind(fechaOperacion.Date, DateTimeKind.Utc),
            Estado = estado,
            Ruta = new RutaResumenVuelo
            {
                RutaId = ObjectId.GenerateNewId().ToString(),
                TarifaReferencial = tarifa,
                Origen = origen,
                Destino = destino
            },
            Frecuencia = new FrecuenciaResumenVuelo
            {
                IdSql = idSql,
                DiaSemana = Frecuencia.ConvertirDayOfWeek(fechaOperacion.DayOfWeek),
                HoraSalida = horaSalida,
                HoraLlegada = horaLlegada
            },
            Aeronave = new AeronaveResumenVuelo
            {
                AeronaveId = "6a0004000000000000000001",
                Matricula = matricula,
                Fabricante = "Embraer",
                Modelo = "Phenom 300E",
                CapacidadAsientos = 7
            }
        };
    }

    public static List<Vuelo> CrearItinerarioGalapagos4Tramos(DateTime domingo)
    {
        return new List<Vuelo>
        {
            CrearVuelo("6a0005000000000000000041", 41, AeropuertoUio(), AeropuertoGye(), domingo, "09:00:00", "10:00:00", 450m, "AV-03"),
            CrearVuelo("6a0005000000000000000042", 42, AeropuertoGye(), AeropuertoGps(), domingo, "11:00:00", "13:00:00", 650m, "AV-03"),
            CrearVuelo("6a0005000000000000000043", 43, AeropuertoGps(), AeropuertoGye(), domingo, "15:00:00", "17:00:00", 650m, "AV-03"),
            CrearVuelo("6a0005000000000000000044", 44, AeropuertoGye(), AeropuertoUio(), domingo, "18:00:00", "19:00:00", 450m, "AV-03")
        };
    }

    public static Pasajero CrearPasajeroFicticio(int indice) => new()
    {
        Id = $"6a00060000000000000000{indice:D2}",
        IdSql = indice,
        TipoDocumento = new TipoDocumentoEmb { Codigo = "CEDULA", Descripcion = "Cédula de identidad" },
        NumeroDocumento = $"17100000{indice:D2}",
        Nombres = $"Pasajero{indice}",
        Apellidos = "Prueba VIP",
        Correo = $"pasajero{indice}@aerolineavip.test",
        Telefono = $"09910000{indice:D2}",
        FechaRegistro = DateTime.UtcNow
    };

    /// <summary>
    /// Ejecuta validación real de DataAnnotations respetando [ModelMetadataType] de las clases parciales.
    /// </summary>
    public static (bool EsValido, List<ValidationResult> Errores) ValidarModeloConMetadata(object modelo)
    {
        var tipo = modelo.GetType();
        var metadataAttr = tipo
            .GetCustomAttributes(typeof(ModelMetadataTypeAttribute), inherit: true)
            .OfType<ModelMetadataTypeAttribute>()
            .FirstOrDefault();

        if (metadataAttr != null)
        {
            TypeDescriptor.AddProviderTransparent(
                new AssociatedMetadataTypeTypeDescriptionProvider(tipo, metadataAttr.MetadataType),
                tipo);
        }

        var context = new ValidationContext(modelo);
        var resultados = new List<ValidationResult>();
        bool esValido = Validator.TryValidateObject(modelo, context, resultados, validateAllProperties: true);
        return (esValido, resultados);
    }

    /// <summary>
    /// Construye un ServiceProvider real con ASP.NET Core Identity + EF Core InMemory aislado por prueba
    /// y ejecuta IdentitySeeder.SeedAsync de forma 100 % asíncrona.
    /// </summary>
    public static async Task<ServiceProvider> CrearEntornoIdentityAsync(bool ejecutarSeeder = true)
    {
        var services = new ServiceCollection();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.Warning));
        services.AddDataProtection();

        var dbName = $"AerolineaIdentityTest_{Guid.NewGuid():N}";
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseInMemoryDatabase(dbName));

        services.AddIdentityCore<IdentityUser>(options =>
        {
            options.Password.RequireDigit = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequiredLength = 3;
            options.SignIn.RequireConfirmedAccount = false;
            options.User.RequireUniqueEmail = true;
        })
        .AddRoles<IdentityRole>()
        .AddEntityFrameworkStores<ApplicationDbContext>()
        .AddDefaultTokenProviders();

        var provider = services.BuildServiceProvider();

        if (ejecutarSeeder)
        {
            using var scope = provider.CreateScope();
            await IdentitySeeder.SeedAsync(scope.ServiceProvider);
        }

        return provider;
    }

    /// <summary>
    /// Obtiene la ruta raíz del repositorio (donde coexisten MoldeMVC_Core/ y database/).
    /// </summary>
    public static string ObtenerRaizRepositorio()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "MoldeMVC_Core")) &&
                Directory.Exists(Path.Combine(dir.FullName, "database")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("No se encontró la raíz del repositorio AerolineaVIP_Risco_Cruz.");
    }
}
