# IdentityService API Documentation

This document covers every JSON API endpoint under `Controllers/` (the `/v0/*` surface). The `Quickstart/` folder (Account, External, Consent, Device, Diagnostics, Grants, Home) is IdentityServer4's own MVC login/consent UI scaffolding — it renders Razor views, not JSON, and is intentionally excluded.

**Auth scheme note**: most controllers are decorated `[Authorize(AuthenticationSchemes = "Bearer")]` at the class level — this is a policy scheme (`Startup.cs`) that inspects the `Authorization` header and forwards to the real JWT Bearer handler if present, otherwise falls back to cookie auth. `AuthController`'s own endpoints use cookie/mixed schemes directly since they *establish* that session in the first place.

---

## AuthController

Base route: `v0/auth`. No controller-level `[Authorize]` — each action declares its own requirement.

### POST /v0/auth/login
**Purpose**: Authenticates a user with username/password via ASP.NET Identity's `SignInManager`, then signs them into the IdentityServer cookie scheme. This is the first step of the login flow — the resulting cookie session is later exchanged for a bearer token via `/v0/auth/token`.
**Auth**: none (anonymous).
**Request** (`LoginRequest`):
```json
{
  "username": "xtranet-admin",
  "password": "XtranetAdmin@123",
  "rememberLogin": true
}
```
**Response** — `200 OK` (`LoginResponseDto`):
```json
{
  "userId": "3f2b6a1e-8c9d-4a2b-9e11-4a1a2b3c4d5e",
  "success": true,
  "message": "Login successful"
}
```
**Errors**:
- `400` — malformed request / model validation failed, unknown username, wrong password, or account locked out. The response body is always `ErrorResponse { statusCode, message }`, but note `statusCode` inside the body doesn't always equal the real HTTP status — e.g. a deactivated account returns HTTP `400` with `statusCode: 403` in the body, and a locked account returns HTTP `400` with `statusCode: 429` in the body. Treat the JSON body's `message` as authoritative, not `statusCode`.
- `500` — unhandled exception (`{ "error": "server_error", "error_description": "..." }`).

### POST /v0/auth/token
**Purpose**: Exchanges the IdentityServer cookie session (set by `/login`) for a short-lived JWT access token, plus an httpOnly refresh-token cookie (`_Host-rotate_token`). Call this immediately after a successful login.
**Auth**: `[Authorize(AuthenticationSchemes = IdentityServerConstants.DefaultCookieAuthenticationScheme)]` — requires the cookie set by `/login`.
**Request**: none (empty POST body).
**Response** — `200 OK`:
```json
{
  "access_token": "eyJhbGciOiJSUzI1NiIsInR5cCI6IkpXVCJ9...",
  "expires_in": 900,
  "token_type": "Bearer"
}
```
**Errors**: `400` — not authenticated / token service error. `500` — unhandled exception.

### POST /v0/auth/refresh
**Purpose**: Rotates the refresh-token cookie and issues a fresh access token, without re-prompting for credentials.
**Auth**: same cookie scheme as `/token`; also reads its own `_Host-rotate_token` cookie.
**Request**: none.
**Response** — `200 OK`:
```json
{
  "access_token": "eyJhbGciOiJSUzI1NiIsInR5cCI6IkpXVCJ9...",
  "expires_in": 900,
  "token_type": "Bearer",
  "session_type": "persistent"
}
```
**Errors**: `401` — session expired, cookie missing, or refresh token invalid/expired. `500` — unhandled exception.

### POST /v0/auth/logout
**Purpose**: Signs the user out of both the cookie session and IdentityServer cookie scheme, and revokes the refresh token if one is present.
**Auth**: `[Authorize(AuthenticationSchemes = "Bearer,Identity.Application")]`.
**Request**: none.
**Response** — `200 OK`:
```json
{ "message": "Logged out successfully" }
```
**Errors**: `500` — unhandled exception.

