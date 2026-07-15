# Xtranet Identity Migration — File Change Manifest

Every file touched, grouped by type of change. Use alongside the task checklist for execution order (entities → repos/services → seed data → consumers → cleanup → renames).

---

## 🆕 New Files

| File | Purpose |
|---|---|
| `Models/Entities/Tenant.cs` | New EF entity — `Id`, `TenantType` (enum), `TenantName`, `CreatedAt`, `UpdatedAt`, `IsActive`. Replaces old non-EF `Models/Tenant.cs` POJO. |
| `Models/Entities/UserTenantRole.cs` | New EF entity — `Id`, `UserId` (FK), `TenantId` (FK, nullable = global), `RoleId` (FK), `AssignedAt`. Unique index on `(UserId, TenantId)`. Replaces `AspNetUserRoles` for authorization. |
| `Repositories/ITenantRepository.cs` + `TenantRepository.cs` | CRUD for `Tenant`; `GetByTypeAsync(tenantType)`. Mirrors `RoleRepository.cs`. |
| `Repositories/IUserTenantRoleRepository.cs` + `UserTenantRoleRepository.cs` | `GetRolesForUserAsync(userId, tenantId)`, `GetTenantsForUserAsync(userId)`, `AssignRoleAsync`, `RemoveRoleAsync`. |
| `Services/ITenantService.cs` + `TenantService.cs` | Business rules for tenant creation (which `SystemRole` can create which `TenantType`). Mirrors `RoleManagementService.cs`. |
| `Controllers/TenantController.cs` | `GET /v0/tenant`, `GET /v0/tenant/{id}`, `POST /v0/tenant`, `PUT /v0/tenant/{id}`, plus role-assignment endpoints (`PUT`/`DELETE .../users/{userId}/role`, `GET .../users`). Mirrors `RoleController.cs`. |
| `Infrastructure/Repository/<timestamp>_AddTenancyAndRoleAssignmentModel.cs` | EF migration — `SystemRole` column + `Tenants` table + `UserTenantRoles` table. Generated via `dotnet ef migrations add`. |

---

## ✏️ Modified Files

