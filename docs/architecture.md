# MiniHelpdesk – Software Architecture

## 1. Architectural Overview

MiniHelpdesk follows a **lightweight Clean Architecture** organized into four focused projects with strict inward dependency flow. There are no unnecessary abstractions (no MediatR, CQRS buses, or Entity Framework Core); business rules live cleanly in Domain and Application services, while Infrastructure executes parameterized SQL and Stored Procedures through Dapper.

```mermaid
flowchart TD
    UI["Frontend (wwwroot: Bootstrap 5 + Vanilla ES6 JS + Chart.js)"]
    API["MiniHelpdesk.API<br/>(Controllers, JWT Auth, ProblemDetails Middleware, Swagger)"]
    APP["MiniHelpdesk.Application<br/>(Services, DTOs, Validators, Interfaces, CSV Exporter)"]
    DOM["MiniHelpdesk.Domain<br/>(Entities, Enums, Status Transitions, Authorization Rules)"]
    INF["MiniHelpdesk.Infrastructure<br/>(Dapper Repositories, SqlConnectionFactory)"]
    DB[("SQL Server 2016+<br/>MiniHelpdeskDB + Stored Procedures")]

    UI -->|Fetch API + HttpOnly Cookie| API
    API --> APP
    API --> INF
    INF --> APP
    INF --> DOM
    APP --> DOM
    INF -->|Dapper + Microsoft.Data.SqlClient| DB
```

## 2. Project Responsibilities

| Layer | Project | Responsibilities |
| --- | --- | --- |
| **Domain** | `MiniHelpdesk.Domain` | Core entities (`User`, `Category`, `Ticket`, `TicketComment`, `TicketHistory`), enums (`TicketPriority`, `TicketStatus`, `UserRoles`), status workflow transition rules (`TicketStatusTransitions`), role authorization rules (`TicketAuthorizationRules`), and domain exception hierarchy. Zero external dependencies. |
| **Application** | `MiniHelpdesk.Application` | Use-case services (`AuthService`, `DashboardService`, `TicketService`, `CategoryService`, `UserService`, `ReportService`), request/response DTOs, repository interfaces, input validation (`RequestValidator`), BCrypt `PasswordHasher`, and formula-safe `CsvExporter`. |
| **Infrastructure** | `MiniHelpdesk.Infrastructure` | `SqlConnectionFactory` (`Microsoft.Data.SqlClient`) and Dapper repository implementations invoking SQL Server Stored Procedures and parameterized SQL queries. |
| **Presentation / Host** | `MiniHelpdesk.API` | Thin REST controllers under `/api/v1`, JWT Bearer authentication & HttpOnly cookie support, RBAC enforcement, centralized `GlobalExceptionHandler` emitting RFC 7807 `ProblemDetails`, Swagger/OpenAPI configuration, and static hosting for `wwwroot`. |

## 3. API Request Lifecycle

```mermaid
sequenceDiagram
    participant Client as Browser / REST Client
    participant MW as Exception & Security Headers MW
    participant Auth as JWT Auth Middleware
    participant Ctrl as Thin API Controller
    participant Svc as Application Service
    participant Repo as Dapper Repository
    participant SQL as SQL Server (Stored Proc)

    Client->>MW: HTTP Request (/api/v1/...)
    MW->>Auth: Validate Bearer header or HttpOnly cookie
    Auth->>Ctrl: ClaimsPrincipal + CurrentUserContext
    Ctrl->>Svc: Delegate request DTO
    Svc->>Svc: Validate inputs & enforce domain/RBAC rules
    Svc->>Repo: Call repository interface
    Repo->>SQL: Execute parameterized Stored Procedure
    SQL-->>Repo: Result set(s)
    Repo-->>Svc: Mapped DTOs
    Svc-->>Ctrl: Result or Domain Exception
    Ctrl-->>MW: 200 / 201 / 204 or Exception
    MW-->>Client: JSON response or RFC 7807 ProblemDetails
```

## 4. Dapper Data Access Strategy

- **Stored Procedures** power all ticket mutations, multi-filter searches, pagination, dashboard aggregations, and analytics reports.
- **Multi-Result-Set Queries (`QueryMultipleAsync`)** fetch both `TotalCount` and paginated ticket rows in a single round-trip (`sp_Ticket_Search`), as well as all three dashboard charts in one call (`sp_Dashboard_GetCharts`).
- **Strict Parameterization**: All dynamic values are passed as Dapper parameters—zero string concatenation in SQL.
- **No Entity Framework Core**: Keeps runtime overhead minimal, SQL execution plans transparent, and T-SQL tuning straightforward.

## 5. Authentication and Authorization

### Dual-Mode JWT Authentication
1. **Browser Clients (`wwwroot`)**: `POST /api/v1/auth/login` sets a signed JWT inside an **`HttpOnly`**, **`SameSite=Strict`** cookie (`Secure` automatically enabled over HTTPS). Frontend `fetch()` calls send `credentials: 'same-origin'` without ever storing tokens in `localStorage`, protecting tokens from XSS exfiltration.
2. **REST API / Swagger / Automated Tests**: The same login response returns `{ accessToken, tokenType, expiresAtUtc, user }` so API consumers can send `Authorization: Bearer <token>`.
3. **`JwtBearerEvents.OnMessageReceived`** automatically falls back to reading the `mh_access_token` cookie when no `Authorization` header is present.

### Server-Side Role-Based Access Control (RBAC)
Permissions are enforced at **two server-side layers**:
- ASP.NET Core `[Authorize(Roles = ...)]` attributes on controllers/actions.
- Resource-level ownership and scope checks inside `TicketAuthorizationRules` and SQL stored procedures (`@ScopeUserId`, `@ScopeRole`).

| Capability | Admin | Agent | Requester |
| --- | :---: | :---: | :---: |
| Create ticket | Yes | Yes | Yes |
| View tickets | All | Assigned, Unassigned, or Self-created | Own only |
| Edit ticket details | Any | Accessible (non-Closed) | Own (Open only, cannot change priority) |
| Change status / priority | Any (can reopen Closed) | Accessible (cannot reopen Closed) | No |
| Assign / reassign agent | Yes | No | No |
| Add & view comments / history | All | Accessible tickets | Own tickets |
| Manage categories & users | Yes | No | No |
| View reports & export CSV | Yes | No | No |
