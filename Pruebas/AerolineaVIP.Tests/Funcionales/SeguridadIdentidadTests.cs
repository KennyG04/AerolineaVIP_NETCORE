using System.Reflection;
using AerolineaVIP.Tests.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Services;

namespace AerolineaVIP.Tests.Funcionales;

/// <summary>
/// Pruebas Funcionales y de Integración de Identidad, Autenticación y Seguridad (CP-001 a CP-005).
/// Ejecutan ASP.NET Core Identity real (UserManager, RoleManager, IdentitySeeder) con EF Core InMemory.
/// </summary>
public class SeguridadIdentidadTests
{
    private readonly ReglasNegocioService _reglas = new();

    [Fact]
    [Trait("Caso", "CP-001")]
    [Trait("Modulo", "MOD-01")]
    [Trait("Prioridad", "Critica")]
    public async Task CP_001_RegistroValidoDePasajeroYBloqueoDeRolesElevados()
    {
        await using var provider = await DatosPruebaOficiales.CrearEntornoIdentityAsync();
        using var scope = provider.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

        // 1. Bloqueo estricto en servidor contra auto-registro con roles elevados
        Assert.False(_reglas.ValidarRegistroPublicoRol(IdentitySeeder.RolSuperusuario).EsPermitido);
        Assert.False(_reglas.ValidarRegistroPublicoRol(IdentitySeeder.RolAdministrador).EsPermitido);
        Assert.False(_reglas.ValidarRegistroPublicoRol(IdentitySeeder.RolCounter).EsPermitido);
        Assert.True(_reglas.ValidarRegistroPublicoRol(IdentitySeeder.RolPasajero).EsPermitido);

        // 2. Registro público válido con rol Pasajero
        var nuevoPasajero = new IdentityUser
        {
            UserName = "cliente.vip01",
            Email = "cliente.vip01@aerolineavip.test",
            EmailConfirmed = true
        };

        var createResult = await userManager.CreateAsync(nuevoPasajero, "ClaveVip2026!");
        Assert.True(createResult.Succeeded);

        var roleResult = await userManager.AddToRoleAsync(nuevoPasajero, IdentitySeeder.RolPasajero);
        Assert.True(roleResult.Succeeded);

        var rolesAsignados = await userManager.GetRolesAsync(nuevoPasajero);
        Assert.Single(rolesAsignados);
        Assert.Contains(IdentitySeeder.RolPasajero, rolesAsignados);
    }

    [Fact]
    [Trait("Caso", "CP-002")]
    [Trait("Modulo", "MOD-01")]
    [Trait("Prioridad", "Critica")]
    public async Task CP_002_LoginValidoConUsuariosYRolsInicializadosPorCodigo()
    {
        await using var provider = await DatosPruebaOficiales.CrearEntornoIdentityAsync();
        using var scope = provider.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

        var cuentasEsperadas = new (string UserName, string Email, string Password, string Rol)[]
        {
            ("superadmin", "superadmin@aerolineavip.com", "Super123!", IdentitySeeder.RolSuperusuario),
            ("admin", "admin@aerolineavip.com", "Admin123!", IdentitySeeder.RolAdministrador),
            ("counter", "counter@aerolineavip.com", "Counter123!", IdentitySeeder.RolCounter),
            ("pasajero", "pasajero@aerolineavip.com", "Pasajero123!", IdentitySeeder.RolPasajero)
        };

        foreach (var cuenta in cuentasEsperadas)
        {
            var userByName = await userManager.FindByNameAsync(cuenta.UserName);
            var userByEmail = await userManager.FindByEmailAsync(cuenta.Email);

            Assert.NotNull(userByName);
            Assert.NotNull(userByEmail);
            Assert.Equal(userByName!.Id, userByEmail!.Id);
            Assert.True(await userManager.CheckPasswordAsync(userByName, cuenta.Password));
            Assert.True(await userManager.IsInRoleAsync(userByName, cuenta.Rol));
        }
    }

    [Fact]
    [Trait("Caso", "CP-003")]
    [Trait("Modulo", "MOD-01")]
    [Trait("Prioridad", "Critica")]
    public async Task CP_003_LoginConCredencialesIncorrectasDebeRechazarse()
    {
        await using var provider = await DatosPruebaOficiales.CrearEntornoIdentityAsync();
        using var scope = provider.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

        var usuario = await userManager.FindByNameAsync("pasajero");
        Assert.NotNull(usuario);

        bool claveErronea = await userManager.CheckPasswordAsync(usuario!, "ClaveIncorrecta999!");
        var usuarioInexistente = await userManager.FindByNameAsync("no_existe_vip");

        Assert.False(claveErronea);
        Assert.Null(usuarioInexistente);
    }

    [Fact]
    [Trait("Caso", "CP-004")]
    [Trait("Modulo", "MOD-01")]
    [Trait("Prioridad", "Critica")]
    public void CP_004_AccesoAdministrativoIndebidoDebeSerDenegadoPorPoliticas()
    {
        // 1. Verificar que los controladores administrativos exigen explícitamente GestionAdministrativa
        var controladoresAdmin = new[]
        {
            typeof(DashboardController),
            typeof(RolesController),
            typeof(AeronavesController),
            typeof(AeropuertosController),
            typeof(RutasController),
            typeof(VuelosController),
            typeof(ItinerariosController),
            typeof(ReportesController)
        };

        foreach (var ctrl in controladoresAdmin)
        {
            var authAttr = ctrl.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(authAttr);
            Assert.Equal("GestionAdministrativa", authAttr!.Policy);
        }

        // 2. Verificar que Pasajero y Counter NO cumplen la política GestionAdministrativa
        Assert.False(_reglas.ValidarAccesoPorRol(IdentitySeeder.RolPasajero, "GestionAdministrativa"));
        Assert.False(_reglas.ValidarAccesoPorRol(IdentitySeeder.RolCounter, "GestionAdministrativa"));
        Assert.True(_reglas.ValidarAccesoPorRol(IdentitySeeder.RolAdministrador, "GestionAdministrativa"));
        Assert.True(_reglas.ValidarAccesoPorRol(IdentitySeeder.RolSuperusuario, "GestionAdministrativa"));
    }

    [Fact]
    [Trait("Caso", "CP-005")]
    [Trait("Modulo", "MOD-01")]
    [Trait("Prioridad", "Alta")]
    public async Task CP_005_RecuperacionDeAccesoYRestablecimientoDeContrasena()
    {
        await using var provider = await DatosPruebaOficiales.CrearEntornoIdentityAsync();
        using var scope = provider.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

        var usuario = await userManager.FindByEmailAsync("pasajero@aerolineavip.com");
        Assert.NotNull(usuario);

        var token = await userManager.GeneratePasswordResetTokenAsync(usuario!);
        Assert.False(string.IsNullOrWhiteSpace(token));

        var resetResult = await userManager.ResetPasswordAsync(usuario!, token, "NuevaClaveVip2026!");
        Assert.True(resetResult.Succeeded);

        Assert.False(await userManager.CheckPasswordAsync(usuario!, "Pasajero123!"));
        Assert.True(await userManager.CheckPasswordAsync(usuario!, "NuevaClaveVip2026!"));
    }
}
