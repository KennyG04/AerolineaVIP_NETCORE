using Microsoft.AspNetCore.Identity;

namespace MoldeMVC_Core.Data;

/// <summary>
/// Inicializa de forma 100 % asíncrona los roles base del sistema y los usuarios por defecto
/// en SQL Server (ASP.NET Core Identity) al arrancar la aplicación.
/// </summary>
public static class IdentitySeeder
{
    public const string RolSuperusuario = "Superusuario";
    public const string RolAdministrador = "Administrador";
    public const string RolCounter = "Counter";
    public const string RolPasajero = "Pasajero";

    public static readonly string[] RolesSistema =
    {
        RolSuperusuario,
        RolAdministrador,
        RolCounter,
        RolPasajero
    };

    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = serviceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("IdentitySeeder");

        // 1. Crear roles obligatorios
        foreach (var roleName in RolesSistema)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var roleResult = await roleManager.CreateAsync(new IdentityRole(roleName));
                if (!roleResult.Succeeded)
                {
                    logger.LogWarning("No se pudo crear el rol {Role}: {Errors}",
                        roleName, string.Join(", ", roleResult.Errors.Select(e => e.Description)));
                }
            }
        }

        // 2. Crear usuarios base por código (1 Superusuario, 1 Administrador, 1 Counter, 1 Pasajero)
        await EnsureUserAsync(
            userManager, logger,
            userName: "superadmin",
            email: "superadmin@aerolineavip.com",
            password: "Super123!",
            role: RolSuperusuario,
            fixedId: null);

        await EnsureUserAsync(
            userManager, logger,
            userName: "admin",
            email: "admin@aerolineavip.com",
            password: "Admin123!",
            role: RolAdministrador,
            fixedId: null);

        await EnsureUserAsync(
            userManager, logger,
            userName: "counter",
            email: "counter@aerolineavip.com",
            password: "Counter123!",
            role: RolCounter,
            fixedId: null);

        // El Id fijo coincide con las reservas precargadas en AerolineaVIP_MongoBD (RV00000001, RV00000006, RV00000011)
        await EnsureUserAsync(
            userManager, logger,
            userName: "pasajero",
            email: "pasajero@aerolineavip.com",
            password: "Pasajero123!",
            role: RolPasajero,
            fixedId: "7c1e4a20-0001-4b6e-9a01-000000000001");
    }

    private static async Task EnsureUserAsync(
        UserManager<IdentityUser> userManager,
        ILogger logger,
        string userName,
        string email,
        string password,
        string role,
        string? fixedId)
    {
        var user = await userManager.FindByNameAsync(userName)
            ?? await userManager.FindByEmailAsync(email);

        if (user == null)
        {
            user = new IdentityUser
            {
                UserName = userName,
                Email = email,
                EmailConfirmed = true
            };

            if (!string.IsNullOrWhiteSpace(fixedId))
            {
                user.Id = fixedId;
            }

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                logger.LogWarning("No se pudo crear el usuario {User}: {Errors}",
                    userName, string.Join(", ", createResult.Errors.Select(e => e.Description)));
                return;
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }
    }
}