### GET /v0/auth/userinfo
**Purpose**: Returns the caller's claims as a flat key/value object. Legacy endpoint — attempts to backfill `role`/`tenant_id` keys from claims, but since roles are no longer written to `AspNetUserRoles` (superseded by per-tenant `UserTenantRole` assignments), `role` is effectively always empty today.
**Auth**: `[Authorize(AuthenticationSchemes = "Bearer,Identity.Application")]`.
**Note on accuracy**: the action is annotated `[ProducesResponseType(typeof(UserInfoResponse), 200)]`, but `UserInfoResponse` here actually resolves to `IdentityModel.Client.UserInfoResponse` (an OIDC *client*-library type, pulled in incidentally via the `IdentityModel` package) — it is **not** the real shape returned. The method actually returns `Ok(userInfo)` where `userInfo` is a plain `Dictionary<string,string>` built from the user's claims.
**Request**: none.
**Response** — `200 OK` (dictionary of claim type → value; exact keys vary by user):
```json
{
  "sub": "3f2b6a1e-8c9d-4a2b-9e11-4a1a2b3c4d5e",
  "preferred_username": "xtranet-admin",
  "system_role": "Platform_Admin",
  "role": ""
}
```
**Errors**: `401` — missing subject in token. `404` — user not found. `500` — unhandled exception.

### GET /v0/auth/me/permissions
**Purpose**: Returns permission keys for the caller's *global* `AspNetUserRoles`-based roles. Since nothing assigns roles that way anymore (replaced by tenant-scoped `UserTenantRole`), this returns an empty set for virtually every user today — it's superseded by the tenant-scoped `GET /v0/permissions/me/tenant/{tenantId}` (see below).
**Auth**: `[Authorize(AuthenticationSchemes = "Bearer,Identity.Application")]`.
**Request**: none.
**Response** — `200 OK` (JSON array of permission key strings, typically empty):
```json
[]
```
**Errors**: `401` — missing subject. `404` — user not found. `500` — unhandled exception.

---

## ApplicationUserController

Base route: `v0/applicationuser`. Controller-level `[Authorize(AuthenticationSchemes = "Bearer")]`.

### POST /v0/applicationuser/create
**Purpose**: Creates a new user account and assigns them a role at a tenant (or globally, if `tenantId` is omitted) via a `UserTenantRole` row. Sends a "set your password" invite email — no password is set by the admin.
**Auth**: `[Authorize(Policy = "CanCreateUsers")]`, plus an in-code tenant-scoped permission check (`CanCreateUserInTenantAsync`).
**Request** (`UserCreateRequest`):
```json
{
  "firstName": "Jane",
  "lastName": "Doe",
  "userName": "jane.doe",
  "email": "jane.doe@example.com",
  "phone": "+1-555-0100",
  "tenantId": "9c6a1e3f-...-tenant",
  "role": "GeneralManager",
  "clientCallBackUrl": "https://xtranet.example.com/set-password"
}
```
**Response** — `200 OK` (`UserCreateResponse`):
```json
{
  "userId": "b4e2c1a0-...",
  "userName": "jane.doe",
  "phone": "+1-555-0100"
}
```
**Errors**: `400` — null body, unknown role, or invalid argument. `403` — caller lacks permission to create users in the target tenant. `500` — unexpected error.

### GET /v0/applicationuser?page=1&pageSize=20
**Purpose**: Lists users with pagination, filtered to what the caller's tenant access allows. Reads an optional `Cenium-Tenant-Id` request header to scope results to the "current" tenant context.
**Auth**: `[Authorize(Policy = "CanViewUsers")]`.
**Response** — `200 OK` (`PaginatedUsersResponse`):
```json
{
  "items": [
    {
      "userId": "b4e2c1a0-...",
      "firstName": "Jane",
      "lastName": "Doe",
      "userName": "jane.doe",
      "email": "jane.doe@example.com",
      "isEmailConfirmed": false,
      "isActive": true,
      "phone": "+1-555-0100",
      "role": "GeneralManager",
      "tenantId": "9c6a1e3f-...-tenant",
      "tenantName": "Acme Hotels"
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "totalPages": 1,
  "hasPrevious": false,
  "hasNext": false
}
```
**Errors**: `403` — caller lacks view-users permission. `500` — unexpected error.

