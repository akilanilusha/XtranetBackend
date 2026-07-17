# XtranetBackend

## Overview

`XtranetBackend` (solution file `XtranetBackend.slnx`) is the backend for Xtranet, made up of two independently deployable ASP.NET Core projects targeting .NET 8. This file is the whole-solution entry point; per-project details live in each project's own `CLAUDE.md` where one exists.

## Solution structure

| Project | Status | Purpose |
|---|---|---|
| `IdentityService/` | Live, actively developed | Auth/identity service — see [`IdentityService/CLAUDE.md`](IdentityService/CLAUDE.md) for full architecture and conventions |
| `AdventureHubApi/` | New, bare scaffold | Future application API — see below |

## `IdentityService`

ASP.NET Core Identity + IdentityServer4 (legacy, not Duende) for auth, with a custom policy-based permission system on top. Serves both a JSON API (`/v0/*`, JWT bearer) and browser OIDC flows (cookie auth, MVC `Quickstart/` scaffolding). Full directory layout, naming conventions, and in-flight refactors are documented in [`IdentityService/CLAUDE.md`](IdentityService/CLAUDE.md) — don't duplicate that detail here.

## `AdventureHubApi`

**Architecture: Modular Monolith with Clean Architecture.** This is the chosen architectural style for this project — new code should be organized into self-contained modules (by business feature/domain), each internally structured in Clean Architecture layers (e.g. Domain, Application, Infrastructure, API/Presentation), with dependencies pointing inward and modules kept decoupled from one another.

Currently the project is an untouched `dotnet new webapi` scaffold: `net8.0`, only `Swashbuckle.AspNetCore` referenced, `Program.cs` wires up nothing beyond `AddControllers`/Swagger, and the only controller is the template's `WeatherForecastController`. No module/layer folder structure exists yet beyond `Controllers/` and `Properties/` — the modular monolith + Clean Architecture layout above is the target to build towards, not something already present in the code. Don't assume module/layer folders exist until they're actually added.

## Cross-project integration

There is currently no wired-up communication between `AdventureHubApi` and `IdentityService` (no shared project reference, no HTTP client, no shared contracts assembly). [`Docs/ACTIVITY_IDENTITY_INTEGRATION.md`](Docs/ACTIVITY_IDENTITY_INTEGRATION.md) is a reference doc — not a description of existing code — that lays out the intended pattern for a future module to authenticate/authorize against `IdentityService`:

- **Local JWT validation** — a module validates tokens issued by `IdentityService`'s IdentityServer4 offline, against the same `Authority`/`TokenValidationParameters` shape `IdentityService` uses on itself.
- **Live permission callback** — for authoritative, current authorization decisions, the module calls back into `IdentityService`'s `GET /v0/permissions/me/tenant/{tenantId}`, forwarding the caller's own bearer token (no service-to-service secret needed).

Use that doc as the starting point when `AdventureHubApi` (or any future module) first needs to talk to `IdentityService`.

## Repo-wide conventions

- **.NET 8** across all projects.
- Solution is defined in `XtranetBackend.slnx`.
- Each project has its own `Dockerfile` (independent containers, not a shared base image).
