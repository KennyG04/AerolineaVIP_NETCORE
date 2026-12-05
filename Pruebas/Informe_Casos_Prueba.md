# Informe de Ejecución de Casos de Prueba — Aerolínea VIP

- **Proyecto:** Aerolínea VIP (`MoldeMVC_Core` — ASP.NET Core 9.0 MVC, SQL Server Identity + MongoDB)
- **Suite de Pruebas:** `Pruebas/AerolineaVIP.Tests/AerolineaVIP.Tests.csproj` (XUnit 2.9.3 + .NET 9)
- **Fecha de Ejecución:** 2026-12-05
- **Datos Oficiales Utilizados:** Flota Embraer Phenom 300E (`AV-01`, `AV-02`, `AV-03`, capacidad máxima estricta de 7 asientos `1D..4I`), aeropuertos `UIO`, `GYE`, `MEC`, `GPS`, frecuencias semanales (Quito–Guayaquil Mar/Jue/Sáb, Quito–Manta Lun/Mié/Vie, Quito–Galápagos Domingo 4 tramos con escala en Guayaquil) y pasajeros ficticios.

---

## 1. Pruebas Unitarias Conceptuales (`PU-01` a `PU-08`)

| ID | Requerimiento / Módulo | Escenario | Prioridad | Resultado Real Obtenido | Observaciones / Evidencia |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **PU-01** | MOD-03 / Regla 7 asientos | Rechazar ocupación superior a 7 asientos en un vuelo (`AV-01`) | Crítica | **Aprobado (Verde)** | `ValidarCapacidadYDisponibilidad` bloqueó al 8.º pasajero al estar ocupados los asientos 1..7. |
| **PU-02** | MOD-02 / Frecuencias | Rechazar fecha incompatible con el día de operación de la ruta | Crítica | **Aprobado (Verde)** | Rechazó UIO→GYE en lunes, UIO→MEC en martes y GYE→GPS en miércoles. |
| **PU-03** | MOD-02 / Itinerarios | Rechazar itinerario sin continuidad geográfica (destino N ≠ origen N+1) | Crítica | **Aprobado (Verde)** | `ValidarContinuidadItinerario` rechazó tramo 1 UIO→GYE seguido de tramo 2 MEC→UIO. |
| **PU-04** | MOD-03 / Mapa 7 asientos | Rechazar asignación a un número de asiento inválido (`0`, `-3`, `8`) | Crítica | **Aprobado (Verde)** | `ValidarNumeroAsiento` aceptó únicamente el rango 1..7 (`1D..4I`). |
| **PU-05** | MOD-05 / Máquina de estados | Rechazar transiciones de estado de reserva no permitidas | Crítica | **Aprobado (Verde)** | Rechazó `PENDIENTE→CONFIRMADA` sin pago, `CANCELADA→CONFIRMADA`, `EXPIRADA→PENDIENTE` y `CONFIRMADA→EXPIRADA`. |
| **PU-06** | MOD-06 / Pagos simulados | Pago rechazado no debe marcar compra ni reserva como pagada | Crítica | **Aprobado (Verde)** | `Compra` y `Reserva` permanecieron `PENDIENTE` sin emisión de comprobantes; intento registrado como `RECHAZADO`. |
| **PU-07** | MOD-01 / MOD-11 Roles | Acción fuera del rol asignado debe ser denegada | Crítica | **Aprobado (Verde)** | `Pasajero` y `Counter` denegados en `GestionAdministrativa`; `Administrador` denegado en `SoloSuperusuario`. |
| **PU-08** | Validación de modelos | Campos obligatorios ausentes fallan validación (`DataAnnotations` + `[ModelMetadataType]`) | Crítica | **Aprobado (Verde)** | `Aeropuerto`, `Pasajero` y `ModeloAeronave` con campos vacíos/inválidos rechazados vía clases parciales. |

---

## 2. Pruebas Funcionales y de Integración (`CP-001` a `CP-032`)

