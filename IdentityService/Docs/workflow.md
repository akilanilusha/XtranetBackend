# IdentityService — Workflow Diagrams

Companion to `API_DOCUMENTATION.md`. Each diagram traces one end-to-end flow through the real `/v0/*` endpoints, verified against the live test pass in `test/api_test.md`.

---

## 0. Overview — how the workflows connect

```mermaid
flowchart LR
    L["1. Login"] --> P["3. Create Tenant"]
    P --> R["2. Create Role + Permissions"]
    R --> I["4. Invite User at Tenant"]
    I --> C["5. Check Permissions at Tenant"]
    R -.->|"new permission needed"| N["6. Add New Permission"]
    N --> R
```

Login is the gate for everything else. Tenant and role creation are independent of each other but both must exist before a user can be invited *with* a role at a tenant. Permission checks (workflow 5) are what every other client-facing feature ultimately depends on.

---

## 1. GlobalAdmin bootstrap login

```mermaid
sequenceDiagram
    actor Admin as xtranet-admin
    participant API as IdentityService

    Admin->>API: POST /v0/auth/login {username, password, rememberLogin}
    API-->>Admin: 200 {userId, success, message} + Set-Cookie (IdentityServer cookie)

    Admin->>API: POST /v0/auth/token (cookie)
    API-->>Admin: 200 {access_token, expires_in, token_type} + Set-Cookie (refresh token)

    Note over Admin: Store access_token.<br/>Send "Authorization: Bearer <token>" on every call below.

    loop every ~15 min, before expiry
        Admin->>API: POST /v0/auth/refresh (refresh cookie)
        API-->>Admin: 200 {access_token} (rotated)
    end

    Admin->>API: POST /v0/auth/logout
    API-->>Admin: 200 {message} (cookie session + refresh token revoked)
    Note over Admin,API: Already-issued access tokens stay valid until natural<br/>expiry — logout does not revoke them (verified in testing).
```

---

## 2. Creating a new role with permissions

```mermaid
sequenceDiagram
    actor Admin
    participant API as IdentityService

    Admin->>API: POST /v0/role/create {name, displayName, hierarchyLevel, isAssignable}
    API-->>Admin: 200 ApplicationRole {id, ...}

    Admin->>API: GET /v0/rolepermissions/{roleId}
    API-->>Admin: 200 [{area, permissions: [{permissionKey, isAssigned:false}, ...]}]

    Note over Admin: Build a checkbox UI from the grouped response,<br/>toggle desired permissions

    Admin->>API: POST /v0/rolepermissions/assign {roleId, permissionKeys:[...]}
    API-->>Admin: 200 {message: "Permissions assigned successfully"}

    Note over API: Wholesale replace — submit the FULL desired set,<br/>not a delta, each time this is called.
```

---

## 3. Creating a new tenant

```mermaid
sequenceDiagram
    actor Admin
    participant API as IdentityService

    Admin->>API: POST /v0/tenant {tenantName, tenantType}
    Note right of Admin: tenantType is NUMERIC: 0=Supplier, 1=OTA, 2=Internal<br/>(sending the string name fails with 400 — verified in testing)
    API-->>Admin: 200 Tenant {id, tenantType, tenantName, createdAt, isActive:true}
```

---

## 4. Inviting a new user and assigning them a role at a tenant

```mermaid
sequenceDiagram
    actor Admin
    participant API as IdentityService
    participant Mail as Email (Azure Comm. Services)
    actor Invitee

    Admin->>API: POST /v0/applicationuser/create {tenantId, role, clientCallBackUrl, ...}
    API->>API: create ApplicationUser (no password) + UserTenantRole row
    API->>Mail: send invite email with encoded set-password link
    API-->>Admin: 200 {userId, userName, phone}

    Mail-->>Invitee: invite email

    Invitee->>API: POST /v0/urltoken/verify {encodedString}
    API-->>Invitee: 200 {message: "Token is valid.", success:true}

    Invitee->>API: POST /v0/password/setup {encodedString, newPassword, confirmPassword}
    API-->>Invitee: 200 {success:true}

    Invitee->>API: POST /v0/auth/login {username, password}
    API-->>Invitee: 200 login successful — invitee is now a normal authenticated user
```

---

## 5. Checking a user's permissions at a specific tenant

```mermaid
sequenceDiagram
    actor User
    participant API as IdentityService

    User->>API: GET /v0/permissions/me/tenant/{tenantId}  (Bearer token)
    API->>API: read valid_tenant_ids claim, then if tenantId not in it,<br/>require a cross-tenant role or Forbid (403)
    API->>API: union(tenant-specific role perms, global/cross-tenant role perms)
    API-->>User: 200 [permission keys]

    Note over API: A global/cross-tenant role (e.g. GlobalAdmin) always wins<br/>the union — verified in testing: a user holding both a tenant-scoped<br/>role AND GlobalAdmin sees GlobalAdmin's full set at every tenant.
```

---

## 6. Adding a brand-new permission to the system, end-to-end

```mermaid
flowchart TD
    A["Add constant to Models/Permissions.cs<br/>e.g. Reports.ExportPdf = 'permissions.reports.export_pdf'"] --> B["Next app boot"]
    B --> C["PermissionSeeder.SeedPermissionsAsync()<br/>auto-syncs it into the Permissions table"]
    C --> D{"Should it gate a<br/>controller action directly?"}
    D -- yes --> E["Add constants to<br/>PermissionConstants.cs + PolicyConstants.cs"]
    E --> F["Register the policy in<br/>Startup.cs AddAuthorization block"]
    F --> G["Apply [Authorize(Policy = '...')]<br/>on the controller action"]
    D -- no --> H["Skip policy wiring —<br/>checked only via IPermissionService in code"]
    G --> I["POST /v0/rolepermissions/assign<br/>with the role's full permission set incl. the new key"]
    H --> I
    I --> J["GET /v0/permissions/me/tenant/{tenantId}<br/>for a user holding that role now includes the new key"]
```
