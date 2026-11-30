using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoldeMVC_Core.Data;

namespace MoldeMVC_Core.Controllers;

/// <summary>
/// MOD-11: Gestión de Roles y Asignación/Revocación de Roles a Usuarios (ASP.NET Core Identity - SQL Server).
/// Accesible únicamente para Superusuario y Administrador.
/// </summary>
[Authorize(Policy = "GestionAdministrativa")]
public class RolesController : Controller
{
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly UserManager<IdentityUser> _userManager;

    public RolesController(RoleManager<IdentityRole> roleManager, UserManager<IdentityUser> userManager)
    {
        _roleManager = roleManager;
        _userManager = userManager;
    }

    // GET: Roles
    public async Task<IActionResult> Index()
    {
        var roles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
        var conteoUsuarios = new Dictionary<string, int>();

        foreach (var role in roles)
        {
            var usuarios = await _userManager.GetUsersInRoleAsync(role.Name ?? string.Empty);
            conteoUsuarios[role.Id] = usuarios.Count;
        }

        ViewBag.ConteoUsuarios = conteoUsuarios;
        return View(roles);
    }

    // GET: Roles/Details/id
    public async Task<IActionResult> Details(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var role = await _roleManager.FindByIdAsync(id);
        if (role == null) return NotFound();

        var usuarios = await _userManager.GetUsersInRoleAsync(role.Name ?? string.Empty);
        ViewBag.UsuariosEnRol = usuarios;
        return View(role);
    }

    // GET: Roles/Create
    public IActionResult Create()
    {
        return View(new IdentityRole());
    }

    // POST: Roles/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Name")] IdentityRole role)
    {
        var nombre = (role.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(nombre))
        {
            ModelState.AddModelError("Name", "El nombre del rol es obligatorio.");
            return View(role);
        }

        if (await _roleManager.RoleExistsAsync(nombre))
        {
            ModelState.AddModelError("Name", $"Ya existe un rol registrado con el nombre '{nombre}'.");
            return View(role);
        }

        var result = await _roleManager.CreateAsync(new IdentityRole(nombre));
        if (result.Succeeded)
        {
            TempData["Success"] = $"Rol '{nombre}' creado correctamente.";
            return RedirectToAction(nameof(Index));
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }

        return View(role);
    }

    // GET: Roles/Edit/id
    public async Task<IActionResult> Edit(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var role = await _roleManager.FindByIdAsync(id);
        if (role == null) return NotFound();

        if (string.Equals(role.Name, IdentitySeeder.RolSuperusuario, StringComparison.OrdinalIgnoreCase)
            && !User.IsInRole(IdentitySeeder.RolSuperusuario))
        {
            TempData["Error"] = "Solo un Superusuario puede editar el rol Superusuario.";
            return RedirectToAction(nameof(Index));
        }

        return View(role);
    }