| ID | Requerimiento / Módulo | Escenario | Prioridad | Resultado Real Obtenido | Observaciones / Evidencia |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **CP-001** | MOD-01 Identidad | Registro público válido de pasajero y bloqueo en servidor de roles elevados | Crítica | **Aprobado (Verde)** | `UserManager` creó usuario con rol `Pasajero`; `Superusuario`, `Administrador` y `Counter` bloqueados en servidor. |
| **CP-002** | MOD-01 Identidad | Login válido con los 4 usuarios inicializados por código (`IdentitySeeder`) | Crítica | **Aprobado (Verde)** | Verificados `superadmin`, `admin`, `counter` y `pasajero` por nombre de usuario, correo, contraseña y rol. |
| **CP-003** | MOD-01 Identidad | Rechazo de inicio de sesión con contraseña incorrecta o usuario inexistente | Crítica | **Aprobado (Verde)** | `CheckPasswordAsync` devolvió `false` y `FindByNameAsync` devolvió `null`. |
| **CP-004** | MOD-01 / Seguridad | Acceso indebido a módulos administrativos denegado por políticas | Crítica | **Aprobado (Verde)** | Todos los controladores admin exigen `[Authorize(Policy = "GestionAdministrativa")]`; denegado a `Pasajero` y `Counter`. |
| **CP-005** | MOD-01 Identidad | Recuperación de acceso y restablecimiento de contraseña mediante token | Alta | **Aprobado (Verde)** | `GeneratePasswordResetTokenAsync` + `ResetPasswordAsync` actualizaron la clave e invalidaron la anterior. |
| **CP-006** | MOD-02 Rutas | Rechazo de programación en días de operación inválidos por ruta | Crítica | **Aprobado (Verde)** | Validados días permitidos/prohibidos para Quito–Guayaquil, Quito–Manta y Guayaquil–Galápagos. |
| **CP-007** | MOD-02 Búsqueda | Búsqueda de vuelos comercializables por origen, destino y fecha | Alta | **Aprobado (Verde)** | Filtró vuelos `CANCELADO` y devolvió únicamente vuelos activos coincidentes con capacidad 7. |
| **CP-008** | MOD-02 Galápagos | Validación de itinerario dominical a Galápagos con 4 tramos en orden (`UIO→GYE→GPS→GYE→UIO`) | Crítica | **Aprobado (Verde)** | Aprobó secuencia dominical correcta y rechazó orden alterado o día distinto a domingo. |
| **CP-009** | MOD-03 Flota | Límite estricto de 7 asientos en flota `AV-01..AV-03` y rechazo del 8.º asiento | Crítica | **Aprobado (Verde)** | Flota de 3 aeronaves de 7 asientos validada; rechazada aeronave de 8 asientos y 8.ª asignación en vuelo. |
| **CP-010** | MOD-03 Programación | Rechazo de conflicto horario de una misma aeronave en la misma fecha | Crítica | **Aprobado (Verde)** | `AV-02` bloqueada ante solapamiento `09:30-10:30` con `09:00-10:00`; permitida franja `14:00-15:00`. |
| **CP-011** | MOD-03 Flota | Rechazo de asignación de aeronave en estado `NO_DISPONIBLE` | Crítica | **Aprobado (Verde)** | `AV-03` marcada como `NO_DISPONIBLE` rechazada por `ValidarAeronaveElegible`. |
| **CP-012** | MOD-03 / MOD-05 | Rechazo de asiento ya ocupado/reservado y diferenciación de estados en mapa visual | Crítica | **Aprobado (Verde)** | Mapa diferenció `OCUPADO` (#1), `RESERVADO` (#2) y `DISPONIBLE` (#3); bloqueó reasignación de #1 y #2. |
| **CP-013** | MOD-05 Concurrencia | Solicitudes concurrentes del último asiento disponible (#7) solo permiten 1 reserva | Crítica | **Aprobado (Verde)** | 5 tareas paralelas con `EjecutarConBloqueoVueloAsync` compitieron por el 7.º asiento: 1 éxito, 4 rechazos, total 7. |
| **CP-014** | MOD-04 Pasajeros | Registro válido de pasajero y prevención de duplicación del mismo pasajero en un vuelo | Alta | **Aprobado (Verde)** | Modelo `Pasajero` validado con metadata; bloqueado segundo asiento para el mismo pasajero en el mismo vuelo. |
| **CP-015** | MOD-05 Reservas | Creación de reserva válida queda en estado `PENDIENTE` hasta registrar pago aprobado | Crítica | **Aprobado (Verde)** | Reserva creada con retención de 48 h, asiento `2I` en estado `RESERVADO`, `PermiteCheckIn = false`. |
| **CP-016** | MOD-05 Cancelación | Cancelación de reserva libera asiento, reversa pago y emite `NOTA_CREDITO` académica | Alta | **Aprobado (Verde)** | Asiento #4 volvió a `DISPONIBLE`, compra pasó a `ANULADA`, pago a `REVERSADO` y se emitió `NC-ACAD-000003`. |
| **CP-017** | MOD-06 Compras/Pagos | Compra con pago simulado `APROBADO` confirma reserva y emite comprobantes | Crítica | **Aprobado (Verde)** | Reserva pasó a `CONFIRMADA`, compra a `PAGADA` ($1100 USD), últimos 4 dígitos `4242`, emitidos `CONFIRMACION` y `FACTURA`. |
| **CP-018** | MOD-06 Compras/Pagos | Pago simulado `RECHAZADO` o `PENDIENTE` mantiene reserva sin confirmar | Crítica | **Aprobado (Verde)** | Ambos estados dejaron `Compra` y `Reserva` en `PENDIENTE`, 0 comprobantes emitidos y 2 intentos registrados. |
| **CP-019** | MOD-05 Historial | Consulta de historial de reservas filtrada estrictamente por titularidad (`UsuarioId`) | Media | **Aprobado (Verde)** | El usuario titular visualizó solo sus 2 reservas sin acceso a registros de otro usuario. |
| **CP-020** | MOD-08 Comprobantes | Emisión y consulta de comprobantes con `DatosEmisor` y leyenda académica | Alta | **Aprobado (Verde)** | Comprobantes `CNF-000001` y `ACAD-000002` en estado `EMITIDO` con leyenda simulada no tributaria. |
| **CP-021** | MOD-07 Check-in | Denegación de check-in no autorizado, sin pago, fuera de ventana temporal o duplicado | Crítica | **Aprobado (Verde)** | Se bloquearon los 5 casos: usuario ajeno, reserva `PENDIENTE`, 72 h antes, 30 min antes y check-in ya completado. |
| **CP-022** | MOD-07 Check-in | Check-in válido dentro de la ventana temporal habilitada (`48h` a `1h` antes) | Alta | **Aprobado (Verde)** | Aprobada elegibilidad 21 h antes del vuelo y registrado check-in `COMPLETADO` para asiento `2D`. |
| **CP-023** | MOD-09 Counter | Personal Counter accede a operaciones permitidas sin privilegios administrativos | Alta | **Aprobado (Verde)** | `CounterController` protegido con `OperacionCounter`; rol `Counter` sin acceso a `GestionAdministrativa`. |
| **CP-024** | MOD-11 Roles | CRUD de roles en `RolesController` impide eliminar rol con usuarios activos | Alta | **Aprobado (Verde)** | Creó rol `Supervisor`, bloqueó borrado con usuario asignado y permitió borrado tras revocar la asignación. |
| **CP-025** | MOD-12 / Reportes | Cálculo real de indicadores de ocupación (sobre 7 asientos) e ingresos confirmados | Alta | **Aprobado (Verde)** | Capacidad 14, ocupados 4 (28,6 %), ingresos confirmados `$1350,00`, excluyendo asignaciones canceladas. |
| **CP-026** | MOD-10 Integridad BD | Integridad referencial impide eliminar entidades/roles con dependencias activas | Crítica | **Aprobado (Verde)** | Bloqueado borrado de rol `Administrador` y verificadas guardias en los 6 controladores CRUD MongoDB. |
| **CP-027** | Validación Servidor | Validación en servidor rechaza datos manipulados o fuera de rango | Crítica | **Aprobado (Verde)** | Rechazados IATA > 3 letras, tarifa negativa, asiento 8, moneda inválida y manipulación de rol `Administrador`. |
| **CP-028** | MOD-06 Idempotencia | Solicitudes repetidas/concurrentes de pago no duplican cobro ni comprobantes | Crítica | **Aprobado (Verde)** | 4 peticiones simultáneas con igual clave de idempotencia generaron 1 solo pago `APROBADO` y 2 comprobantes. |
| **CP-029** | MOD-13 OAuth 2.0 | Configuración de login federado Google OAuth 2.0 y asignación automática de rol `Pasajero` | Media | **Aprobado (Verde)** | Verificados `appsettings.json`, `.AddGoogle(...)` en `Program.cs` y asignación `RolPasajero` en `ExternalLogin`. |
| **CP-030** | RT-09 Asincronía | Cumplimiento estricto 100 % `async/await` sin llamadas bloqueantes `.Result` o `.Wait()` | Media | **Aprobado (Verde)** | Auditoría estática de `Controllers/`, `Services/`, `Data/` y `Program.cs`: 0 coincidencias bloqueantes. |
| **CP-031** | Respaldo y Recuperación | Verificación de scripts SQL/MongoDB en `database/` y recuperación round-trip BSON | Crítica | **Aprobado (Verde)** | Validados los 3 scripts en `database/` (`AV-01..AV-03`, `AspNetUsers`, `AerolineaVIP_MongoBD`) y deserialización BSON intacta. |
| **CP-032** | Reglas Arquitectura | Cero clases `*ViewModel` y uso consistente de clases parciales con `[ModelMetadataType]` | Media | **Aprobado (Verde)** | Reflexión sobre `MoldeMVC_Core`: 0 `*ViewModel` y 13 entidades de dominio decoradas con `[ModelMetadataType]`. |

---

## 3. Resumen de Ejecución Real (`dotnet test --verbosity normal`)

- **Comando ejecutado:** `dotnet test Pruebas/AerolineaVIP.Tests/AerolineaVIP.Tests.csproj --no-build --verbosity normal`
- **Compilación previa:** `0 Errores`, `0 Advertencias`
- **Pruebas totales:** `40` (`8` Unitarias `PU-01..PU-08` + `32` Funcionales/Integración `CP-001..CP-032`)
- **Aprobadas (Verde):** `40` (incluye el **100 % de los casos de prioridad Crítica**)
- **Fallidas (Rojo):** `0`
- **Omitidas:** `0`
- **Duración total:** `14,9938 segundos` (compilación + ejecución de serie: `18,51 segundos`)
