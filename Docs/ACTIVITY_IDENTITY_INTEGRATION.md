# How an "Activity create" module would talk to IdentityService

> Reference doc, not a description of code that exists yet. It uses "Activity create" as a worked
> example of the integration pattern a future module should follow when talking to `IdentityService`.

## 1. Current state

The solution (`XtranetBackend.slnx`) has exactly two projects today:

```xml
<Solution>
  <Project Path="IdentityService/IdentityService.csproj" ... />
  <Project Path="WebApplication1/WebApplication1.csproj" ... />
</Solution>
```

- **`IdentityService`** is the live, fully-built auth/identity service: ASP.NET Core Identity +
  IdentityServer4, JWT issuance, a custom permission system. See `IdentityService/CLAUDE.md` for its
  full architecture.
- **`WebApplication1`** is an untouched `dotnet new webapi` scaffold — no auth, no database, no
  business logic. It's the natural placeholder for a future module, but nothing has been built into
  it yet.

There is **no "Activity" module** anywhere in the codebase, and **no cross-module communication
pattern established** — no shared project reference between the two projects, no MediatR, no event
bus, no shared contracts assembly. Whatever module talks to Identity next will be setting the
precedent, not following one.

## 2. Recommended integration pattern

Two parts, both modeled directly on how `IdentityService` already secures its own API:

### a) Local JWT validation

Any new module independently validates JWTs issued by `IdentityService`'s IdentityServer4 — it does
**not** need a network call to Identity just to authenticate a request. It reuses the same
`Authority` + `TokenValidationParameters` shape already configured in
[`IdentityService/Startup.cs:202-241`](IdentityService/Startup.cs#L202-L241):

```csharp
services.AddAuthentication()
    .AddJwtBearer("Bearer", options =>
    {
        options.Authority = Configuration["IdentityServer:Authority"]; // e.g. https://localhost:5001
        options.RequireHttpsMetadata = false;
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = bool.Parse(Configuration["IdentityServer:ValidateIssuer"] ?? "true"),
            ValidateAudience = false,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };
    });
```

Both services trust the same signing authority, so token validation is purely local/offline per
request — cheap, and doesn't couple the module's uptime to Identity's.

### b) Live permission callback

Local validation only proves *who* the caller is (via token claims). For an authorization decision
that needs to be authoritative and current — "can this user create an activity for this tenant right
now" — the module calls back into `IdentityService`'s existing endpoint:

```
GET /v0/permissions/me/tenant/{tenantId}
```

(`IdentityService/Controllers/PermissionController.cs:58-148`, method `GetMyPermissionsForTenant`).
The module forwards the **caller's own bearer token** on this outbound call — so the request is made
*as the user*, and no service-to-service secret or separate machine-to-machine credential is needed.
The endpoint returns the union of the user's tenant-scoped and global permissions (resolved via
`PermissionService`, cached ~15 minutes).

## 3. Worked example: Activity create flow

```mermaid
sequenceDiagram
    participant C as Client
    participant A as Activity module
    participant I as IdentityService

    C->>A: POST /v0/activity/{tenantId}<br/>Authorization: Bearer <jwt>
    Note over A: JwtBearer middleware validates<br/>token locally against Identity's Authority
    A->>A: extract userId from token claims (sub)
    A->>I: GET /v0/permissions/me/tenant/{tenantId}<br/>(same bearer token forwarded)
    Note over I: PermissionController resolves tenant-scoped<br/>+ global permissions (PermissionService)
    I-->>A: ["permissions.activities.create", ...]
    alt permission present
        A-->>C: 201 Created (activity payload)
    else permission missing
        A-->>C: 403 Forbidden
    end
```

### Illustrative code sketches (proposals — not implemented anywhere yet)

**Typed client** the Activity module would use to call back into Identity:

```csharp
public interface IIdentityServiceClient
{
    Task<List<string>> GetMyPermissionsForTenantAsync(string tenantId, string bearerToken);
}

public class IdentityServiceClient : IIdentityServiceClient
{
    private readonly HttpClient _httpClient;

    public IdentityServiceClient(HttpClient httpClient) => _httpClient = httpClient;

    public async Task<List<string>> GetMyPermissionsForTenantAsync(string tenantId, string bearerToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"v0/permissions/me/tenant/{tenantId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);

        var response = await _httpClient.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<string>>();
    }
}

// Program.cs / Startup.cs
services.AddHttpContextAccessor();
services.AddHttpClient<IIdentityServiceClient, IdentityServiceClient>(client =>
{
    client.BaseAddress = new Uri(configuration["IdentityServer:Authority"]);
});
```

**Controller action** using it:

```csharp
[ApiController]
[Route("v0/[controller]")]
[Authorize]
public class ActivityController : ControllerBase
{
    private readonly IIdentityServiceClient _identityServiceClient;

    public ActivityController(IIdentityServiceClient identityServiceClient)
    {
        _identityServiceClient = identityServiceClient
            ?? throw new ArgumentNullException(nameof(identityServiceClient));
    }

    [HttpPost("{tenantId}")]
    public async Task<IActionResult> CreateActivity(string tenantId, ActivityCreateRequest request)
    {
        var userId = User.FindFirst("sub")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var token = Request.Headers.Authorization.ToString().Replace("Bearer ", "");

        var permissions = await _identityServiceClient.GetMyPermissionsForTenantAsync(tenantId, token);
        if (!permissions.Contains("permissions.activities.create"))
            return Forbid();

        var activity = new ActivityCreateResponse
        {
            Id = Guid.NewGuid().ToString(),
            Name = request.Name,
            Description = request.Description,
            TenantId = tenantId,
            CreatedByUserId = userId
        };

        return CreatedAtAction(nameof(CreateActivity), new { id = activity.Id }, activity);
    }
}
```

## 4. What adding the permission would take on the Identity side

`permissions.activities.create` doesn't exist yet. If this flow were built for real:

1. Add it to the seeded catalog in `IdentityService/Models/Permissions.cs`:
   ```csharp
   public static class Activities
   {
       public const string Create = "permissions.activities.create";
   }
   ```
   `PermissionSeeder` auto-syncs new catalog entries into the database at boot — no migration needed
   just for the permission row itself.
2. Grant it to a role via the existing endpoint: `POST /v0/rolepermissions/assign`.
3. No new `Startup.cs` authorization policy is required *inside* `IdentityService` for this — nothing
   there needs to enforce the permission, it only needs to be seeded so `GetMyPermissionsForTenant`
   can return it as part of the user's permission set.

## 5. Open decisions (not resolved by this doc)

- **Where the module physically lives**: repurpose `WebApplication1` into the Activity module, or add
  a brand-new project to `XtranetBackend.slnx`. Either way it stays a separate deployable from
  `IdentityService` unless that changes.
- **Whether the callback pattern scales**: a live HTTP call per permission check works for one module
  calling Identity occasionally. If more modules appear and call Identity heavily, it may be worth
  revisiting — e.g. a shared contracts/client library, response caching at the module side, or an
  event-driven model (Identity publishes role/permission-change events) instead of a synchronous call
  on every write. None of that exists today; this doc only describes the pattern that fits the
  codebase as it stands.
