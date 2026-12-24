# MiniHelpdesk – Support Ticket Management System

A lightweight, production-structured **Support Ticket Management System** built with **ASP.NET Core Web API (.NET 10 LTS)**, **Dapper**, **SQL Server (2016+)**, **Bootstrap 5**, and **Vanilla JavaScript (ES6+)**.

Designed as a clean full-stack .NET portfolio application showcasing practical Clean Architecture, database-first T-SQL Stored Procedures, server-side pagination, JWT + HttpOnly cookie authentication, role-based access control (RBAC), CSV formula-injection protection, automated xUnit tests, and Docker/GitLab CI delivery.

---

## Main Features

- **Role-Based Access Control (Admin, Agent, Requester)** enforced server-side on every endpoint and database query.
- **Enterprise Session Security (Refresh Tokens & Server-Side Revocation)**:
  - Short-lived JWT Access Tokens + rotating 7-day Refresh Tokens (`HttpOnly`, `SameSite=Strict` cookies + Bearer API support) with SHA-256 hash storage and **token-reuse family revocation**.
  - Server-side `RevokedAccessTokens` (`jti`) list immediately invalidates logged-out or revoked JWTs before expiration; supports "Sign Out All Devices" and Admin forced session revocation.
- **Live SQL Dashboard**: 8 real-time KPI cards (Total, Open, In Progress, Resolved, Closed, High/Urgent, **SLA Overdue**, Last 7 Days) and 3 interactive Chart.js charts.
- **Full Ticket Workflow + SLA Escalation**:
  - Concurrency-safe yearly ticket code generation (`HD-2026-000001`) using SQL Server `UPDLOCK, HOLDLOCK` sequences.
  - Automatic priority-based **SLA Due Dates** (`Urgent: 4h`, `High: 8h`, `Normal: 24h`, `Low: 72h`), visual SLA status badges (`On Track`, `At Risk`, `Overdue`, `SLA Met`), and an automated **`SlaEscalationBackgroundService`** worker that escalates overdue tickets transactionally and notifies agents/admins.
  - Database-level search, multi-filter (Status, Priority, Category, Date Range, Overdue SLA), safe whitelisted sorting, and `OFFSET/FETCH` server-side pagination.
  - Status workflow transition enforcement, priority management, and Admin agent assignment.
  - **File Attachments** with extension, MIME type, file size (10 MB max), **magic-byte signature verification**, randomized storage outside `wwwroot`, and a pluggable **Virus-Scan Hook** (`BasicSignature` with EICAR detection for local dev/testing, or `ClamAv` TCP `INSTREAM` daemon for production).
  - Threaded comments and transactional **Audit History** tracking every creation, edit, status/priority change, assignment, attachment, and SLA escalation.
- **Email Notifications (SMTP / SendGrid / Log)**: Dispatches formatted emails on ticket assignment, new comments, and overdue SLA escalations with resilient delivery logging (`NotificationLogs`).
- **Category Management (Admin)**: Create, edit, and activate/deactivate categories (referential integrity prevents deleting categories referenced by tickets).
- **User Management (Admin)**: Create, edit, assign roles, revoke active sessions, and activate/deactivate users with BCrypt password hashing.
- **Reports & Safe CSV Export (Admin)**: Date-range filtered reports by Status, Priority, Category, and Agent Workload, plus RFC 4180 CSV export with formula-injection protection.
- **Interactive Swagger / OpenAPI Documentation** at `/swagger`.

---

## Technology Stack