### GET /v0/applicationuser/{userId}
**Purpose**: Fetches one user by ID, with tenant-access validation against the requested user's tenant.
**Auth**: `[Authorize(Policy = "CanViewUsers")]`.
**Response** — `200 OK` (`UsersResponse`, same shape as one `items` entry above).
**Errors**: `403` — no view permission, or no access to that user's tenant. `404` — user not found. `500` — unexpected error.

### PUT /v0/applicationuser/{userId}
**Purpose**: Updates a user's profile/role. Enforces role-hierarchy rules (e.g. an `Admin` cannot edit a `SuperAdmin`).
**Auth**: `[Authorize(Policy = "CanEditUsers")]`.
**Request** (`UserUpdateRequest`):
```json
{
  "firstName": "Jane",
  "lastName": "Doe",
  "email": "jane.doe@example.com",
  "phone": "+1-555-0100",
  "role": "FrontDesk",
  "baseUrl": "https://xtranet.example.com"
}
```
**Response** — `200 OK` (`UserUpdateResponse`):
```json
{ "userName": "jane.doe", "message": "User updated successfully" }
```
**Errors**: `400` — invalid argument/operation. `403` — hierarchy/tenant check failed. `404` — user not found. `500` — unexpected error.

### GET /v0/applicationuser/roles
**Purpose**: Lists role names available to assign, filtered by what the caller's own role is permitted to grant.
**Auth**: `[Authorize(Policy = "CanViewUsers")]`.
**Response** — `200 OK` (`List<RoleResponse>`):
```json
[{ "id": "3a1b...", "name": "FrontDesk" }]
```
**Errors**: `500` — unexpected error.

### GET /v0/applicationuser/tenants
**Purpose**: Lists tenants the caller can access. **Note**: the `[Authorize(Policy = "CanViewTenants")]` attribute is commented out in source — this endpoint currently only requires the controller-level Bearer auth (any authenticated user), not a specific permission.
**Auth**: authenticated only (policy check disabled).
**Response** — `200 OK` (`List<TenantResponse>`):
```json
[{ "id": "9c6a1e3f-...", "name": "Acme Hotels" }]
```
**Errors**: `500` — unexpected error.

### POST /v0/applicationuser/filter
**Purpose**: Searches/filters users by role name, username (partial), and tenant name, paginated.
**Auth**: `[Authorize(Policy = "CanViewUsers")]`.
**Request** (`UserFilterRequest`):
```json
{
  "role": "FrontDesk",
  "userName": "jane",
  "tenantName": "Acme",
  "page": 1,
  "pageSize": 20
}
```
**Response** — `200 OK` (`PaginatedUsersResponse`, same shape as the list endpoint).
**Errors**: `400` — null body. `403` — no view permission. `500` — unexpected error.

### PATCH /v0/applicationuser/{userId}/activation
**Purpose**: Activates/deactivates a user account; on deactivation, also revokes their stored refresh-token cookie value if supplied by the caller.
**Auth**: `[Authorize(Policy = "CanDeactivateUsers")]`.
**Request** (`UpdateUserAccountActivationRequest`):
```json
{ "baseUrl": "https://xtranet.example.com", "status": false }
```
**Response** — `200 OK`:
```json
{ "success": true }
```
**Errors**: `400` — invalid operation (e.g. no-op). `403` — hierarchy/permission check failed. `500` — unexpected error.

### DELETE /v0/applicationuser/{userId}
**Purpose**: Soft-deletes an inactive user (sets a deleted/inactive flag — does not hard-delete the row).
**Auth**: `[Authorize(Policy = "CanDeactivateUsers")]`.
**Response** — `200 OK`:
```json
{ "success": true }
```
**Errors**: `400` — invalid operation. `403` — permission/hierarchy check failed. `404` — user not found. `500` — unexpected error.

---

## ApplicationRoleController

Base route: `v0/applicationrole`. Controller-level `[Authorize(AuthenticationSchemes = "Bearer")]`.

