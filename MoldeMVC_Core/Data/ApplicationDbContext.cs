using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MoldeMVC_Core.Data;

/// <summary>
/// Contexto de Entity Framework Core conectado exclusivamente a SQL Server (AerolineaCore_Identity)
/// para la gestión de ASP.NET Core Identity (usuarios, roles, claims y logins externos).
/// Ninguna entidad operacional de Aerolínea VIP se almacena en este contexto.
/// </summary>
public class ApplicationDbContext : IdentityDbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }
}
