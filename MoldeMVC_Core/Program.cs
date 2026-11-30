using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Services;

var builder = WebApplication.CreateBuilder(args);

// ************* Conexión SQL Server (EXCLUSIVAMENTE ASP.NET Core Identity) *************
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();
// **************************************************************************************

// ************* Conexión MongoDB (TODAS las entidades operacionales) *******************
builder.Services.AddSingleton<MongoDbContext>();
builder.Services.AddScoped<ReglasNegocioService>();
// **************************************************************************************

builder.Services.AddControllersWithViews();

// ******************** Configurar ASP.NET Core Identity + Roles ************************
builder.Services.AddDefaultIdentity<IdentityUser>(options =>
{
    // Configuración académica compatible con el proyecto de referencia
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 3;

    options.SignIn.RequireConfirmedAccount = false;
    options.User.RequireUniqueEmail = true;
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<ApplicationDbContext>();
// **************************************************************************************

// ******************** MOD-13: Login Federado OAuth 2.0 (Google) ***********************
var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];

if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))
{
    builder.Services.AddAuthentication()
        .AddGoogle(options =>
        {
            options.ClientId = googleClientId;
            options.ClientSecret = googleClientSecret;
            options.CallbackPath = "/signin-google";
        });
}
// **************************************************************************************

// ******************** Políticas de Autorización por Rol *******************************
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("SoloSuperusuario", policy =>
        policy.RequireRole(IdentitySeeder.RolSuperusuario));

    options.AddPolicy("GestionAdministrativa", policy =>
        policy.RequireRole(IdentitySeeder.RolSuperusuario, IdentitySeeder.RolAdministrador));

    options.AddPolicy("OperacionCounter", policy =>
        policy.RequireRole(IdentitySeeder.RolSuperusuario, IdentitySeeder.RolAdministrador, IdentitySeeder.RolCounter));

    options.AddPolicy("AccesoPasajero", policy =>
        policy.RequireRole(IdentitySeeder.RolSuperusuario, IdentitySeeder.RolAdministrador, IdentitySeeder.RolCounter, IdentitySeeder.RolPasajero));
});
// **************************************************************************************

var app = builder.Build();

// ************** Migraciones y Seeding Asíncrono de Roles/Usuarios *********************
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        await context.Database.MigrateAsync();
        await IdentitySeeder.SeedAsync(services);
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Ocurrió un error al migrar o inicializar la base de datos de Identity.");
    }
}
// **************************************************************************************

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

await app.RunAsync();