### POST /v0/applicationrole/check-permission?managerRole=Admin&targetRole=FrontDesk
**Purpose**: Pure role-catalog hierarchy check — "can a manager holding `managerRole` manage a user/role at `targetRole`?" Used by the frontend during user creation/editing to decide which roles are selectable, before the real create/update call. No permission policy beyond being authenticated — the actual user-management permission is checked by the calling endpoint (`ApplicationUserController`).
**Auth**: authenticated only.
**Request**: query string parameters `managerRole`, `targetRole` (no body).
**Response** — `200 OK`:
```json
{ "canManage": true }
```
**Errors**: `400` — invalid argument (unknown role name). `403` — unauthorized. `500` — unexpected error.

---

## RoleController

Base route: `v0/role`. Controller-level `[Authorize(AuthenticationSchemes = "Bearer")]`. Note: creation/read/update here bind the raw `ApplicationRole` EF entity directly rather than a DTO.

### POST /v0/role/create
**Purpose**: Creates a new role in the catalog (hierarchy + metadata; no permissions yet — those are assigned separately via `POST /v0/rolepermissions/assign`). Caller must have a sufficient hierarchy level relative to the new role.
**Auth**: `[Authorize(Policy = "CanCreateRoles")]`.
**Request** (`ApplicationRole` fields relevant to creation):
```json
{
  "name": "FrontDesk",
  "displayName": "Front Desk Agent",
  "description": "Handles guest check-in/out",
  "hierarchyLevel": 3,
  "isCrossTenant": false,
  "isAssignable": true
}
```
**Response** — `200 OK` (the created `ApplicationRole`, including `id`, `createdAt`, `isActive: true`).
**Errors**: `400` — validation/invalid-operation/invalid-argument. `401` — not authenticated. `403` — insufficient hierarchy. `500` — unexpected error.

### GET /v0/role
**Purpose**: Lists all roles in the catalog.
**Auth**: `[Authorize(Policy = "CanViewRoles")]`.
**Response** — `200 OK`: `List<ApplicationRole>`.
**Errors**: `500` — unexpected error.

### GET /v0/role/{name}
**Purpose**: Fetches one role by name.
**Auth**: `[Authorize(Policy = "CanViewRoles")]`.
**Response** — `200 OK`: `ApplicationRole`.
**Errors**: `500` — unexpected error (note: doesn't explicitly return 404 if not found — check the service's null-handling if you need that guarantee).

### PUT /v0/role/{name}
**Purpose**: Updates a role's display metadata, hierarchy level, and assignability/cross-tenant flags.
**Auth**: `[Authorize(Policy = "CanEditRoles")]`.
**Request** (`RoleUpdateDto`):
```json
{
  "displayName": "Front Desk Agent",
  "description": "Handles guest check-in/out and billing",
  "hierarchyLevel": 3,
  "isAssignable": true,
  "isCrossTenant": false
}
```
**Response** — `200 OK`: updated `ApplicationRole`.
**Errors**: `400` — invalid argument/operation. `403` — unauthorized. `404` — role not found (detected via an "not found" substring check on the service exception message). `500` — unexpected error.

### PUT /v0/role/hierarchy
**Purpose**: Bulk-updates hierarchy levels for multiple roles in one call (e.g. re-ordering a whole role ladder).
**Auth**: `[Authorize(Policy = "CanEditRoles")]`.
**Request** (`List<UpdateRoleHierarchyRequest>`):
```json
[
  { "name": "GeneralManager", "newHierarchyLevel": 1 },
  { "name": "FrontDesk", "newHierarchyLevel": 3 }
]
```
**Response** — `200 OK`:
```json
{ "success": true }
```
**Errors**: `400` — empty/null request, or invalid operation. `500` — unexpected error.

### PATCH /v0/role/{roleName}/deactivate
**Purpose**: Deactivates a role (`IsActive = false`). Blocked if any user currently holds that role (checked via `UserTenantRole`/legacy role lookups) — the caller must reassign those users first.
**Auth**: `[Authorize(Policy = "CanDeactivateRoles")]`.
**Request** (`RoleActivationRequest`):
```json
{ "isActive": false }
```
**Response** — `200 OK`: the deactivated `ApplicationRole`.
**Errors**: `400` — users still assigned to this role (`{ "message": "...", "userCount": N }`), or invalid argument/operation. `403` — unauthorized. `404` — role not found. `500` — unexpected error.

