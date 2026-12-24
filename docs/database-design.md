# MiniHelpdesk – Database Design

## 1. Compatibility & Standards

- **Database Name**: `MiniHelpdeskDB`
- **Target Engine**: SQL Server 2016 SP1/SP2 and later (tested directly on SQL Server 2016 SP2 `13.0.5026.0`).
- **Avoided Post-2016 Features**: Does **not** use `CREATE OR ALTER` or `STRING_AGG`. All stored procedures use `IF OBJECT_ID(...) IS NOT NULL DROP PROCEDURE ...; GO CREATE PROCEDURE ...`.
- **Idempotency**: All scripts (`001` through `005`) can be safely re-executed without duplicating data or failing on existing objects.

## 2. Entity-Relationship Diagram (ERD)

```mermaid
erDiagram
    Users ||--o{ Tickets : "creates (CreatedByUserId)"
    Users ||--o{ Tickets : "assigned to (AssignedUserId)"
    Users ||--o{ TicketComments : "writes"
    Users ||--o{ TicketHistory : "records"
    Categories ||--o{ Tickets : "classifies"
    Tickets ||--o{ TicketComments : "has"
    Tickets ||--o{ TicketHistory : "tracks"

    Users {
        INT Id PK
        NVARCHAR(150) FullName
        VARCHAR(255) Email UK
        VARCHAR(255) PasswordHash
        VARCHAR(30) Role
        BIT IsActive
        DATETIME2(3) CreatedAt
    }

    Categories {
        INT Id PK
        NVARCHAR(100) Name UK
        NVARCHAR(500) Description
        BIT IsActive
        DATETIME2(3) CreatedAt
    }

    TicketCodeSequences {
        INT Year PK
        INT LastNumber
    }

    Tickets {
        BIGINT Id PK
        VARCHAR(30) TicketCode UK
        NVARCHAR(200) Title
        NVARCHAR(MAX) Description
        INT CategoryId FK
        INT CreatedByUserId FK
        INT AssignedUserId FK
        TINYINT Priority
        TINYINT Status
        DATETIME2(3) CreatedAt
        DATETIME2(3) UpdatedAt
    }

    TicketComments {
        BIGINT Id PK
        BIGINT TicketId FK
        INT UserId FK
        NVARCHAR(2000) Content
        DATETIME2(3) CreatedAt
    }

    TicketHistory {
        BIGINT Id PK
        BIGINT TicketId FK
        INT UserId FK
        VARCHAR(50) Action
        NVARCHAR(500) OldValue
        NVARCHAR(500) NewValue
        DATETIME2(3) CreatedAt
    }
```

## 3. Data Types & Constraints

- `BIGINT` for `Tickets.Id`, `TicketComments.Id`, and `TicketHistory.Id` to support high ticket/audit volume.
- `DATETIME2(3)` storing UTC timestamps (`SYSUTCDATETIME()`).
- `NVARCHAR` for user-entered fields (`FullName`, `Title`, `Description`, `Content`, category names) ensuring full Unicode & Vietnamese compatibility.
- `VARCHAR` for normalized identifiers (`TicketCode`, `Email`, `Role`, `Action`).
- `TINYINT` with `CHECK` constraints for `Priority` (`1=Low, 2=Normal, 3=High, 4=Urgent`) and `Status` (`1=Open, 2=InProgress, 3=Resolved, 4=Closed`).
- Foreign key `FK_Tickets_Categories` uses `NO ACTION` on delete to prevent deleting referenced categories; deactivation (`IsActive = 0`) is enforced at the application and database levels.

## 4. Index Strategy

Indexes in `database/003_CreateIndexes.sql` are designed around real query predicates and sort orders without duplicating unique constraints (`UQ_Tickets_TicketCode`, `UQ_Users_Email`, `UQ_Categories_Name`):

| Table | Index | Purpose |
| --- | --- | --- |
| `Tickets` | `IX_Tickets_CreatedAt_Status_Priority` | Default descending list sort, date-range filters, and last-7-days dashboard queries |
| `Tickets` | `IX_Tickets_Status_Priority_CreatedAt` | Combined status + priority filters |
| `Tickets` | `IX_Tickets_Priority_CreatedAt` | Priority distribution reports and high-priority filtering |
| `Tickets` | `IX_Tickets_CategoryId_CreatedAt` | Category filter, category report, and reference counts |
| `Tickets` | `IX_Tickets_CreatedByUserId_CreatedAt` | Requester self-ticket scoping |
| `Tickets` | `IX_Tickets_AssignedUserId_Status_CreatedAt` | Agent queue scoping and agent performance aggregation |
| `TicketComments` | `IX_TicketComments_TicketId_CreatedAt` | Chronological comment retrieval per ticket |
| `TicketHistory` | `IX_TicketHistory_TicketId_CreatedAt` | Reverse-chronological audit trail per ticket |
| `Users` | `IX_Users_Role_IsActive` | Fast lookup of active assignable agents/admins |

