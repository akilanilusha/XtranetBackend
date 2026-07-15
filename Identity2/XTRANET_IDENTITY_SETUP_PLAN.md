# Repurpose Identity2 as the Identity Service for Xtranet

## Context

`Identity2` (d:\extranet\project\XtranetBackend\Identity2) is an ASP.NET Core 8 + IdentityServer4 identity microservice currently wired end-to-end to an existing "Commerce" application: IdentityServer clients/scopes/resources (`Config.cs`), claim types (`CommerceClaims`), a 19-area Commerce-domain permission catalog (`Permissions.cs`), 6 hardcoded demo users + 5 hardcoded roles (`SeedData.cs`), and a tenant lookup that calls out over HTTP to the old Commerce app. The new project, **Xtranet, has no relationship to Commerce** — this is a full decouple, not a rebrand.

Beyond decoupling, the user wants the tenancy/role model rebuilt to match a specific schema:

```
users:            user_id (PK), system_role, email_address, password_hash, created_at
tenants:          tenant_id (PK), tenant_type (Supplier/OTA/Internal), tenant_name, created_at
user_tenant_roles: role_id (PK), user_id (FK), tenant_id (FK), role_name, assigned_at
```

Confirmed design decisions (from user's answers — do not re-litigate):
1. **Role catalog stays on `ApplicationRole`** — tenant-local roles (General Manager, Front Desk, Accountant) become `ApplicationRole` rows with permission claims, same mechanism as today (`Permissions.cs` → role claims → `RolePermissionsController`). Only the *assignment* changes: a role is attached per `(user, tenant)` pair, not globally.
2. **`user_tenant_roles` fully replaces** ASP.NET Identity's built-in global role assignment (`AspNetUserRoles` / `UserManager.AddToRoleAsync`/`GetRolesAsync` are no longer used for authorization).
3. **`system_role`** (`Platform_Admin`, `Accomm_Owner`, `Activity_Owner`, `Business_Staff`) is a **coarse flag only** on `ApplicationUser` — used for structural/high-level gating (e.g. who can create a tenant of a given type), not a source of fine-grained permissions. Fine-grained permissions always come from the role assigned per-tenant via `user_tenant_roles`.
4. **Roles and hierarchy are created through the backend, not hardcoded.** On a fresh system, seed **exactly one** default user at `HierarchyLevel = 0` (global/cross-tenant, same level the system used for `OneTripAdmin`), holding **exactly one** seeded role with full bootstrap permissions. That single user (`GlobalAdmin`) then: creates every other role via `RoleController` (each with its own `HierarchyLevel` + permission set assigned through `POST /v0/rolepermissions/assign`); creates every other user account, assigning **one role per tenant** per user (hierarchy is inherited from the assigned role — never stored separately on the user). This replaces the old 5-role/6-user hardcoded seed entirely — not just a trim.
5. **Account creation uses an invite flow, not admin-set passwords** — and this already exists in the codebase (`Services/UserService.cs CreateAsync` + `IUrlTokenService` + `WelcomeSetPasswordTemplate.html` + `UrlTokenController`): creating a user sends an email the invitee uses to set their own password. Reuse this as-is (see B2.6) — don't build a new mechanism.

This is a **larger refactor than a rename**: every place in the codebase that currently resolves "what roles does this user have" via ASP.NET Identity's global role assignment must be rewritten to resolve "what role does this user have **in this tenant**" via the new `UserTenantRole` table. That refactor is the core of Section B below.

---

## A. Clean the old permissions and database data

**Principle unchanged: edit source first, then let the seeders self-clean; hand-delete only what seeders don't own.** `Program.cs Main()` runs `PermissionSeeder.SeedPermissionsAsync()` and `SeedData.EnsureSeedData()` unconditionally on every boot; both are diff-based (add missing, prune stale) for permissions and role-claims — but the *user* seed (`SeedTestUsers`) is additive-only and never self-cleans.

### A1. Edit source
1. `SeedData.cs` → replace `SeedSystemRoles()` entirely: seed **one** role only (e.g. `GlobalAdmin`, `HierarchyLevel = 0`, `IsCrossTenant = true`, `IsAssignable = false` — same shape the old `OneTripAdmin` had). Delete the `SuperAdmin`/`Admin`/`Manager`/`SalesRep` hardcoded entries — those become backend-created roles later, not seed data.
2. `SeedData.cs` → replace `SeedTestUsers()` entirely: seed **one** default user (e.g. `xtranet-admin`, password sourced from `IdentityOptions`/Key Vault, not hardcoded in source) assigned the seeded `GlobalAdmin` role. Delete the 6 Commerce demo users (`onetripdev`, `alice`, `bob`, `hrs`, `booknordics`, `booksl`) and all their hardcoded tenant GUIDs/claims.
3. `SeedData.cs` → replace `GetDefaultRolePermissions()`: single entry, `GlobalAdmin` → a bootstrap permission set sufficient to manage the system (`Roles.*`, `Users.*`, `Tenants.*`, `Permission.*`, `Settings.*`, `HealthCheck.View` at minimum — whatever's left in `Permissions.cs` after A1.4). No other roles are seeded; they're created later via the API by the `GlobalAdmin` user.
4. `Models/Permissions.cs` — delete Commerce-domain nested classes (`OrderManagement`, `NewOrders`, `Products`, `Attributes`, `ProductCategories`, `Suppliers`, `Adapters`, `Discounts`, `Commerce`, `CancellationRequests`). Keep `Dashboard`, `Users`, `Roles`, `Tenants`, `Settings`, `Reports`, `HealthCheck`, `Accounts`, `Permission` as the generic starting catalog; Xtranet's real feature permissions get added later via the mechanism in Section C.
5. `Authorization/PermissionConstants.cs` — delete the matching constants for the removed areas (keep in sync with step 4's string values).
6. `Startup.cs` (`AddAuthorization` policy block) — delete `AddPolicy` entries referencing the removed constants.
7. **Assignment mechanism swap (see Section B for the full entity/refactor work this implies)**: once `UserTenantRole` exists (B2), `SeedData.cs` must assign the seeded `GlobalAdmin` role to the seeded admin user via a `UserTenantRole` row with `TenantId = null` (cross-tenant/global), **not** via `UserManager.AddToRoleAsync`. Sequence this SeedData rewrite together with the B2 entity work — they land in the same change.

### A2. DB cleanup — targeted deletes, not drop-and-recreate
- **Dev/test DB (recommended default)**: after committing A1+B2, delete the 6 Commerce demo users and their claims/role-assignments:
  ```sql
  DELETE FROM AspNetUserRoles WHERE UserId IN (SELECT Id FROM AspNetUsers WHERE UserName IN ('onetripdev','alice','bob','hrs','booknordics','booksl'));
  DELETE FROM AspNetUserClaims WHERE UserId IN (SELECT Id FROM AspNetUsers WHERE UserName IN ('onetripdev','alice','bob','hrs','booknordics','booksl'));
  DELETE FROM AspNetUsers WHERE UserName IN ('onetripdev','alice','bob','hrs','booknordics','booksl');
  ```
  Also delete the 4 old hardcoded roles (`SuperAdmin`, `Admin`, `Manager`, `SalesRep`) from `AspNetRoles` (and their `AspNetRoleClaims`) once nothing references them — `OneTripAdmin` can be renamed in place to the new `GlobalAdmin` (same row, same hierarchy level 0) rather than delete+recreate, to preserve its ID if anything already points to it.
- **Starting completely fresh is acceptable**: drop and recreate the database, let `Program.cs`'s `db.Database.Migrate()` replay all migrations (existing 11 + new ones from Section B) from scratch. Simplest option if no real Xtranet data exists yet — recommended given how much of the schema is changing.

### A3. Sequence
1. Do the entity/migration work first (Section B1-B3) since A1's `SeedData.cs` rewrite depends on `UserTenantRole` existing.
2. Make all A1 source edits.
3. Build and boot locally against a scratch DB to confirm no dangling references.
4. Apply A2 (targeted deletes, or drop+recreate — recreate is recommended here).
5. Deploy, boot once, verify via Serilog that only one role and one user exist afterward.
6. Don't delete/renumber the existing 11 migrations; all schema changes are new migrations layered on top.

---

## B. Rebuild the tenancy/role model and set up for Xtranet

> **Placeholders you must still supply:** exact Xtranet client ID(s)/origins/production domain, Key Vault name, and Xtranet's real feature-specific permission areas (Section C covers the mechanism, not the content).

### B1. New/changed entities
1. **`ApplicationUser`** (`Models/Entities/ApplicationUser.cs`) — add `SystemRole` (string, required — recommend a C# enum `Platform_Admin | Accomm_Owner | Activity_Owner | Business_Staff` mapped to a string column via EF conversion, not a free-text field, to keep it closed-set). This is a new migration (`AddSystemRoleToApplicationUser`).
2. **`Tenant`** (new `Models/Entities/Tenant.cs`, EF entity — replaces the old non-EF `Models/Tenant.cs` POJO, which should be deleted): `Id` (string GUID PK), `TenantType` (enum `Supplier | OTA | Internal`, EF-converted), `TenantName` (required, max length matching other entities' convention e.g. 200), `CreatedAt` (default `GETUTCDATE()`), `UpdatedAt` (nullable), `IsActive` (default true, mirrors `Permission`/`ApplicationRole` convention).
3. **`UserTenantRole`** (new `Models/Entities/UserTenantRole.cs`) — the table that replaces `AspNetUserRoles` as the authorization-relevant assignment:
   - `Id` (string GUID PK)
   - `UserId` (string, FK → `AspNetUsers.Id`, required)
   - `TenantId` (string, FK → `Tenants.Id`, **nullable** — `null` means cross-tenant/global, mirroring `ApplicationRole.IsCrossTenant`; this is how the seeded `GlobalAdmin` assignment is represented)
   - `RoleId` (string, FK → `AspNetRoles.Id`, required)
   - `AssignedAt` (datetime, default `GETUTCDATE()`)
   - **Confirmed: one role per user per tenant.** Unique index on `(UserId, TenantId)` (not including `RoleId`) — a user has at most one role at a given tenant; changing their role at that tenant updates/replaces the row rather than adding a second one. The seeded `GlobalAdmin` assignment is the one row where `TenantId = null`.
   - Hierarchy is **not** duplicated here or on `ApplicationUser` — it's inherited from whichever `ApplicationRole` is referenced by `RoleId` (via the existing `ApplicationRole.HierarchyLevel`). A user's effective hierarchy at a tenant = their assigned role's `HierarchyLevel`.
4. **DbContext** (`Infrastructure/Repository/ApplicationDbContext.cs`): add `DbSet<Tenant> Tenants`, `DbSet<UserTenantRole> UserTenantRoles`; add `OnModelCreating` config for both (indexes above, FK relationships, `TenantType`/`SystemRole` enum conversions). The inherited `DbSet<IdentityUserRole<string>> UserRoles` (`AspNetUserRoles`) stays in the model (required by `IdentityDbContext`) but stops being written to by application code after B5 — leave the table in place rather than fighting the base class to remove it.
5. **Migration**: `dotnet ef migrations add AddTenancyAndRoleAssignmentModel --project Identity2.csproj --output-dir Infrastructure/Repository` — one migration covering `SystemRole` column + `Tenants` table + `UserTenantRoles` table (or split into 2-3 smaller migrations if you prefer finer rollback granularity).

### B2. Repository/service layer for the new tables
1. **`ITenantRepository`/`TenantRepository`** (mirror `Repositories/RoleRepository.cs`): CRUD against `Tenant`, plus `GetByTypeAsync(tenantType)`.
2. **`IUserTenantRoleRepository`/`UserTenantRoleRepository`** (new — no existing equivalent to mirror exactly, closest pattern is `RoleRepository`):
   - `GetRolesForUserAsync(userId, tenantId)` — roles assigned to a user at a specific tenant (or where `TenantId == null` for global roles, always included regardless of requested tenant — this is how `GlobalAdmin` stays effective everywhere).
   - `GetTenantsForUserAsync(userId)` — replaces reading the `ValidTenants` claim; returns every tenant the user has at least one role in.
   - `AssignRoleAsync(userId, tenantId, roleId)`, `RemoveRoleAsync(userId, tenantId, roleId)`.
3. **`ITenantService`/`TenantService`** (mirror `Services/RoleManagementService.cs`): business rules for tenant creation — e.g. only `SystemRole = Platform_Admin` can create `Internal`/`OTA` tenants; `Accomm_Owner`/`Activity_Owner` can create their own `Supplier` tenant (exact rule is Xtranet business logic — flag as a decision point, don't invent beyond what's given).
4. **New `Controllers/TenantController.cs`** (mirror `Controllers/RoleController.cs` shape: `[Route("v0/[controller]")]`, `[Authorize(AuthenticationSchemes = "Bearer")]`, policy-gated with the already-surviving `Permissions.Tenants.Create/Edit/ViewConfig` + matching `PermissionConstants`): `GET /v0/tenant`, `GET /v0/tenant/{id}`, `POST /v0/tenant`, `PUT /v0/tenant/{id}`.
5. **New endpoints for role assignment per tenant** — extend `RoleController.cs` or add to `TenantController.cs`: `PUT /v0/tenant/{tenantId}/users/{userId}/role` (assign/replace — since it's one row per `(user,tenant)`, this is an upsert, not an incremental add), `DELETE .../role` (remove), `GET /v0/tenant/{tenantId}/users` (list users+roles at a tenant).
6. **Reuse the existing invite/set-password flow for account creation, don't build a new one.** `Services/UserService.cs` → `CreateAsync` already: creates the `ApplicationUser` without a usable password, calls `IUrlTokenService.GenerateEncodedUrlStringAsync(email, clientCallBackUrl)` (wraps `UserManager`'s password-reset token), emails it via `IEmailService.SendEmailAsync` using the `WelcomeSetPasswordTemplate` (`Templates/WelcomeSetPasswordTemplate.html`), and the user later confirms via `UrlTokenController.VerifyToken` + `PasswordController` to set their own password. **Confirms the user's requirement as-is — no new invite mechanism needed.** The only change required: `Controllers/Dto/UserManage/UserCreateRequest.cs` currently carries a single flat `TenantId`/`TenantName`/`Role` (string) sized for the old global-role model — update `CreateAsync` so that after creating the user, it assigns the given tenant+role as a `UserTenantRole` row (via B2's repository) instead of `UserManager.AddToRoleAsync`/writing a `ValidTenants` claim. If `GlobalAdmin` needs to create a user with a global (cross-tenant) role, allow `TenantId` to be omitted → `UserTenantRole.TenantId = null`.

### B3. Refactor every consumer of the old global-role assignment (the core of this change)
Everywhere that currently calls `UserManager.GetRolesAsync(user)` / `AddToRoleAsync` / reads the `ValidTenants` claim for authorization must switch to `UserTenantRoleRepository`, scoped by a tenant context resolved per-request:
1. **`Services/PermissionService.cs`** → `GetUserPermissionsAsync`/`GetUserPermissionsForTenantAsync`: resolve roles via `GetRolesForUserAsync(userId, tenantId)` instead of `UserManager.GetRolesAsync`; union claims from those roles (unchanged claim-reading mechanics from here on).
2. **`Services/PermissionChecker.cs`**: same swap for all `Can*Async` checks; tenant-scoping checks (`ValidateUserAccessAsync`) become a `UserTenantRole` existence check instead of parsing the `ValidTenants` claim JSON.
3. **`Authorization/PermissionAuthorizationHandler.cs`**: currently resolves `userId` → `UserManager.GetRolesAsync` → role claims. Needs a `tenantId` to do the same lookup now — **this requires deciding how tenant context reaches the authorization handler** (see B4 below, this is the one open design question left).
4. **`Services/RolePermissionService.cs`**, **`Repositories/PermissionRepository.cs`** (`GetUserPermissionsAsync` currently joins `UserRoles`→`RoleClaims` directly): rewrite the join to go through `UserTenantRoles` instead of `AspNetUserRoles`.
5. **`Repositories/RoleRepository.cs`**: `IsHierarchyLevelInUseAsync` and similar stay role-catalog-only (unaffected); anything checking "is this user in this role" needs the `UserTenantRole` swap.
6. **`Services/UserContextProvider.cs`**: replace `ValidTenants`/`ValidTenantNames` claim reads with `GetTenantsForUserAsync(userId)`.
7. **`Controllers/AuthController.cs`** → `Login`: currently bakes `userClaims + roleClaims` (from `GetRolesAsync`) into the IdentityServer principal at login time, before any tenant is known. Recommend: **stop embedding role/permission claims at login**; keep the identity token minimal (sub, name, system_role), and require the client to call the tenant-scoped permissions endpoint after the user picks/is assigned a tenant (see B4).
8. **`Controllers/ApplicationUserController.cs`**, **`Controllers/ApplicationRoleController.cs`**: audit for any direct `UserManager.AddToRoleAsync`/`IsInRoleAsync` calls used for business logic (not just Identity plumbing) and swap similarly.

### B4. Resolve tenant context per request — confirmed: extend the existing pattern, not a new decision
Verified how the current system actually handles this (not a hypothetical — this is what's there today):
- At **login** (`AuthController.Login`), the full `ValidTenants` claim (JSON array of every tenant GUID the user can access) and role claims are baked into the cookie/token as a flat set. Nothing tenant-specific is chosen at login.
- Tokens (`/token`, `/refresh`, via `AuthenticationTokenService`) carry that same flat claim set — no per-tenant minting exists anywhere in the code today.
- The only tenant-aware endpoint is `GET /v0/permissions/me/tenant/{tenantId}` (`PermissionController.cs` `GetMyPermissionsForTenant`, lines 59-147): reads `tenantId` from the route, checks it against the JWT's `ValidTenants` claim (falling back to requiring a cross-tenant role if not present), then calls `GetUserPermissionsForTenantAsync`.
- **The gap**: `GetUserPermissionsForTenantAsync` (`PermissionService.cs` lines 161-197) doesn't actually return *different* permissions per tenant today — it returns the user's one global role's full permission set regardless of which valid `tenantId` was passed, because a user currently only has one global role (`AspNetUserRoles`), not a per-tenant one. The route param today only gates *whether* access is allowed, not *what* comes back.
- `Permissions.Accounts.Switch` is a defined permission/policy (`Permissions.cs`, `PolicyConstants.cs`, registered in `Startup.cs`) but has **no backing controller endpoint anywhere** — declared, never implemented. There is no existing token-refresh-on-tenant-switch mechanism to preserve or extend.

**Conclusion**: the system already committed to explicit-`tenantId`-per-request with nothing tenant-specific baked into the JWT — this was never actually an open design choice, just a shallow implementation waiting to be deepened. **No new plumbing needed for the request pattern itself.** The only change B3 requires: make `GetUserPermissionsForTenantAsync` resolve the role via `UserTenantRoleRepository.GetRolesForUserAsync(userId, tenantId)` instead of the flat global role, so the same existing endpoint starts returning genuinely different permissions per tenant. The unused `Accounts.Switch` permission/policy can be deleted (dead code) unless Xtranet wants to build a real tenant-switch UX concept around it later — that would be new scope, not a revival of something functional.

### B5. Everything from the original plan that's still needed as-is
1. **`Config.cs`** — rename/replace Commerce clients/scopes/resources with Xtranet's; delete `postman`/`commerceswaggerui`/`ordersswaggerui`/`contentswaggerui`/`tripswaggerui`/`aiserviceswaggerui`/`apimanagement`; repurpose `commerce-management-app` into the Xtranet SPA client (consider `GrantTypes.Code`+PKCE over legacy ROPC/Implicit if the new frontend supports it).
2. **`Models/CommerceClaims.cs`/`CommerceScopes.cs`/`CommerceApiResources.cs`/`CommerceIdentityResources.cs`** — rename classes (e.g. `AppClaims`, `XtranetScopes`, `XtranetApiResources`, `XtranetIdentityResources`); keep claim type *values* (`"valid_tenant_ids"`, `"permission"`) stable unless intentionally changing them everywhere they're hardcoded (note: `Services/RolePermissionService.cs` hardcodes the literal `"permission"` string independently of the constant — a second call site to catch). Given B3's refactor, `ValidTenants`/`ValidTenantNames` claims may become unnecessary entirely once `UserTenantRole` is the source of truth — evaluate removing them rather than just renaming.
3. **`Services/AuthenticationTokenService.cs`** — hardcodes `Audiences = { "commerce" }` and `CommerceScopes`/`CommerceClaims` references (not driven by `Config.cs`) — update to Xtranet's resource name and the renamed claim/scope classes.
4. **`IdentityOptions.cs`** — delete all `Password*` fields (dead once A1.2 removes the old `SeedTestUsers`); delete `CommerceUrl` (its only consumer, `UserService.GetAllTenantsAsync`'s external HTTP call, is replaced by the local `Tenant` table/repository from B2).
5. **`Startup.cs`** — rename cookie name (`"identityserver_cookie"` → Xtranet-specific); replace hardcoded CORS origins (`DevelopmentCorsPolicy`, `allowSpecificOrigins`) with Xtranet's dev/prod origins (**TODO: supply**); remove the `HttpClient<IUserService, UserService>` `CommerceUrl` base-address wiring; keep `AddDeveloperSigningCredential()` as a flagged pre-production TODO (not blocking).
6. **`appsettings.*.json`/Key Vault** — update/remove `Identity.CommerceUrl`; delete the now-dead `Identity--Password*` Key Vault secrets; the embedded `AzureCommunicationServices` connection string in `appsettings.json` is a pre-existing secret-in-repo issue, flagged but out of scope; decide whether Xtranet reuses the existing Key Vault or gets its own (**TODO**).
7. **`Controllers/PermissionController.cs`** → `GET /v0/permissions/user/{userId}` is `[AllowAnonymous]`, explicitly there so the old Commerce app could call it without a token — remove or re-secure since Commerce is gone (**flag for confirmation**).

---

## C. Path to add permissions (unchanged mechanism, still applies)

1. **Define it**: add a new nested static class/const to `Models/Permissions.cs` (`permissions.<area>.<action>` convention).
2. **Catalog sync is automatic**: `PermissionSeeder.SeedPermissionsAsync()` reflects `Permissions.cs` into the `Permissions` table on next boot (adds new, prunes removed) — no manual DB work.
3. **If it gates a controller action via policy**: add the matching constant to `Authorization/PermissionConstants.cs`, a policy name to `Authorization/PolicyConstants.cs`, register it in `Startup.cs`'s `AddAuthorization` block, apply `[Authorize(Policy = "...")]`. Skip if the permission is only checked in application code via `IPermissionService`.
4. **Assign it to a role** — two paths, now tenant-aware per Section B3:
   - **(a) Baked-in default for the seeded `GlobalAdmin` role**: edit `SeedData.cs GetDefaultRolePermissions()`. Only relevant for the one bootstrap role — everything else is created live.
   - **(b) Any other role, at runtime, no redeploy**: `POST /v0/rolepermissions/assign` (wholesale-replaces that role's permission claims — submit the full desired set, not a delta). This is how the `GlobalAdmin` user builds out Xtranet's real role catalog (General Manager, Front Desk, Accountant, etc.) after go-live — create the role via `RoleController`, then assign permissions via this endpoint, independent of which tenants it later gets attached to via `UserTenantRole`.
   - Role **definition+permissions** (what a role can do) stays global/catalog-level; role **assignment** (who has it, where) is per-tenant via `UserTenantRole` (Section B2/B3) — keep these two concerns distinct when extending the system.

---

## Verification

- **Section A**: after boot, `AspNetRoles` contains exactly one role (`GlobalAdmin`), `AspNetUsers` contains exactly one user, `Permissions` table has no Commerce-domain rows (`orders.*`, `products.*`, etc.), `AspNetRoleClaims` only has claims for `GlobalAdmin`.
- **Section B**: `dotnet build` succeeds with no dangling `Commerce*`/old-role references; a fresh `Tenants`/`UserTenantRoles` table exists after migration; creating a tenant via `POST /v0/tenant` works with no external HTTP call; assigning the seeded admin (or a newly created user) a role at a specific tenant via the new endpoint (B2.5) and then calling `GET /v0/permissions/me/tenant/{tenantId}` returns exactly that tenant-scoped role's permissions — and a *different* `tenantId` for the same user (where they hold no role) returns none; confirm `system_role` values round-trip correctly on user create/read.
- **Section C**: a newly defined permission shows up in `GET /v0/permissions`; assigning it to a role via `POST /v0/rolepermissions/assign` and re-checking `GET /v0/permissions/me/tenant/{tenantId}` reflects it for users holding that role at that tenant.
