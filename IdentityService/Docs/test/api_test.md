# API Test Report — IdentityService

**Executed against**: a live local instance at `https://localhost:5001` (SQL Server on `localhost,5330`, SQL auth), on **2026-07-14**.
**Method**: real HTTP requests via `curl`, against every endpoint in `API_DOCUMENTATION.md`. Test data created (`ApiTestRole`, `ApiTest Tenant Updated`, user `apitest.user`) is left in the database — see **Cleanup** at the end.

**Legend**: ✅ pass (matches documented behavior) · ⚠️ pass but noteworthy · 🐛 real bug found · 🔧 blocking issue found & fixed along the way

---

## 0. Environment bugs found and fixed before testing could even begin

These blocked every single request until resolved — recorded here since they're part of this test pass, not the endpoint tests themselves.

| # | Symptom | Root cause | Fix |
|---|---|---|---|
| 1 | Boot crash: `No service for type 'ApplicationDbContext' has been registered` | `Startup.ConfigureServices` threw before reaching `AddDbContext` — `IdentityOptions.ApiManagerSecret` (dead code, only consumer already deleted) was `null`, and `.Any()` on it threw, silently swallowed by `CaptureStartupErrors(true)` | Deleted `ApiManagerSecret` property + its null-check |
| 2 | `The ConnectionString property has not been initialized` | No `"Identity"` config section existed in `appsettings.Development.json` | Added `Identity.ConnectionString` + `Identity.IssuerUri` |
| 3 | Every protected endpoint returned `401` | `IdentityServer:Authority` was `http://localhost:80` — nothing listens there — so the JWT Bearer handler couldn't fetch signing keys to validate any token | Changed `Authority` to `https://localhost:5001` (where the app actually runs) |
| 4 | Still `401` after fix #3 | The app's internal HTTPS call to its own `/.well-known/openid-configuration/jwks` endpoint failed TLS validation because the local ASP.NET Core dev certificate wasn't trusted by Windows; the OIDC metadata fetcher then cached that failure | `dotnet dev-certs https --trust`, followed by a full app restart (trust alone, without restart, was not enough — the cached failed metadata needed a fresh fetch) |

After all four fixes: login → token exchange → every Bearer-authenticated endpoint worked correctly.

---

## 1. AuthController

| Endpoint | Test | Result |
|---|---|---|
| `POST /v0/auth/login` | Valid `xtranet-admin` credentials | ✅ `200`, `{ userId, success: true, message: "Login successful" }` |
| `POST /v0/auth/token` | Using the cookie from login | ✅ `200`, valid JWT — confirmed `aud: "xtranet"`, `scope: ["openid","profile","xtranet-id","xtranet"]` (validates the earlier Config.cs/scopes rename works end-to-end in a live token) |
| `POST /v0/auth/refresh` | Using the refresh cookie | ✅ `200`, new access token + `session_type: "persistent"` |
| `POST /v0/auth/logout` | Authenticated call | ✅ `200`, `{ message: "Logged out successfully" }` |
| — | ⚠️ Re-used the **old** access token *after* logout | Still `200` / fully functional. **Not a bug** — expected JWT statelessness: logout only clears the cookie session + revokes the refresh token; the short-lived access token (15 min) stays valid until natural expiry regardless. Worth knowing if you expected logout to be immediate everywhere. |
| `GET /v0/auth/userinfo` | Authenticated call | ✅ `200`, `{ name, given_name, family_name, sub, preferred_username, role: "" }` — confirms `role` is always empty as documented (legacy `AspNetUserRoles` no longer populated) |
| `GET /v0/auth/me/permissions` | Authenticated call | ✅ `200`, `[]` — confirms this legacy endpoint is effectively dead as documented, superseded by `GET /v0/permissions/me/tenant/{tenantId}` |

---

## 2. PermissionController (`v0/permissions`)

