# IdentityService

## Overview

ASP.NET Core 8 identity/auth service combining:
- **ASP.NET Core Identity** for the user/role store (`ApplicationUser`, `ApplicationRole`)
- **IdentityServer4** (`IdentityServer4.AspNetIdentity 4.1.2` — legacy IdentityServer4, **not** Duende) for OAuth/OIDC, in-memory client/scope config in `Config.cs`
- A custom policy-based **permission system** layered on top of both

It serves two audiences: JSON API clients under `/v0/*` (JWT bearer) and browser-based OIDC flows via the `Quickstart/` MVC scaffolding (cookie auth, cookie name `identityserver_cookie`).

This project is a fork of the older, still-present `Identity2/` project (same folder layout, same package versions). `IdentityService` is the actively-developed one — it's ahead on the Commerce→Xtranet decoupling / per-tenant-role refactor described in `XTRANET_IDENTITY_SETUP_PLAN.md`, but that refactor is only partially done (see [In-flight tenancy refactor](#in-flight-tenancy-refactor) below). Don't assume `Identity2`'s state applies here or vice versa.

## Directory layout

| Folder | Purpose |
|---|---|
| `Controllers/` (+ `Dto/<Feature>/`) | `/v0` API controllers; DTOs grouped by feature |
| `Services/` (+ `Interfaces/`) | Business logic layer |
| `Repositories/` (+ `Interfaces/`) | Thin EF Core / `UserManager`/`RoleManager` wrappers |
| `Models/` (+ `Entities/`) | EF entities live in `Entities/`; loose config/resource classes live directly in `Models/` |
| `Infrastructure/Repository/` | `ApplicationDbContext`, EF migrations, `PermissionSeeder` |
| `Authorization/` | Permission/policy constants and the authorization handler |
| `Infrastructure/Auth/` | `UnifiedPermissionRequirement`, `LocalPermissionHandler` |
| `Quickstart/` | IdentityServer4 UI scaffolding (MVC) — separate app surface from `Controllers/` |
| `Templates/` | Email HTML templates |
| `Views/` | Razor views for `Quickstart/` controllers |
| `IdentityLogic/` | **Not live code** — see [IdentityLogic folder](#identitylogic-folder-dead-code) |

## Naming conventions

- **Namespaces** mirror folder paths 1:1, rooted at `IdentityService.*` (e.g. `IdentityService.Repositories.Interfaces`, `IdentityService.Models.Entities`). The `Quickstart/` scaffolding keeps the upstream IdentityServer4 template's own `IdentityServerHost.Quickstart.UI` namespace — that's expected, not a violation.
- **Controllers**: `Controllers/{Name}Controller.cs`, `[Route("v0/[controller]")]`, `[ApiController]`.
  - ⚠️ Name collisions across areas exist: `Controllers/RoleController.cs` (API) vs `Quickstart/Role/RoleController.cs` (MVC) share a class name in different namespaces, as do `Controllers/AuthController.cs` (API) vs `Quickstart/Account/AccountController.cs` (MVC login UI). Don't assume a controller name uniquely identifies one file.
- **DTOs**: `Controllers/Dto/<Feature>/`, suffixed `*Request` / `*Response` / `*Dto`.
- **Interfaces**: one per file under an `Interfaces/` subfolder, `I`-prefixed; implementation sits one level up (`Services/Interfaces/IUserService.cs` → `Services/UserService.cs`). Async methods are always suffixed `Async`.
- **Entities**: `Models/Entities/*.cs`, PascalCase. String GUID PKs default inline: `public string Id { get; set; } = Guid.NewGuid().ToString();`. Constraints via DataAnnotations (`[Required]`, `[Key]`, `[ForeignKey]`).
- **Repositories**: `Repositories/Interfaces/I{Entity}Repository.cs` + `Repositories/{Entity}Repository.cs`. No generic base repository — each is a thin wrapper directly over `_context.Set<T>()` or `UserManager`/`RoleManager`. Example:

  ```csharp
  public class TenantRepository : ITenantRepository
  {
      private readonly ApplicationDbContext _context;

      public TenantRepository(ApplicationDbContext context)
      {
          _context = context ?? throw new ArgumentNullException(nameof(context));
      }
      // ...
  }
  ```

- **Options classes**: `<X>Options` bound via `services.Configure<T>(Configuration.GetSection(X.SectionName))` + `IOptions<T>` injection; nested sub-option classes co-located in the same file (e.g. `AdminClientOptions` inside `IdentityOptions.cs`).
- **Constants classes**: static, suffixed `Constants`. Members are `PascalCase`, named `<Area><Action>`:

  ```csharp
  // Authorization/PermissionConstants.cs
  public const string AdaptersConfigure = "permissions.adapters.configure";

  // Authorization/PolicyConstants.cs
  public const string CanConfigureAdapters = "CanConfigureAdapters";
  ```

- **Permission keys**: dotted lowercase string `"permissions.{area}.{action}"` (multi-word areas use snake_case, e.g. `permissions.new_orders.create`). Policy names follow `Can{Verb}{Area}`.
- **Private fields**: `_camelCase readonly`, constructor-injected with `?? throw new ArgumentNullException(nameof(x))` — this pattern is used everywhere, including in new code (`TenantRepository`, `UserTenantRoleRepository`).
- **EF Migrations**: timestamp-prefixed `yyyyMMddHHmmss_PascalCaseDescription`, paired `.cs`/`.Designer.cs`.
- **`Commerce*` prefix** (`CommerceClaims`, `CommerceScopes`, `CommerceApiResources`, `CommerceIdentityResources`, and Commerce-domain permission areas in `Permissions.cs` like `OrderManagement`/`Suppliers`/`Adapters`) is inherited legacy naming. `XTRANET_IDENTITY_SETUP_PLAN.md` explicitly flags these for a future rename to `Xtranet*`/`App*`. **Do not extend this prefix to new code.**

## Common patterns

- **DI**: all registrations centralized in `Startup.ConfigureServices` via explicit `services.AddScoped<IX, X>()` (mostly Scoped; `EmailService` is Singleton), grouped into ~16 numbered comment-block sections by domain area. No assembly scanning — new services/repos, and any new permission's policy, must be registered here manually.
- **Repository pattern**: thin wrappers over `UserManager<ApplicationUser>` / `RoleManager<ApplicationRole>` / EF `DbContext`, one repo per aggregate.
- **Service layer**: controllers → services → repositories, never controller → `DbContext` directly. Mapping between entities and DTOs is manual (no AutoMapper anywhere in the live app).
- **Validation**: DataAnnotations on entities/DTOs. No FluentValidation in the live app — it only appears inside the dead `IdentityLogic/` prototype; don't treat it as project convention.
- **Exception handling**: constructor null-guards + `try/catch` per controller action, logged via Serilog. No global exception-handling middleware. No enforced response envelope — controllers return ad hoc DTOs (`LoginResponse`, `ErrorResponse`, `CommonResponse`) per endpoint rather than a single wrapper type.
- **Logging**: Serilog throughout, structured placeholders (`LogInformation("Retrieved {Count} permissions", count)`), sinks to Application Insights/Seq, bootstrap logger configured in `Program.cs`.
- **Auth**: dual scheme — Cookie (`identityserver_cookie`, default) + JWT Bearer, selected dynamically via `AddPolicyScheme("Bearer", ...)` inspecting the `Authorization` header. `AddIdentityServer().AddAspNetIdentity<ApplicationUser>()` currently uses `AddDeveloperSigningCredential()` — flagged in the setup plan as a pre-prod TODO, not production signing.
- **Permission/policy pattern**: `UnifiedPermissionRequirement` + `PermissionAuthorizationHandler`/`LocalPermissionHandler`, one `AddPolicy` per permission constant, all declared inline in `Startup.ConfigureServices`.
- **Adding a new permission**: add it to the `Permissions.cs` catalog → `PermissionSeeder` auto-syncs it into the DB at boot → register the matching policy in `Startup.cs` → assign it to roles via `RoleController` / `POST /v0/rolepermissions/assign`.
- **Routing/versioning**: convention-based `v0/[controller]`, no formal API-versioning package.
- **Caching**: `IMemoryCache` for per-user permission caching in `PermissionService` (~15 min duration).

## Tech stack

.NET 8 · `IdentityServer4.AspNetIdentity` 4.1.2 (not Duende) · ASP.NET Core Identity + Identity.UI 8.0.8 · EF Core 8.0.8 + SQL Server · JwtBearer 8.0.8 · Azure Communication Email · Azure Key Vault config · Serilog (+ Seq / App Insights sinks). No AutoMapper, no FluentValidation in the live app, no MediatR wired in. (Identical package set to `Identity2.csproj`.)

## In-flight tenancy refactor

As of **2026-07-14**, a per-tenant role model is being built to replace the global-role model (`AspNetUserRoles`). State precisely, since this is easy to overstate:

**Done:**
- `Models/Entities/Tenant.cs` (`TenantType` enum: `Supplier`/`OTA`/`Internal`) and `Models/Entities/UserTenantRole.cs` (doc comment states it replaces `AspNetUserRoles`; `TenantId` nullable = global role)
- `ITenantRepository`/`TenantRepository`, `IUserTenantRoleRepository`/`UserTenantRoleRepository`
- `ApplicationDbContext` updated: `DbSet<Tenant>`, `DbSet<UserTenantRole>`, filtered unique indexes enforcing one role per (user, tenant) and one global role per user
- Both repositories registered in `Startup.cs` DI

**Not done yet** — no consumer has been switched over (verified: zero references to `IUserTenantRoleRepository` outside its own repo file). These all still use the legacy path and should **not** be copied as a pattern for new code:
- `PermissionService`, `AuthController`, `AuthenticationTokenService` — still call `UserManager.GetRolesAsync(user)`
- `UserService`, `UserContextProvider`, `PermissionController` — still read/write the `ValidTenants` JSON claim instead of `UserTenantRole` rows

**No EF migration exists yet** for the `Tenants`/`UserTenantRoles` tables — the DbContext model and the actual DB schema are currently out of sync. `dotnet ef migrations add` is a pending next step.

Still pending per the setup plan: `SystemRole` enum on `ApplicationUser`, seed data rewrite (single `GlobalAdmin`), Commerce→Xtranet renames. See `XTRANET_IDENTITY_SETUP_PLAN.md` and `identitiy-file-change-manifest.md` for full sequencing.

## `IdentityLogic/` folder (dead code)

`IdentityLogic/` is a Clean Architecture / CQRS prototype (Commands, Queries, Handlers, FluentValidation validators, a `Result.cs` wrapper) generated per its own `Instructions/README.md` as an exploratory rewrite target ("do not modify existing code"). It is **not referenced anywhere** — no `AddMediatR`, no calls into it from `Program.cs` or `Startup.cs`. It compiles as part of the project but has no runtime entry point. Its conventions (MediatR commands, FluentValidation, `Result` wrapper) are **not** this project's actual conventions — don't follow them when writing new code elsewhere in the service.