## 5. Concurrency-Safe Ticket Code Generation

Ticket codes follow the human-readable yearly format `HD-YYYY-NNNNNN` (e.g., `HD-2026-000001`).

Instead of querying `MAX(Id)` in C# (which fails under concurrent requests), `sp_Ticket_Create` uses the dedicated `dbo.TicketCodeSequences` table inside a transaction with **`WITH (UPDLOCK, HOLDLOCK)`**:
1. Locks the row for the current UTC year.
2. Atomically increments `LastNumber` (or inserts `1` on a new year).
3. Formats `HD-{Year}-{6-digit padded number}` and inserts both the `Tickets` row and initial `TicketHistory` row atomically before committing.

## 6. Stored Procedures Catalog

| Procedure | Transactional | Purpose |
| --- | :---: | --- |
| `sp_Ticket_GetById` | No | Fetches single ticket with joined category, creator, and assignee details |
| `sp_Ticket_Create` | Yes | Generates concurrency-safe `TicketCode`, inserts ticket + `Created` (and optional `Assigned`) history |
| `sp_Ticket_Search` | No | Server-side search, filtering, role scoping, safe whitelisted sorting, and `OFFSET/FETCH` pagination |
| `sp_Ticket_Update` | Yes | Updates metadata and writes `Updated` / `PriorityChanged` history |
| `sp_Ticket_ChangeStatus` | Yes | Updates status and writes `StatusChanged` history |
| `sp_Ticket_ChangePriority` | Yes | Updates priority and writes `PriorityChanged` history |
| `sp_Ticket_Assign` | Yes | Assigns/unassigns agent and writes `Assigned` history |
| `sp_Ticket_GetHistory` | No | Returns reverse-chronological audit trail with actor names |
| `sp_Ticket_GetComments` | No | Returns chronological comments for a ticket |
| `sp_Ticket_AddComment` | Yes | Inserts comment and updates parent ticket's `UpdatedAt` |
| `sp_Dashboard_GetSummary` | No | Role-scoped KPI summary counts |
| `sp_Dashboard_GetCharts` | No | Returns 3 result sets: 7-day trend, status counts, priority counts |
| `sp_Report_TicketsByStatus` | No | Date-filtered status distribution |
| `sp_Report_TicketsByPriority` | No | Date-filtered priority distribution |
| `sp_Report_TicketsByCategory` | No | Date-filtered category distribution |
| `sp_Report_AgentPerformance` | No | Date-filtered per-agent workload breakdown |
| `sp_Report_ExportTickets` | No | Filtered rows for server-side CSV generation |
| `sp_Ticket_GetPendingSlaEscalations` | No | Queries active overdue tickets awaiting SLA escalation |
| `sp_Ticket_MarkSlaEscalated` | Yes | Atomically sets `SlaEscalatedAt` and appends `SlaEscalated` history |
| `sp_Attachment_Create` | Yes | Persists attachment metadata + `AttachmentAdded` history |
| `sp_Attachment_GetByTicket` | No | Lists ticket attachments with uploader details |
| `sp_Attachment_Delete` | Yes | Deletes attachment row + writes `AttachmentRemoved` history |

### Enterprise Tables Added in `006_EnterpriseFeatures.sql`
- `dbo.Tickets`: adds `SlaDueAt DATETIME2(3)` and `SlaEscalatedAt DATETIME2(3)` plus composite index `IX_Tickets_SlaDueAt_Status`.
- `dbo.TicketAttachments`: stores sanitized original filename, randomized `StoredFileName`, MIME type, byte size, SHA-256 digest, and virus-scan status.
- `dbo.RefreshTokens`: stores SHA-256 refresh token hashes, `FamilyId` for rotation/reuse detection, expiry, and revocation metadata.
- `dbo.RevokedAccessTokens`: server-side JWT `jti` revocation list indexed by `ExpiresAt` for automatic cleanup.
- `dbo.NotificationLogs`: audit trail of email deliveries (`TicketAssigned`, `CommentAdded`, `SlaOverdueEscalation`) across `Log`, `Smtp`, and `SendGrid` providers.

## 7. Pagination & Transaction Handling

- **Pagination**: Both `RequestValidator` (application layer) and `sp_Ticket_Search` (database layer) validate/clamp `PageNumber >= 1` and `PageSize` in `1..100`. Sorting uses parameterized `CASE` expressions against a strict whitelist of column names, preventing SQL injection while executing `OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY` entirely in SQL Server.
- **Transactions**: Every write procedure sets `SET XACT_ABORT ON`, wraps writes + `TicketHistory` inserts inside `BEGIN TRY ... BEGIN TRANSACTION ... COMMIT TRANSACTION ... END TRY BEGIN CATCH IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION; THROW; END CATCH`.