---

## TenantController

Base route: `v0/tenant`. Controller-level `[Authorize(AuthenticationSchemes = "Bearer")]`.

### GET /v0/tenant
**Purpose**: Lists all tenants.
**Auth**: `[Authorize(Policy = "CanViewTenantsConfig")]`.
**Response** — `200 OK`: `List<Tenant>` entities.
**Errors**: `500` — unexpected error.

### GET /v0/tenant/{id}
**Purpose**: Fetches one tenant by ID.
**Auth**: `[Authorize(Policy = "CanViewTenantsConfig")]`.
**Response** — `200 OK`: `Tenant` entity.
**Errors**: `400` — invalid argument. `404` — tenant not found. `500` — unexpected error.

### POST /v0/tenant
**Purpose**: Creates a new tenant. **Note**: the controller currently hardcodes `SystemRole.Platform_Admin` as a placeholder when calling `TenantService.CreateTenantAsync` (documented in the controller's own code comments) — real authorization is enforced by the `CanCreateTenants` permission policy below, not by reading the caller's actual `SystemRole` yet.
**Auth**: `[Authorize(Policy = "CanCreateTenants")]`.
**Request** (`CreateTenantRequest`):
```json
{
  "tenantName": "Acme Hotels",
  "tenantType": 0
}
```
`tenantType` is a numeric enum value, not a string — `0 = Supplier`, `1 = OTA`, `2 = Internal`. **Verified by live testing**: sending the enum *name* as a string (e.g. `"Supplier"`) fails with `400` (`System.Text.Json` has no string-enum converter configured here) — you must send the ordinal number.
**Response** — `200 OK`: created `Tenant` entity (includes `id`, `createdAt`, `isActive: true`).
**Errors**: `400` — null body/validation failure. `403` — business rule rejected (e.g. tenant type not allowed). `500` — unexpected error.

### PUT /v0/tenant/{id}
**Purpose**: Updates a tenant's name, type, and active status.
**Auth**: `[Authorize(Policy = "CanEditTenants")]`.
**Request** (`TenantUpdateDto`):
```json
{ "tenantName": "Acme Hotels Group", "tenantType": 0, "isActive": true }
```
**Response** — `200 OK`: updated `Tenant` entity.
**Errors**: `400` — validation failure. `404` — tenant not found. `500` — unexpected error.

### PUT /v0/tenant/{tenantId}/users/{userId}/role
**Purpose**: Assigns (or replaces) a user's role at a tenant. Since a user has at most one role per tenant, this is an upsert, not an incremental add.
**Auth**: `[Authorize(Policy = "CanEditTenants")]`.
**Request** (`AssignTenantRoleRequest`):
```json
{ "roleId": "3a1b-...-role" }
```
**Response** — `200 OK`:
```json
{
  "userId": "b4e2c1a0-...",
  "tenantId": "9c6a1e3f-...",
  "roleId": "3a1b-...-role",
  "assignedAt": "2026-07-14T12:00:00Z"
}
```
**Errors**: `400` — missing IDs/roleId, or invalid argument. `500` — unexpected error.

### DELETE /v0/tenant/{tenantId}/users/{userId}/role?roleId={roleId}
**Purpose**: Removes a user's role assignment at a tenant. `roleId` is required as a safety check — only removed if it currently matches.
**Auth**: `[Authorize(Policy = "CanEditTenants")]`.
**Response** — `200 OK`:
```json
{ "success": true }
```
**Errors**: `400` — missing `roleId` query parameter. `404` — no matching assignment found. `500` — unexpected error.

### GET /v0/tenant/{tenantId}/users
**Purpose**: Lists every user + their assigned role at a specific tenant.
**Auth**: `[Authorize(Policy = "CanViewTenantsConfig")]`.
**Response** — `200 OK` (`List<TenantUserAssignmentResponse>`):
```json
[
  {
    "userId": "b4e2c1a0-...",
    "userName": "jane.doe",
    "roleId": "3a1b-...",
    "roleName": "FrontDesk",
    "assignedAt": "2026-07-14T12:00:00Z"
  }
]
```
**Errors**: `500` — unexpected error.

---

## PermissionController

Base route: `v0/permissions` (note: the class is actually named `PermissionsController` in source, though the file is `PermissionController.cs`). Controller-level `[Authorize(AuthenticationSchemes = "Bearer")]`.

### GET /v0/permissions
**Purpose**: Returns the full permission catalog (every permission defined in `Permissions.cs`, synced into the DB by `PermissionSeeder`).
**Auth**: `[Authorize(Policy = "CanViewRoles")]`.
**Response** — `200 OK` (`List<PermissionResponse>`):
```json
[
  { "permissionKey": "permissions.users.create", "area": "Users", "action": "create", "description": "Create users" }
]
```
**Errors**: `401`. `500` — unexpected error.

### GET /v0/permissions/me/tenant/{tenantId}
**Purpose**: The core tenant-scoped permission check — returns the permission keys the caller holds at a specific tenant (their role assigned there, unioned with any global/cross-tenant role). This is what a frontend calls right after the user selects/switches a tenant.
**Auth**: `[Authorize]` (any authenticated user — no specific policy; access to the *requested* tenant is validated in-code, not via a policy attribute).
**In-code access check**: reads the `valid_tenant_ids` claim; if `tenantId` isn't in that list, the caller must additionally hold a cross-tenant role (`IPermissionService.UserHasCrossTenantRoleAsync`) or the request is rejected.
**Response** — `200 OK` (`List<string>` of permission keys):
```json
["permissions.dashboard.view", "permissions.users.view"]
```
**Errors**: `401` — missing subject in token. `403` — cross-tenant access without a cross-tenant role (`Forbid`). `500` — unexpected error.

### GET /v0/permissions/by-area/{area}
**Purpose**: Returns catalog permissions filtered to one functional area (e.g. `Users`, `Roles`, `Tenants`).
**Auth**: `[Authorize(Policy = "CanViewRoles")]`.
**Response** — `200 OK`: `List<PermissionResponse>` (same shape as `GET /v0/permissions`).
**Errors**: `404` — no permissions found for that area. `500` — unexpected error.

### GET /v0/permissions/{permissionKey}
**Purpose**: Fetches a single permission definition by its dotted key (e.g. `permissions.users.create`).
**Auth**: `[Authorize(Policy = "CanViewRoles")]`.
**Response** — `200 OK`: `PermissionResponse`.
**Errors**: `404` — key not found. `500` — unexpected error.

### GET /v0/permissions/user/{userId}
**Purpose**: Returns permission keys for a user's *global* role assignment (not tenant-scoped) — an admin-facing lookup, distinct from `me/tenant/{tenantId}` which is self-service and tenant-aware.
**Auth**: `[Authorize(Policy = "CanViewRoles")]`.
**Response** — `200 OK`: `List<string>` of permission keys.
**Errors**: `500` — unexpected error.

### GET /v0/permissions/areas
**Purpose**: Lists every distinct functional area name in the permission catalog (used to build grouped UI, e.g. an accordion of permission checkboxes by area).
**Auth**: `[Authorize(Policy = "CanViewRoles")]`.
**Response** — `200 OK`: `List<string>`, e.g. `["Dashboard", "Users", "Roles", "Tenants", "Settings", "Reports", "HealthCheck", "Accounts", "Permission"]`.
**Errors**: `500` — unexpected error.

---

## RolePermissionsController

Base route: `v0/rolepermissions`. Controller-level `[Authorize(AuthenticationSchemes = "Bearer")]`.

### GET /v0/rolepermissions/all
**Purpose**: Same permission catalog as `GET /v0/permissions` — a duplicate read path used by the role-permission-assignment UI.
**Auth**: `[Authorize(Policy = "CanViewRoles")]`.
**Response** — `200 OK`: `List<PermissionResponse>`.

### GET /v0/rolepermissions/{roleId}
**Purpose**: Returns the full permission catalog **grouped by area**, with each permission flagged `isAssigned: true/false` for the given role — built specifically to drive a checkbox-grid UI for editing a role's permissions.
**Auth**: `[Authorize(Policy = "CanViewRoles")]`.
**Response** — `200 OK` (`List<PermissionGroupDto>`):
```json
[
  {
    "area": "Users",
    "permissions": [
      {
        "permissionKey": "permissions.users.create",
        "description": "Create users",
        "action": "create",
        "isAssigned": true,
        "area": "Users"
      }
    ]
  }
]
```

### POST /v0/rolepermissions/assign
**Purpose**: Wholesale-replaces a role's permission claims with the submitted set (submit the *full* desired list, not a delta — this is how the `GlobalAdmin` user builds out real roles after go-live).
**Auth**: `[Authorize(Policy = "CanEditRoles")]`.
**Request** (`AssignPermissionsToRoleDto`):
```json
{
  "roleId": "3a1b-...-role",
  "permissionKeys": ["permissions.dashboard.view", "permissions.users.view", "permissions.users.create"]
}
```
**Response** — `200 OK`:
```json
{ "message": "Permissions assigned successfully" }
```
**Errors**: `400` — invalid `ModelState`.

---

## UrlTokenController

Base route: `v0/urltoken`. No controller-level auth — anonymous.

### POST /v0/urltoken/verify
**Purpose**: Validates an encoded invite/reset URL token (the one embedded in invite/password-reset emails) before the frontend shows a "set your password" form.
**Auth**: none.
**Request** (`TokenVerifyRequest`):
```json
{ "encodedString": "CfDJ8N...base64-wrapped-token..." }
```
**Response** — `200 OK` (`CommonResponse`):
```json
{ "message": "Token is valid.", "success": true }
```
**Errors**: `400` — invalid token (`CommonResponse { success: false }`). `500` — unexpected error.

---

## PasswordController

Base route: `v0/password`. No controller-level auth — anonymous by default; only `change` requires a token.

### POST /v0/password/request
**Purpose**: Triggers a "forgot password" email with a reset link/token.
**Auth**: none.
**Request** (`PasswordRestRequest`):
```json
{ "email": "jane.doe@example.com", "clientCallBackUrl": "https://xtranet.example.com/reset-password" }
```
**Response** — `200 OK`/`400`: `CommonResponse`.

### POST /v0/password/reset
**Purpose**: Completes a password reset using the token from the emailed link. **Accuracy note**: binds `PasswordSetupReques` (the misspelled class name is exactly as declared in source — a sibling class `PasswordSetupRequest`, correctly spelled, also exists in the same file but is not the one bound here).
**Auth**: none.
**Request** (`PasswordSetupReques`, inherited from `PasswordOperationRequest`):
```json
{
  "encodedString": "CfDJ8N...",
  "newPassword": "NewP@ssw0rd123",
  "confirmPassword": "NewP@ssw0rd123"
}
```
**Response** — `200 OK`/`400`: `CommonResponse`.

### POST /v0/password/setup
**Purpose**: Completes *initial* password setup for a newly-invited user (functionally identical request/response handling to `/reset` today — both call the same service method with the same bound type).
**Auth**: none.
**Request/Response**: identical shape to `/reset` above.

### POST /v0/password/change
**Purpose**: Changes the password for the currently-authenticated user (requires knowing the old password).
**Auth**: `[Authorize(AuthenticationSchemes = "Bearer")]`.
**Request** (`PasswordChangeRequest`):
```json
{
  "oldPassword": "OldP@ss123",
  "newPassword": "NewP@ssw0rd123",
  "confirmPassword": "NewP@ssw0rd123"
}
```
**Response** — `200 OK`/`400`: `CommonResponse`. **Errors**: `401` — missing subject in token. `500` — unexpected error.

---

## EmailVerificationController

Base route: `v0/emailverification`. No controller-level auth.

### GET /v0/emailverification/confirm/{token}
**Purpose**: Confirms a user's email address via a token from a verification email.
**Auth**: none.
**Response** — `200 OK`/`400`: `CommonResponse`.
**Errors**: `500` — unexpected error.

---

## Other controllers

### HealthCheckController — `GET /v0/healthcheck/health`
**Purpose**: Liveness/readiness probe — reports service name, version, build ID/number, environment, and current UTC timestamp, sourced from environment variables.
**Auth**: none.
**Response** — `200 OK`:
```json
{
  "status": "UP",
  "service": "IdentityService",
  "version": "1.0.0",
  "buildId": "unknown",
  "buildNumber": "unknown",
  "environment": "Development",
  "timestamp": "2026-07-14T12:00:00.0000000Z"
}
```

---

## Workflows

### 1. GlobalAdmin bootstrap login
1. `POST /v0/auth/login` with the seeded `xtranet-admin` credentials → sets the IdentityServer cookie, returns `{ userId, success, message }`.
2. `POST /v0/auth/token` (using that cookie) → returns a JWT `access_token`; store it and send as `Authorization: Bearer <token>` on every subsequent call. A refresh cookie is also set automatically.
3. When the access token nears expiry, call `POST /v0/auth/refresh` to get a new one without re-entering credentials.

### 2. Creating a new role with permissions
1. `POST /v0/role/create` with `{ name, displayName, hierarchyLevel, ... }` → creates the role (no permissions yet).
2. `POST /v0/rolepermissions/assign` with `{ roleId, permissionKeys: [...] }` → attaches the full desired permission set to the role. Use `GET /v0/rolepermissions/{roleId}` first to see the current grouped/checkbox state if editing an existing role.

### 3. Creating a new tenant
1. `POST /v0/tenant` with `{ tenantName, tenantType }` (`tenantType` numeric: `0 = Supplier`, `1 = OTA`, `2 = Internal`) → creates the tenant. Only callers holding `CanCreateTenants` may do this (in the current phase, that's the `GlobalAdmin`/`Platform_Admin`).

### 4. Inviting a new user and assigning them a role at a tenant
1. `POST /v0/applicationuser/create` with `{ ..., tenantId, role, clientCallBackUrl }` → creates the user (no usable password yet), assigns the given role at that tenant as a `UserTenantRole` row, and sends an invite email containing an encoded token + `clientCallBackUrl`.
2. The invitee's email link lands on the frontend, which calls `POST /v0/urltoken/verify` with the encoded token to confirm it's still valid before showing a set-password form.
3. The frontend then calls `POST /v0/password/setup` with the same encoded token + chosen password to activate the account.
4. The new user can now `POST /v0/auth/login` with their username and chosen password.

### 5. Checking a user's permissions at a specific tenant
1. After login + tenant selection in the UI, call `GET /v0/permissions/me/tenant/{tenantId}` → returns exactly the permission keys granted by whatever role (if any) the user holds at that tenant, unioned with any global/cross-tenant role they hold. A different `tenantId` where the user holds no role returns an empty list (unless they have a cross-tenant role, which applies everywhere).

### 6. Adding a brand-new permission to the system end-to-end
1. Add a new constant to `Models/Permissions.cs` (e.g. `Reports.ExportPdf = "permissions.reports.export_pdf"`).
2. On next app boot, `PermissionSeeder.SeedPermissionsAsync()` automatically syncs it into the `Permissions` table — no manual DB work. Confirm via `GET /v0/permissions` (or `GET /v0/permissions/areas` if it's a new area).
3. If the permission should gate a controller action via `[Authorize(Policy = "...")]`, add matching constants to `Authorization/PermissionConstants.cs` and `Authorization/PolicyConstants.cs`, then register the policy in `Startup.cs`'s `AddAuthorization` block.
4. Assign the new permission to a role: `POST /v0/rolepermissions/assign` with that role's full desired permission set (including the new key).
5. Verify: `GET /v0/permissions/me/tenant/{tenantId}` for a user holding that role at that tenant now includes the new permission key.