| Layer | Technologies |
| --- | --- |
| **Backend** | ASP.NET Core Web API, .NET 10 LTS, C#, JWT Bearer Auth + HttpOnly Cookie, Swashbuckle Swagger/OpenAPI, ProblemDetails |
| **Data Access** | Dapper, Microsoft.Data.SqlClient, SQL Server 2016+ Stored Procedures & Parameterized SQL (No Entity Framework Core) |
| **Frontend** | HTML5, CSS3, Bootstrap 5, Bootstrap Icons, Vanilla JavaScript (ES6 Modules), Fetch API, Chart.js (served via `wwwroot`, no Node.js build required) |
| **Security** | BCrypt.Net-Next, HttpOnly SameSite=Strict cookies, RBAC, XSS HTML escaping, CSV formula neutralization, restricted CORS |
| **Testing** | xUnit, Moq, FluentAssertions, Microsoft.AspNetCore.Mvc.Testing (real SQL Server integration database) |
| **DevOps** | Local-first workflow, optional Dockerfile & Docker Compose, GitLab CI (`.gitlab-ci.yml`) |

---

## Architecture Diagram

```mermaid
flowchart TD
    UI["Frontend (wwwroot: Bootstrap 5 + Vanilla ES6 JS + Chart.js)"]
    API["MiniHelpdesk.API (Thin Controllers, JWT Auth, ProblemDetails, Swagger)"]
    APP["MiniHelpdesk.Application (Services, DTOs, Validators, CSV Exporter)"]
    DOM["MiniHelpdesk.Domain (Entities, Enums, Transition & Auth Rules)"]
    INF["MiniHelpdesk.Infrastructure (Dapper Repositories, SqlConnectionFactory)"]
    DB[("SQL Server 2016+ (MiniHelpdeskDB + Stored Procedures)")]

    UI -->|Fetch API + HttpOnly Cookie| API
    API --> APP
    API --> INF
    INF --> APP
    INF --> DOM
    APP --> DOM
    INF -->|Dapper + Stored Procedures| DB
```

See [docs/architecture.md](docs/architecture.md) for detailed layer responsibilities and request lifecycle diagrams.

---

## Database ERD

```mermaid
erDiagram
    Users ||--o{ Tickets : "creates"
    Users ||--o{ Tickets : "assigned to"
    Users ||--o{ TicketComments : "writes"
    Users ||--o{ TicketHistory : "records"
    Categories ||--o{ Tickets : "classifies"
    Tickets ||--o{ TicketComments : "has"
    Tickets ||--o{ TicketHistory : "tracks"
```

See [docs/database-design.md](docs/database-design.md) for full column types, constraints, index strategy, concurrency-safe code sequence, and all 17 Stored Procedures.

---

## API Endpoint Overview

Base route: `/api/v1` (Full request/response docs in [docs/api-documentation.md](docs/api-documentation.md))

| Area | Endpoints |
| --- | --- |
| **Auth** | `POST /auth/login`, `POST /auth/refresh`, `POST /auth/logout`, `POST /auth/revoke-all`, `POST /auth/change-password`, `GET /auth/me` |
| **Dashboard** | `GET /dashboard/summary`, `GET /dashboard/charts` |
| **Tickets** | `GET /tickets`, `GET /tickets/{id}`, `POST /tickets`, `PUT /tickets/{id}`, `PATCH /tickets/{id}/status`, `PATCH /tickets/{id}/priority`, `PATCH /tickets/{id}/assign`, `GET /tickets/{id}/history`, `GET /tickets/{id}/comments`, `POST /tickets/{id}/comments` |
| **Attachments** | `GET /tickets/{id}/attachments`, `POST /tickets/{id}/attachments`, `POST /tickets/{id}/attachments/batch`, `GET /tickets/{id}/attachments/{attId}/preview`, `GET /tickets/{id}/attachments/{attId}/download`, `DELETE /tickets/{id}/attachments/{attId}` |
| **SLA** | `POST /sla/run-escalations` *(Admin manual trigger; also runs automatically via `SlaEscalationBackgroundService`)* |
| **Categories** | `GET /categories`, `POST /categories`, `PUT /categories/{id}`, `PATCH /categories/{id}/active` |
| **Users** | `GET /users`, `POST /users`, `PUT /users/{id}`, `PATCH /users/{id}/active`, `POST /users/{id}/revoke-sessions` |
| **Reports** | `GET /reports/tickets-by-status`, `GET /reports/tickets-by-priority`, `GET /reports/tickets-by-category`, `GET /reports/agent-performance`, `GET /reports/export-csv` |