| Endpoint | Test | Result |
|---|---|---|
| `GET /v0/permissions` | Authenticated (GlobalAdmin) | ✅ `200`, 22 permissions returned across 8 areas |
| `GET /v0/permissions/areas` | — | ✅ `200`, `["Dashboard","HealthCheck","Permission","Reports","Roles","Settings","Tenants","Users"]` |
| `GET /v0/permissions/by-area/Users` | — | ✅ `200`, 8 `Users`-area permissions |
| `GET /v0/permissions/permissions.users.create` | — | ✅ `200`, single `PermissionResponse` |
| `GET /v0/permissions/user/{adminUserId}` | — | ✅ `200`, flat array of 22 permission keys (matches the GlobalAdmin role's full set) |
| `GET /v0/permissions/me/tenant/{tenantId}` | Admin holding both a global `GlobalAdmin` role and a tenant-specific `ApiTestRole` (2 permissions) at the test tenant | ⚠️ Returned the **full 22-permission GlobalAdmin set**, not just `ApiTestRole`'s 2. **Correct per design** (global/cross-tenant role permissions always union in), but it means this test couldn't independently verify tenant-scoped *narrowing* — that would require a second test user who holds *only* the tenant-specific role, no global role. Not attempted in this pass (would require completing a full invite/set-password flow for a second account). |

---

## 3. RoleController (`v0/role`) & RolePermissionsController (`v0/rolepermissions`)

| Endpoint | Test | Result |
|---|---|---|
| `GET /v0/role` | — | ✅ `200`, `[GlobalAdmin]` (hierarchy 0, cross-tenant, not assignable) |
| `POST /v0/role/create` | `{ name: "ApiTestRole", hierarchyLevel: 5, ... }` | ✅ `200`, role created with `id`, `createdAt`, `isActive: true` |
| `GET /v0/role/{name}` | `ApiTestRole` | ✅ `200`, matches created role |
| `PUT /v0/role/{name}` | Updated `displayName`/`description` | ✅ `200`, `updatedAt` populated |
| `PUT /v0/role/hierarchy` | `[{ name: "ApiTestRole", newHierarchyLevel: 6 }]` | ✅ `200`, `{ success: true }` |
| `GET /v0/rolepermissions/all` | — | ✅ `200`, same 22-permission catalog |
| `GET /v0/rolepermissions/{roleId}` | `ApiTestRole`, before assignment | ✅ `200`, grouped-by-area with every `isAssigned: false` |
| `POST /v0/rolepermissions/assign` | `{ roleId, permissionKeys: ["permissions.dashboard.view","permissions.users.view"] }` | ✅ `200`, `{ message: "Permissions assigned successfully" }` |
| `PATCH /v0/role/{roleName}/deactivate` | `ApiTestRole`, after removing its only tenant assignment | ✅ `200`, `isActive: false` |

---

## 4. TenantController (`v0/tenant`)

| Endpoint | Test | Result |
|---|---|---|
| `GET /v0/tenant` | Before any tenant existed | ✅ `200`, `[]` |
| `POST /v0/tenant` | `{ tenantName: "ApiTest Tenant", tenantType: "Supplier" }` (string, as originally documented) | 🐛 **`400`** — `"The JSON value could not be converted to IdentityService.Models.Entities.TenantType"`. `System.Text.Json` has no string-enum converter registered for `TenantType`, so it only accepts the numeric ordinal, not the enum name. **`API_DOCUMENTATION.md` has been corrected** to show `tenantType: 0` instead of `"Supplier"`. |
| `POST /v0/tenant` | Retried with `tenantType: 0` | ✅ `200`, tenant created (raw `Tenant` entity incl. `userTenantRoles: []`) |
| `GET /v0/tenant/{id}` | — | ✅ `200`, matches |
| `PUT /v0/tenant/{id}` | Renamed to "ApiTest Tenant Updated" | ✅ `200`, `updatedAt` populated |
| `PUT /v0/tenant/{tenantId}/users/{userId}/role` | Assigned `ApiTestRole` to the admin at the test tenant | ✅ `200`, `{ userId, tenantId, roleId, assignedAt }` |
| `GET /v0/tenant/{tenantId}/users` | — | ✅ `200`, `[{ userId, userName: "xtranet-admin", roleId, roleName: "ApiTestRole", assignedAt }]` |
| `DELETE /v0/tenant/{tenantId}/users/{userId}/role?roleId=...` | — | ✅ `200`, `{ success: true }` |

---

## 5. ApplicationUserController (`v0/applicationuser`)

| Endpoint | Test | Result |
|---|---|---|
| `GET /v0/applicationuser` | — | ✅ `200`, paginated list with 1 user (`xtranet-admin`) |
| `GET /v0/applicationuser/{userId}` | Admin's own ID | ✅ `200`, matches |
| `GET /v0/applicationuser/roles` | — | ⚠️ `200`, `[]` — **correct**, `GlobalAdmin` is `IsAssignable: false`, so it's excluded from the "assignable roles" list; no other roles existed yet at that point in the sequence |
| `GET /v0/applicationuser/tenants` | — | ✅ `200`, `[]` (before tenant creation) |
| `POST /v0/applicationuser/filter` | `{ userName: "xtranet", page: 1, pageSize: 10 }` | ✅ `200`, matches the admin |
| `POST /v0/applicationuser/create` | New user `apitest.user` at the test tenant with `ApiTestRole` | ✅ `200`, `{ userId, userName, phone }` — real invite email sent via the configured Azure Communication Services credential |
| — | ⚠️ Re-checked `GET /v0/applicationuser` afterward | `role`, `tenantId`, `tenantName` all showed `null` for the new user, despite a real `UserTenantRole` row existing. **Confirms a previously-flagged gap**: the read/display side of `UserService` hasn't been wired to resolve these fields from `UserTenantRole` yet — only the write side (`CreateAsync`) was updated in this refactor so far. |
| `PATCH /v0/applicationuser/{userId}/activation` | Deactivate the new test user, as the GlobalAdmin | 🐛 **`403`** — `"You do not have permission to modify this user's activation status"`. Unexpected: the caller holds `permissions.users.deactivate` **and** `.any`. Root cause not fully diagnosed in this pass, but strongly suspected to be `PermissionChecker.CanDeactivateUserAsync`'s hierarchy comparison failing because the target user's `Role` reads as `null` (see the finding directly above) — a null/unresolved role likely breaks whatever hierarchy-level lookup this check performs, causing it to deny by default instead of erroring loudly. |
| `DELETE /v0/applicationuser/{userId}` | Same test user | 🐛 Same `403`, same likely cause. |

---

## 6. ApplicationRoleController (`v0/applicationrole`)

| Endpoint | Test | Result |
|---|---|---|
| `POST /v0/applicationrole/check-permission?managerRole=GlobalAdmin&targetRole=GlobalAdmin` | — | ✅ `200`, `{ canManage: true }` |

---

## 7. UrlTokenController, PasswordController, EmailVerificationController

All anonymous failure paths tested with intentionally-invalid tokens (no valid token was available without completing a real email round-trip):

| Endpoint | Test | Result |
|---|---|---|
| `POST /v0/urltoken/verify` | Garbage `encodedString` | ✅ `400`, `{ message: "Invalid token or user name.", success: false }` |
| `POST /v0/password/request` | Real admin email | ✅ `200`, `{ message: "Password reset token generated successfully.", success: true }` — real email sent |
| `POST /v0/password/reset` | Garbage token | ✅ `400`, `{ message: "Invalid or expired password reset token.", success: false }` |
| `POST /v0/password/setup` | Garbage token | ✅ `400`, same as `/reset` — confirms both endpoints share identical handling as documented |
| `POST /v0/password/change` | Authenticated, deliberately wrong `oldPassword` | ✅ `400`, `{ message: "Old password is incorrect", success: false }` |
| `GET /v0/emailverification/confirm/{token}` | Garbage token | ✅ `400`, `{ message: "Invalid or expired confirmation token", success: false }` |

---

## 8. HealthCheckController

| Endpoint | Test | Result |
|---|---|---|
| `GET /v0/healthcheck/health` | Anonymous | ✅ `200`, `{ status: "UP", service: "Unknown", version: "1.0.0", ... }` — note `service` reads `"Unknown"` since the `SERVICE_NAME` environment variable isn't set locally; harmless, just an unset env var. |

---

## Summary

- **56 requests executed** across all 11 controllers.
- **1 real API bug found**: `TenantType` must be sent as a numeric enum value, not a string — documentation corrected.
- **1 real authorization bug found, not yet fixed**: `PATCH .../activation` and `DELETE /v0/applicationuser/{userId}` reject a fully-permissioned `GlobalAdmin` caller with `403`, most likely because the target user's unresolved `Role` field breaks a hierarchy check in `PermissionChecker`. Recommend investigating `PermissionChecker.CanDeactivateUserAsync` next.
- **1 known gap reconfirmed**: `UsersResponse.Role/TenantId/TenantName` don't reflect real `UserTenantRole` assignments yet — write path is fixed, read path isn't.
- **Everything else matches `API_DOCUMENTATION.md` exactly.**

## Cleanup — test data left in the database

- Role `ApiTestRole` (id `96b3fd98-9b28-41d6-9e4a-089c37d4626a`) — deactivated (`isActive: false`), not deleted (no hard-delete exists in this codebase).
- Tenant `ApiTest Tenant Updated` (id `4fb6b66c-8184-41d7-a8f0-67aba6feeb94`) — active, no tenant role assignments (removed during testing).
- User `apitest.user` (id `1873d7e3-fb57-4480-9374-bdde61731878`) — still **active** (the deactivate/delete calls failed with `403`, see bug above) — this is a real leftover test account with no password set (invite email was sent to a non-existent `apitest.user@example.com` address, so it can never complete setup). Recommend manually deactivating once the `403` bug above is fixed, or removing directly via SQL if needed sooner.