    // POST: Roles/Edit/id
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, [Bind("Id,Name")] IdentityRole roleInput)
    {
        if (id != roleInput.Id) return NotFound();

        var existing = await _roleManager.FindByIdAsync(id);
        if (existing == null) return NotFound();

        if (IdentitySeeder.RolesSistema.Contains(existing.Name, StringComparer.OrdinalIgnoreCase))
        {
            ModelState.AddModelError("Name", $"El rol base del sistema '{existing.Name}' no puede renombrarse para mantener las políticas de autorización.");
            return View(existing);
        }

        var nuevoNombre = (roleInput.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(nuevoNombre))
        {
            ModelState.AddModelError("Name", "El nombre del rol es obligatorio.");
            return View(roleInput);
        }

        var duplicado = await _roleManager.FindByNameAsync(nuevoNombre);
        if (duplicado != null && duplicado.Id != existing.Id)
        {
            ModelState.AddModelError("Name", $"Ya existe otro rol con el nombre '{nuevoNombre}'.");
            return View(roleInput);
        }

        existing.Name = nuevoNombre;
        var result = await _roleManager.UpdateAsync(existing);
        if (result.Succeeded)
        {
            TempData["Success"] = $"Rol actualizado a '{nuevoNombre}' correctamente.";
            return RedirectToAction(nameof(Index));
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }

        return View(existing);
    }

    // GET: Roles/Delete/id
    public async Task<IActionResult> Delete(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var role = await _roleManager.FindByIdAsync(id);
        if (role == null) return NotFound();

        var usuarios = await _userManager.GetUsersInRoleAsync(role.Name ?? string.Empty);
        ViewBag.UsuariosEnRol = usuarios;
        ViewBag.EsRolSistema = IdentitySeeder.RolesSistema.Contains(role.Name, StringComparer.OrdinalIgnoreCase);

        return View(role);
    }

    // POST: Roles/Delete/id
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var role = await _roleManager.FindByIdAsync(id);
        if (role == null) return NotFound();

        if (IdentitySeeder.RolesSistema.Contains(role.Name, StringComparer.OrdinalIgnoreCase))
        {
            TempData["Error"] = $"El rol obligatorio '{role.Name}' no puede eliminarse del sistema.";
            return RedirectToAction(nameof(Index));
        }

        var usuariosActivos = await _userManager.GetUsersInRoleAsync(role.Name ?? string.Empty);
        if (usuariosActivos.Count > 0)
        {
            TempData["Error"] = $"No se puede eliminar el rol '{role.Name}' porque tiene {usuariosActivos.Count} usuario(s) activo(s) asignado(s). Revoque los roles primero.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _roleManager.DeleteAsync(role);
        if (result.Succeeded)
        {
            TempData["Success"] = $"Rol '{role.Name}' eliminado correctamente.";
        }
        else
        {
            TempData["Error"] = string.Join("; ", result.Errors.Select(e => e.Description));
        }

        return RedirectToAction(nameof(Index));
    }

    // GET: Roles/Usuarios
    public async Task<IActionResult> Usuarios(string? buscar)
    {
        var query = _userManager.Users.AsQueryable();
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var term = buscar.Trim();
            query = query.Where(u =>
                (u.UserName != null && u.UserName.Contains(term)) ||
                (u.Email != null && u.Email.Contains(term)));
        }

        var usuarios = await query.OrderBy(u => u.UserName).ToListAsync();
        var rolesPorUsuario = new Dictionary<string, IList<string>>();

        foreach (var usuario in usuarios)
        {
            rolesPorUsuario[usuario.Id] = await _userManager.GetRolesAsync(usuario);
        }

        ViewBag.RolesPorUsuario = rolesPorUsuario;
        ViewBag.Buscar = buscar;
        return View(usuarios);
    }

    // GET: Roles/AsignarRoles/userId
    public async Task<IActionResult> AsignarRoles(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();

        var usuario = await _userManager.FindByIdAsync(id);
        if (usuario == null) return NotFound();

        var rolesUsuario = await _userManager.GetRolesAsync(usuario);
        if (rolesUsuario.Contains(IdentitySeeder.RolSuperusuario) && !User.IsInRole(IdentitySeeder.RolSuperusuario))
        {
            TempData["Error"] = "Solo un Superusuario puede modificar los roles de otro Superusuario.";
            return RedirectToAction(nameof(Usuarios));
        }

        var todosLosRoles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
        if (!User.IsInRole(IdentitySeeder.RolSuperusuario))
        {
            todosLosRoles = todosLosRoles
                .Where(r => !string.Equals(r.Name, IdentitySeeder.RolSuperusuario, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        ViewBag.TodosLosRoles = todosLosRoles;
        ViewBag.RolesUsuario = rolesUsuario.ToList();
        return View(usuario);
    }

    // POST: Roles/AsignarRoles/userId
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AsignarRoles(string id, List<string>? rolesSeleccionados)
    {
        var usuario = await _userManager.FindByIdAsync(id);
        if (usuario == null) return NotFound();

        rolesSeleccionados ??= new List<string>();
        var rolesActuales = await _userManager.GetRolesAsync(usuario);

        if ((rolesActuales.Contains(IdentitySeeder.RolSuperusuario) || rolesSeleccionados.Contains(IdentitySeeder.RolSuperusuario))
            && !User.IsInRole(IdentitySeeder.RolSuperusuario))
        {
            TempData["Error"] = "No tiene permisos para asignar o revocar el rol Superusuario.";
            return RedirectToAction(nameof(Usuarios));
        }

        // Proteger que nunca se quede el sistema sin al menos un Superusuario
        if (rolesActuales.Contains(IdentitySeeder.RolSuperusuario) && !rolesSeleccionados.Contains(IdentitySeeder.RolSuperusuario))
        {
            var superusuarios = await _userManager.GetUsersInRoleAsync(IdentitySeeder.RolSuperusuario);
            if (superusuarios.Count <= 1)
            {
                TempData["Error"] = "No se puede revocar el rol Superusuario al último Superusuario activo del sistema.";
                return RedirectToAction(nameof(AsignarRoles), new { id });
            }
        }

        var rolesAgregar = rolesSeleccionados.Except(rolesActuales).ToList();
        var rolesRevocar = rolesActuales.Except(rolesSeleccionados).ToList();

        if (rolesAgregar.Count > 0)
        {
            await _userManager.AddToRolesAsync(usuario, rolesAgregar);
        }

        if (rolesRevocar.Count > 0)
        {
            await _userManager.RemoveFromRolesAsync(usuario, rolesRevocar);
        }

        TempData["Success"] = $"Roles actualizados correctamente para el usuario '{usuario.UserName}'.";
        return RedirectToAction(nameof(Usuarios));
    }

    // GET: Roles/CrearUsuario
    public async Task<IActionResult> CrearUsuario()
    {
        var roles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
        if (!User.IsInRole(IdentitySeeder.RolSuperusuario))
        {
            roles = roles.Where(r => r.Name != IdentitySeeder.RolSuperusuario).ToList();
        }
        ViewBag.RolesDisponibles = roles;
        return View(new IdentityUser());
    }

    // POST: Roles/CrearUsuario
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearUsuario(string userName, string email, string password, string rolAsignado)
    {
        var roles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
        if (!User.IsInRole(IdentitySeeder.RolSuperusuario))
        {
            roles = roles.Where(r => r.Name != IdentitySeeder.RolSuperusuario).ToList();
        }
        ViewBag.RolesDisponibles = roles;

        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            ModelState.AddModelError(string.Empty, "Usuario, correo electrónico y contraseña son obligatorio.");
            return View(new IdentityUser { UserName = userName, Email = email });
        }

        if (string.Equals(rolAsignado, IdentitySeeder.RolSuperusuario, StringComparison.OrdinalIgnoreCase)
            && !User.IsInRole(IdentitySeeder.RolSuperusuario))
        {
            ModelState.AddModelError(string.Empty, "Solo un Superusuario puede crear cuentas con rol Superusuario.");
            return View(new IdentityUser { UserName = userName, Email = email });
        }

        var nuevoUsuario = new IdentityUser
        {
            UserName = userName.Trim(),
            Email = email.Trim(),
            EmailConfirmed = true
        };

        var result = await _userManager.CreateAsync(nuevoUsuario, password);
        if (result.Succeeded)
        {
            if (!string.IsNullOrWhiteSpace(rolAsignado) && await _roleManager.RoleExistsAsync(rolAsignado))
            {
                await _userManager.AddToRoleAsync(nuevoUsuario, rolAsignado);
            }

            TempData["Success"] = $"Usuario '{nuevoUsuario.UserName}' creado con rol '{rolAsignado}'.";
            return RedirectToAction(nameof(Usuarios));
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }

        return View(nuevoUsuario);
    }
}