| File | Change |
|---|---|
| `Models/Entities/ApplicationUser.cs` | Add `SystemRole` property (enum: `Platform_Admin` \| `Accomm_Owner` \| `Activity_Owner` \| `Business_Staff`, EF-converted to string). |
| `Infrastructure/Repository/ApplicationDbContext.cs` | Add `DbSet<Tenant> Tenants`, `DbSet<UserTenantRole> UserTenantRoles`; `OnModelCreating` config (indexes, FKs, enum conversions). Leave inherited `UserRoles` DbSet in place but stop writing to it. |
| `SeedData.cs` | • `SeedSystemRoles()` → seed **one** role only (`GlobalAdmin`, `HierarchyLevel = 0`, `IsCrossTenant = true`, `IsAssignable = false`); delete `SuperAdmin`/`Admin`/`Manager`/`SalesRep`.<br>• `SeedTestUsers()` → seed **one** user (`xtranet-admin`); delete 6 Commerce demo users + hardcoded tenant GUIDs/claims; assign via `UserTenantRole` row with `TenantId = null`.<br>• `GetDefaultRolePermissions()` → single entry for `GlobalAdmin` with bootstrap permission set. |
| `Models/Permissions.cs` | Delete Commerce-domain nested classes: `OrderManagement`, `NewOrders`, `Products`, `Attributes`, `ProductCategories`, `Suppliers`, `Adapters`, `Discounts`, `Commerce`, `CancellationRequests`. Keep `Dashboard`, `Users`, `Roles`, `Tenants`, `Settings`, `Reports`, `HealthCheck`, `Accounts`, `Permission`. Also delete unused `Accounts.Switch` (dead code, no backing endpoint). |
| `Authorization/PermissionConstants.cs` | Delete constants matching the removed `Permissions.cs` areas (keep in sync). Delete `Accounts.Switch` constant too. |
| `Authorization/PolicyConstants.cs` | Delete the `Accounts.Switch` policy entry. |
| `Startup.cs` | • `AddAuthorization` block: delete policies referencing removed permission constants (including `Accounts.Switch`).<br>• Rename cookie name (`identityserver_cookie` → Xtranet-specific).<br>• Replace CORS origins (`DevelopmentCorsPolicy`, `allowSpecificOrigins`) with Xtranet's dev/prod origins — **TODO: supply**.<br>• Remove `HttpClient<IUserService, UserService>` `CommerceUrl` base-address wiring.<br>• Leave `AddDeveloperSigningCredential()` — flagged pre-production TODO, not blocking. |
| `Services/PermissionService.cs` | `GetUserPermissionsAsync` / **`GetUserPermissionsForTenantAsync`** → resolve roles via `GetRolesForUserAsync(userId, tenantId)` instead of `UserManager.GetRolesAsync`. **This is the core fix that makes tenant-scoped permissions actually vary by tenant.** |
| `Services/PermissionChecker.cs` | Swap all `Can*Async` checks to use `UserTenantRoleRepository`; `ValidateUserAccessAsync` becomes a `UserTenantRole` existence check instead of parsing the `ValidTenants` claim JSON. |
| `Authorization/PermissionAuthorizationHandler.cs` | Resolve role via `tenantId` (route param pattern already exists) instead of `UserManager.GetRolesAsync`. |
| `Services/RolePermissionService.cs` | Rewrite join to go through `UserTenantRoles` instead of `AspNetUserRoles`. Note: hardcodes literal `"permission"` string independently of the constant — check if renaming claim types elsewhere. |
| `Repositories/PermissionRepository.cs` | `GetUserPermissionsAsync` — rewrite join from `UserRoles → RoleClaims` to go through `UserTenantRoles`. |
| `Repositories/RoleRepository.cs` | Audit `IsHierarchyLevelInUseAsync` and similar — stays role-catalog-only (unaffected); anything checking "is this user in this role" needs the `UserTenantRole` swap. |
| `Services/UserContextProvider.cs` | Replace `ValidTenants`/`ValidTenantNames` claim reads with `GetTenantsForUserAsync(userId)`. |
| `Controllers/AuthController.cs` | `Login` action — stop embedding role/permission claims at login time; keep identity token minimal (`sub`, `name`, `system_role`). Client calls tenant-scoped permissions endpoint after tenant is selected. |
| `Controllers/ApplicationUserController.cs` | Audit for direct `UserManager.AddToRoleAsync`/`IsInRoleAsync` calls used for business logic; swap to `UserTenantRoleRepository`. |
| `Controllers/ApplicationRoleController.cs` | Same audit/swap as above. |
| `Services/UserService.cs` | `CreateAsync` — after creating the user, assign the given tenant+role as a `UserTenantRole` row (via new repository) instead of `UserManager.AddToRoleAsync` / writing a `ValidTenants` claim. Allow `TenantId` to be omitted → global role (`TenantId = null`). Delete `GetAllTenantsAsync()` (external HTTP call to old Commerce app) — replaced by local `Tenant` table/repository. Keep the rest of the invite/set-password flow (`IUrlTokenService`, email send) unchanged — it already works. |
| `Controllers/Dto/UserManage/UserCreateRequest.cs` | Update DTO — currently a flat `TenantId`/`TenantName`/`Role` (string) sized for the old global-role model; adjust to fit the new per-tenant-role assignment shape. |
| `Config.cs` | • Delete clients: `postman`, `commerceswaggerui`, `ordersswaggerui`, `contentswaggerui`, `tripswaggerui`, `aiserviceswaggerui`, `apimanagement`.<br>• Repurpose `commerce-management-app` → Xtranet SPA client (consider `GrantTypes.Code` + PKCE over ROPC/Implicit).<br>• Replace `ApiScopes`/`ApiResources`/`IdentityResources` with Xtranet's. |
| `Models/CommerceClaims.cs` | Rename class → `AppClaims`. Keep claim string values (`valid_tenant_ids`, `permission`) stable unless deliberately changing them everywhere (check `RolePermissionService.cs`'s hardcoded `"permission"` string too). `CommerceRole`'s value (`commerce_role`) is safe to rename. |
| `Models/CommerceScopes.cs` | Rename class → `XtranetScopes`. Delete `ChoiceECommerce`/`Orders`/`Content`/`Trip`/`AiService` constants; rename `Commerce`/`CommerceId` to new app's scope name(s). |
| `Models/CommerceApiResources.cs` | Rename class → `XtranetApiResources`. Delete `Orders`/`ChoiceECommerce`/`Content`/`Trip`; rename/keep `Commerce` as new app's API resource. |
| `Models/CommerceIdentityResources.cs` | Rename class → `XtranetIdentityResources` and its Commerce identity resource. |
| `Services/AuthenticationTokenService.cs` | `Audiences = { "commerce" }` → Xtranet's API resource name. Update `CommerceScopes`/`CommerceClaims` references to renamed classes (~lines 105-126, 245-246). |
| `IdentityOptions.cs` | Delete all `Password*` fields (`PasswordAlice`, `PasswordBob`, etc. — dead once demo users removed). Delete `CommerceUrl`. Optionally rename `AdminClientOptions`/`AdminClient` (cosmetic). |
| `Controllers/PermissionController.cs` | `GET /v0/permissions/user/{userId}` is `[AllowAnonymous]` (was for old Commerce app) — remove or re-secure. |
| `appsettings.Development.json` / `appsettings.Production.json` | Update/remove `Identity.CommerceUrl`. |
| `appsettings.json` | Flag embedded AzureCommunicationServices connection string (pre-existing secret-in-repo issue — out of scope but noted). |
| Azure Key Vault (external, not a repo file) | Delete `Identity--PasswordAlice`, `...PasswordBob`, `...PasswordHurtigrutenSvalbard`, `...PasswordBooknordics`, `...PasswordPickyourtrail2024`, `...PasswordBooksl`, `...CommerceUrl`. Decide: reuse existing Key Vault or new one — **TODO**. |

---

## 🗑️ Deleted Files

| File | Reason |
|---|---|
| `Models/Tenant.cs` (old non-EF POJO) | Replaced by `Models/Entities/Tenant.cs` (proper EF entity). |

---

## 🗄️ Database Changes (not source files, but part of the change set)

| Target | Change |
|---|---|
| `AspNetUsers` | Delete 6 Commerce demo users: `onetripdev`, `alice`, `bob`, `hrs`, `booknordics`, `booksl`. |
| `AspNetUserRoles` / `AspNetUserClaims` | Delete rows for the 6 demo users above. |
| `AspNetRoles` | Delete `SuperAdmin`, `Admin`, `Manager`, `SalesRep`. Rename `OneTripAdmin` row in place → `GlobalAdmin` (preserve ID) rather than delete+recreate. |
| `AspNetRoleClaims` | Self-cleans via `SeedData.cs`/`PermissionSeeder` edits — no manual SQL needed. |
| `Permissions` table | Self-cleans via `Models/Permissions.cs` edits (diff-based seeder prunes automatically). |
| Whole DB | **Recommended:** drop and recreate, let `db.Database.Migrate()` replay all migrations (11 existing + new) from scratch — simplest given the scale of schema change, assuming no real Xtranet data exists yet. |

---

## Execution Order Reminder

1. Entities (`Tenant.cs`, `UserTenantRole.cs`, `ApplicationUser.cs` changes) + migration
2. Repositories/Services/Controllers for `Tenant` + `UserTenantRole`
3. `SeedData.cs` rewrite (depends on step 1–2)
4. Refactor consumers (`PermissionService`, `PermissionChecker`, `AuthorizationHandler`, `RolePermissionService`, `PermissionRepository`, `RoleRepository`, `UserContextProvider`, `AuthController`, `UserService.CreateAsync`)
5. DB cleanup (drop+recreate recommended)
6. Commerce → Xtranet renames (`Config.cs`, `Commerce*.cs` classes, `AuthenticationTokenService.cs`, `IdentityOptions.cs`, `Startup.cs`, `appsettings.*`, Key Vault)
7. Verify permission-add mechanism (Section C) still works with one test permission