---

## Screenshots

| Login | Dashboard |
| :---: | :---: |
| ![Login Screen](docs/screenshots/01-login.png) | ![Dashboard](docs/screenshots/02-dashboard.png) |

| Ticket Management | Ticket Detail & Audit Trail |
| :---: | :---: |
| ![Tickets List](docs/screenshots/03-tickets.png) | ![Ticket Detail](docs/screenshots/04-ticket-detail.png) |

| Reports & CSV Export | Swagger OpenAPI |
| :---: | :---: |
| ![Reports](docs/screenshots/05-reports.png) | ![Swagger UI](docs/screenshots/06-swagger.png) |

---

## Local Installation & Setup

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- SQL Server 2016 or later (Express, Developer, Standard, or LocalDB)
- `sqlcmd` (optional, or SQL Server Management Studio)

### 1. Initialize SQL Server Database
Run the idempotent scripts in order against your SQL Server instance:

```powershell
sqlcmd -S localhost -E -b -i database/001_CreateDatabase.sql
sqlcmd -S localhost -E -d MiniHelpdeskDB -b -i database/002_CreateTables.sql
sqlcmd -S localhost -E -d MiniHelpdeskDB -b -i database/003_CreateIndexes.sql
sqlcmd -S localhost -E -d MiniHelpdeskDB -b -i database/004_CreateStoredProcedures.sql
sqlcmd -S localhost -E -d MiniHelpdeskDB -b -i database/005_SeedData.sql
sqlcmd -S localhost -E -d MiniHelpdeskDB -b -i database/006_EnterpriseFeatures.sql
sqlcmd -S localhost -E -d MiniHelpdeskDB -b -i database/007_CommentReplies.sql
```

### 2. Configure Application Settings
Copy the example development config and set your local SQL Server connection string and a random 32+ character JWT signing key:

```powershell
Copy-Item src/MiniHelpdesk.API/appsettings.Development.json.example src/MiniHelpdesk.API/appsettings.Development.json
```

> `appsettings.Development.json` is listed in `.gitignore` and must never be committed with real credentials or secrets. Alternatively, use `.NET User Secrets` (`dotnet user-secrets`) or environment variables (`ConnectionStrings__DefaultConnection`, `Jwt__Key`).

### 3. Run the Application
```powershell
dotnet restore MiniHelpdesk.sln
dotnet run --project src/MiniHelpdesk.API
```

Open:
- **Web Application**: `http://localhost:5080`
- **Swagger UI**: `http://localhost:5080/swagger`

---

## Development-Only Demo Credentials

Seeded by `database/005_SeedData.sql` with BCrypt (work factor 11) hashes. **For local development/demo only—change or disable before any production deployment.**

| Role | Email | Password |
| --- | --- | --- |
| **Admin** | `admin@minihelpdesk.local` | `Admin@123!` |
| **Agent** | `agent@minihelpdesk.local` | `Agent@123!` |
| **Agent 2** | `agent2@minihelpdesk.local` | `Agent@123!` |
| **Requester** | `requester@minihelpdesk.local` | `Requester@123!` |
| **Requester 2** | `requester2@minihelpdesk.local` | `Requester@123!` |

---

## Running Automated Tests

### Unit Tests (No Database Required)
```powershell
dotnet test tests/MiniHelpdesk.UnitTests/MiniHelpdesk.UnitTests.csproj
```

### Integration Tests (Dedicated SQL Server Test Database)
Integration tests run against an isolated `MiniHelpdeskDB_Test` database (never touching `MiniHelpdeskDB`) and automatically apply `002`–`005` scripts before executing end-to-end HTTP tests:

```powershell
# Default local Windows-auth SQL Server (localhost):
dotnet test tests/MiniHelpdesk.IntegrationTests/MiniHelpdesk.IntegrationTests.csproj

# Or specify a custom SQL Server connection string:
$env:MINIHELPDESK_TEST_CONNECTION = "Server=localhost;Database=MiniHelpdeskDB_Test;User Id=sa;Password=YourPassword;TrustServerCertificate=True;"
dotnet test tests/MiniHelpdesk.IntegrationTests/MiniHelpdesk.IntegrationTests.csproj
```

---

## Optional Docker Deployment

Docker is **not required** for local development. To run via Docker Compose:

```powershell
Copy-Item .env.example .env
# Edit .env with strong SQL_SA_PASSWORD and JWT_KEY values
docker compose up -d --build
```

Then initialize the SQL Server container database:
```powershell
docker exec -i minihelpdesk-sqlserver /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$env:SQL_SA_PASSWORD" -C -i /scripts/001_CreateDatabase.sql
docker exec -i minihelpdesk-sqlserver /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$env:SQL_SA_PASSWORD" -C -d MiniHelpdeskDB -i /scripts/002_CreateTables.sql
docker exec -i minihelpdesk-sqlserver /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$env:SQL_SA_PASSWORD" -C -d MiniHelpdeskDB -i /scripts/003_CreateIndexes.sql
docker exec -i minihelpdesk-sqlserver /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$env:SQL_SA_PASSWORD" -C -d MiniHelpdeskDB -i /scripts/004_CreateStoredProcedures.sql
docker exec -i minihelpdesk-sqlserver /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$env:SQL_SA_PASSWORD" -C -d MiniHelpdeskDB -i /scripts/005_SeedData.sql
```

---

## Security Considerations

- **Password Storage**: BCrypt (`BCrypt.Net-Next`, cost factor 11); password hashes are never returned in DTOs or logged.
- **XSS-Resistant Token Handling**: Browser UI authenticates via `HttpOnly`, `SameSite=Strict` cookies (`Secure` on HTTPS), avoiding `localStorage` token storage. All user-generated text is HTML-escaped before rendering.
- **SQL Injection Prevention**: 100% parameterized Dapper calls and Stored Procedures with whitelisted sort columns.
- **Broken Access Control & Mass Assignment**: Explicit request DTOs, controller `[Authorize(Roles = ...)]`, service-level ownership verification, and SQL-level role scoping.
- **CSV Formula Injection**: Cells starting with `=`, `+`, `-`, `@`, tab, or carriage return are neutralized prior to RFC 4180 quoting.
- **Error Handling**: Centralized `GlobalExceptionHandler` emits RFC 7807 `ProblemDetails` without leaking stack traces, SQL queries, or connection strings.

---

## Project Folder Structure

```text
minihelpdesk/
├── MiniHelpdesk.sln
├── .gitignore
├── .gitlab-ci.yml
├── .env.example
├── Dockerfile
├── docker-compose.yml
├── README.md
├── database/
│   ├── 001_CreateDatabase.sql
│   ├── 002_CreateTables.sql
│   ├── 003_CreateIndexes.sql
│   ├── 004_CreateStoredProcedures.sql
│   └── 005_SeedData.sql
├── docs/
│   ├── architecture.md
│   ├── database-design.md
│   ├── api-documentation.md
│   ├── demo-guide.md
│   └── screenshots/
├── src/
│   ├── MiniHelpdesk.Domain/
│   ├── MiniHelpdesk.Application/
│   ├── MiniHelpdesk.Infrastructure/
│   └── MiniHelpdesk.API/
│       └── wwwroot/
└── tests/
    ├── MiniHelpdesk.UnitTests/
    └── MiniHelpdesk.IntegrationTests/
```

---

## Demo Walkthrough

See [docs/demo-guide.md](docs/demo-guide.md) for a step-by-step 3–5 minute client demonstration script.
