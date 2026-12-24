/*
    MiniHelpdesk - 006_EnterpriseFeatures.sql
    Idempotently adds schema objects and stored procedures for:
      1. Ticket File Attachments (with virus-scan status metadata)
      2. SLA Due Dates & Automated Overdue Escalation
      3. Email Notification Audit Log
      4. Refresh Tokens (with rotation family tracking) & Server-Side Access Token Revocation List

    Compatible with SQL Server 2016 and later (no CREATE OR ALTER or STRING_AGG).
*/
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- ============================================================================
-- 1. SLA Columns on dbo.Tickets
-- ============================================================================
IF COL_LENGTH(N'dbo.Tickets', N'SlaDueAt') IS NULL
BEGIN
    ALTER TABLE dbo.Tickets ADD SlaDueAt DATETIME2(3) NULL;
END
GO

IF COL_LENGTH(N'dbo.Tickets', N'SlaEscalatedAt') IS NULL
BEGIN
    ALTER TABLE dbo.Tickets ADD SlaEscalatedAt DATETIME2(3) NULL;
END
GO

-- Backfill SlaDueAt for existing tickets based on Priority (Urgent 4h, High 8h, Normal 24h, Low 72h)
UPDATE dbo.Tickets
SET SlaDueAt = CASE Priority
    WHEN 4 THEN DATEADD(HOUR, 4, CreatedAt)
    WHEN 3 THEN DATEADD(HOUR, 8, CreatedAt)
    WHEN 2 THEN DATEADD(HOUR, 24, CreatedAt)
    ELSE DATEADD(HOUR, 72, CreatedAt)
END
WHERE SlaDueAt IS NULL;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Tickets_SlaDueAt_Status'
      AND object_id = OBJECT_ID(N'dbo.Tickets')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_Tickets_SlaDueAt_Status
        ON dbo.Tickets (Status, SlaDueAt, SlaEscalatedAt)
        INCLUDE (TicketCode, Title, Priority, AssignedUserId, CreatedByUserId);
END
GO

-- ============================================================================
-- 2. Ticket Attachments Table
-- ============================================================================
IF OBJECT_ID(N'dbo.TicketAttachments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.TicketAttachments
    (
        Id                BIGINT IDENTITY(1,1) NOT NULL,
        TicketId          BIGINT               NOT NULL,
        UploadedByUserId  INT                  NOT NULL,
        OriginalFileName  NVARCHAR(255)        NOT NULL,
        StoredFileName    VARCHAR(100)         NOT NULL,
        ContentType       VARCHAR(150)         NOT NULL,
        FileSizeBytes     BIGINT               NOT NULL,
        Sha256Hash        VARCHAR(64)          NOT NULL,
        VirusScanStatus   VARCHAR(30)          NOT NULL CONSTRAINT DF_TicketAttachments_VirusScanStatus DEFAULT ('Clean'),
        CreatedAt         DATETIME2(3)         NOT NULL CONSTRAINT DF_TicketAttachments_CreatedAt DEFAULT (SYSUTCDATETIME()),

        CONSTRAINT PK_TicketAttachments PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT UQ_TicketAttachments_StoredFileName UNIQUE (StoredFileName),
        CONSTRAINT FK_TicketAttachments_Tickets FOREIGN KEY (TicketId) REFERENCES dbo.Tickets (Id),
        CONSTRAINT FK_TicketAttachments_Users FOREIGN KEY (UploadedByUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT CK_TicketAttachments_Size CHECK (FileSizeBytes > 0)
    );
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_TicketAttachments_TicketId_CreatedAt'
      AND object_id = OBJECT_ID(N'dbo.TicketAttachments')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_TicketAttachments_TicketId_CreatedAt
        ON dbo.TicketAttachments (TicketId, CreatedAt DESC)
        INCLUDE (OriginalFileName, ContentType, FileSizeBytes, UploadedByUserId);
END
GO

-- ============================================================================
-- 3. Refresh Tokens & Server-Side Access Token Revocation Tables
-- ============================================================================
IF OBJECT_ID(N'dbo.RefreshTokens', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RefreshTokens
    (
        Id                  BIGINT IDENTITY(1,1) NOT NULL,
        UserId              INT                  NOT NULL,
        TokenHash           VARCHAR(64)          NOT NULL,
        FamilyId            UNIQUEIDENTIFIER     NOT NULL,
        ExpiresAt           DATETIME2(3)         NOT NULL,
        CreatedAt           DATETIME2(3)         NOT NULL CONSTRAINT DF_RefreshTokens_CreatedAt DEFAULT (SYSUTCDATETIME()),
        RevokedAt           DATETIME2(3)         NULL,
        ReplacedByTokenHash VARCHAR(64)          NULL,
        RevokedReason       NVARCHAR(200)        NULL,

        CONSTRAINT PK_RefreshTokens PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT UQ_RefreshTokens_TokenHash UNIQUE (TokenHash),
        CONSTRAINT FK_RefreshTokens_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_RefreshTokens_UserId_RevokedAt'
      AND object_id = OBJECT_ID(N'dbo.RefreshTokens')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_RefreshTokens_UserId_RevokedAt
        ON dbo.RefreshTokens (UserId, RevokedAt, ExpiresAt);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_RefreshTokens_FamilyId'
      AND object_id = OBJECT_ID(N'dbo.RefreshTokens')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_RefreshTokens_FamilyId
        ON dbo.RefreshTokens (FamilyId)
        INCLUDE (RevokedAt);
END
GO

IF OBJECT_ID(N'dbo.RevokedAccessTokens', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RevokedAccessTokens
    (
        Jti        VARCHAR(64)   NOT NULL,
        UserId     INT           NOT NULL,
        ExpiresAt  DATETIME2(3)  NOT NULL,
        RevokedAt  DATETIME2(3)  NOT NULL CONSTRAINT DF_RevokedAccessTokens_RevokedAt DEFAULT (SYSUTCDATETIME()),
        Reason     NVARCHAR(200) NULL,

        CONSTRAINT PK_RevokedAccessTokens PRIMARY KEY CLUSTERED (Jti),
        CONSTRAINT FK_RevokedAccessTokens_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_RevokedAccessTokens_ExpiresAt'
      AND object_id = OBJECT_ID(N'dbo.RevokedAccessTokens')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_RevokedAccessTokens_ExpiresAt
        ON dbo.RevokedAccessTokens (ExpiresAt);
END
GO

-- ============================================================================
-- 4. Email Notification Audit Log Table
-- ============================================================================
IF OBJECT_ID(N'dbo.NotificationLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.NotificationLogs
    (
        Id              BIGINT IDENTITY(1,1) NOT NULL,
        TicketId        BIGINT               NULL,
        RecipientEmail  VARCHAR(255)         NOT NULL,
        NotificationType VARCHAR(50)         NOT NULL,
        Provider        VARCHAR(30)          NOT NULL,
        Subject         NVARCHAR(300)        NOT NULL,
        Status          VARCHAR(30)          NOT NULL,
        ErrorMessage    NVARCHAR(1000)       NULL,
        CreatedAt       DATETIME2(3)         NOT NULL CONSTRAINT DF_NotificationLogs_CreatedAt DEFAULT (SYSUTCDATETIME()),

        CONSTRAINT PK_NotificationLogs PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT FK_NotificationLogs_Tickets FOREIGN KEY (TicketId) REFERENCES dbo.Tickets (Id)
    );
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_NotificationLogs_TicketId_CreatedAt'
      AND object_id = OBJECT_ID(N'dbo.NotificationLogs')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_NotificationLogs_TicketId_CreatedAt
        ON dbo.NotificationLogs (TicketId, CreatedAt DESC);
END
GO

-- ============================================================================
-- 5. Updated Core Ticket & Dashboard Procedures (SLA-aware)
-- ============================================================================
IF OBJECT_ID(N'dbo.sp_Ticket_GetById', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Ticket_GetById;
GO

CREATE PROCEDURE dbo.sp_Ticket_GetById
    @Id BIGINT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        t.Id,
        t.TicketCode,
        t.Title,
        t.Description,
        t.CategoryId,
        c.Name AS CategoryName,
        t.CreatedByUserId,
        cu.FullName AS CreatedByName,
        cu.Email AS CreatedByEmail,
        t.AssignedUserId,
        au.FullName AS AssignedUserName,
        au.Email AS AssignedUserEmail,
        t.Priority,
        t.Status,
        t.SlaDueAt,
        t.SlaEscalatedAt,
        t.CreatedAt,
        t.UpdatedAt
    FROM dbo.Tickets AS t
    INNER JOIN dbo.Categories AS c ON c.Id = t.CategoryId
    INNER JOIN dbo.Users AS cu ON cu.Id = t.CreatedByUserId
    LEFT JOIN dbo.Users AS au ON au.Id = t.AssignedUserId
    WHERE t.Id = @Id;
END
GO

IF OBJECT_ID(N'dbo.sp_Ticket_Create', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Ticket_Create;
GO

CREATE PROCEDURE dbo.sp_Ticket_Create
    @Title           NVARCHAR(200),
    @Description     NVARCHAR(MAX),
    @CategoryId      INT,
    @CreatedByUserId INT,
    @AssignedUserId  INT = NULL,
    @Priority        TINYINT = 2,
    @SlaDueAt        DATETIME2(3) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @Year INT = YEAR(@Now);
    DECLARE @NextNumber INT;
    DECLARE @TicketCode VARCHAR(30);
    DECLARE @NewTicketId BIGINT;

    IF @SlaDueAt IS NULL
    BEGIN
        SET @SlaDueAt = CASE @Priority
            WHEN 4 THEN DATEADD(HOUR, 4, @Now)
            WHEN 3 THEN DATEADD(HOUR, 8, @Now)
            WHEN 2 THEN DATEADD(HOUR, 24, @Now)
            ELSE DATEADD(HOUR, 72, @Now)
        END;
    END

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Id = @CategoryId AND IsActive = 1)
            THROW 50001, N'Selected category does not exist or is inactive.', 1;

        IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Id = @CreatedByUserId AND IsActive = 1)
            THROW 50002, N'Creator user does not exist or is inactive.', 1;

        IF @AssignedUserId IS NOT NULL
           AND NOT EXISTS (
               SELECT 1 FROM dbo.Users
               WHERE Id = @AssignedUserId AND IsActive = 1 AND Role IN ('Admin', 'Agent')
           )
            THROW 50003, N'Assigned user must be an active Admin or Agent.', 1;

        IF NOT EXISTS (SELECT 1 FROM dbo.TicketCodeSequences WITH (UPDLOCK, HOLDLOCK) WHERE [Year] = @Year)
        BEGIN
            INSERT INTO dbo.TicketCodeSequences ([Year], LastNumber) VALUES (@Year, 1);
            SET @NextNumber = 1;
        END
        ELSE
        BEGIN
            UPDATE dbo.TicketCodeSequences WITH (UPDLOCK, HOLDLOCK)
            SET @NextNumber = LastNumber + 1,
                LastNumber = LastNumber + 1
            WHERE [Year] = @Year;
        END

        SET @TicketCode = CONCAT(
            'HD-',
            CAST(@Year AS VARCHAR(4)),
            '-',
            RIGHT('000000' + CAST(@NextNumber AS VARCHAR(10)), 6)
        );

        INSERT INTO dbo.Tickets
        (
            TicketCode, Title, Description, CategoryId, CreatedByUserId, AssignedUserId,
            Priority, Status, SlaDueAt, SlaEscalatedAt, CreatedAt, UpdatedAt
        )
        VALUES
        (
            @TicketCode, @Title, @Description, @CategoryId, @CreatedByUserId, @AssignedUserId,
            @Priority, 1, @SlaDueAt, NULL, @Now, @Now
        );

        SET @NewTicketId = SCOPE_IDENTITY();

        INSERT INTO dbo.TicketHistory (TicketId, UserId, Action, OldValue, NewValue, CreatedAt)
        VALUES (@NewTicketId, @CreatedByUserId, 'Created', NULL, CONCAT(N'Ticket ', @TicketCode, N' created'), @Now);

        IF @AssignedUserId IS NOT NULL
        BEGIN
            DECLARE @AssigneeName NVARCHAR(150);
            SELECT @AssigneeName = FullName FROM dbo.Users WHERE Id = @AssignedUserId;

            INSERT INTO dbo.TicketHistory (TicketId, UserId, Action, OldValue, NewValue, CreatedAt)
            VALUES (@NewTicketId, @CreatedByUserId, 'Assigned', N'Unassigned', @AssigneeName, @Now);
        END

        COMMIT TRANSACTION;

        EXEC dbo.sp_Ticket_GetById @Id = @NewTicketId;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

IF OBJECT_ID(N'dbo.sp_Ticket_Search', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Ticket_Search;
GO

CREATE PROCEDURE dbo.sp_Ticket_Search
    @PageNumber      INT = 1,
    @PageSize        INT = 10,
    @Keyword         NVARCHAR(200) = NULL,
    @Status          TINYINT = NULL,
    @Priority        TINYINT = NULL,
    @CategoryId      INT = NULL,
    @AssignedUserId  INT = NULL,
    @DateFrom        DATETIME2(3) = NULL,
    @DateTo          DATETIME2(3) = NULL,
    @OnlyOverdue     BIT = NULL,
    @SortBy          VARCHAR(30) = 'createdAt',
    @SortDir         VARCHAR(4) = 'desc',
    @ScopeUserId     INT = NULL,
    @ScopeRole       VARCHAR(30) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @PageNumber IS NULL OR @PageNumber < 1 SET @PageNumber = 1;
    IF @PageSize IS NULL OR @PageSize < 1 SET @PageSize = 10;
    IF @PageSize > 100 SET @PageSize = 100;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @Offset INT = (@PageNumber - 1) * @PageSize;
    DECLARE @SearchPattern NVARCHAR(204) = NULL;

    IF @Keyword IS NOT NULL AND LEN(LTRIM(RTRIM(@Keyword))) > 0
        SET @SearchPattern = N'%' + LTRIM(RTRIM(@Keyword)) + N'%';

    DECLARE @NormalizedSortBy VARCHAR(30) = LOWER(ISNULL(@SortBy, 'createdat'));
    DECLARE @NormalizedSortDir VARCHAR(4) = CASE WHEN LOWER(ISNULL(@SortDir, 'desc')) = 'asc' THEN 'asc' ELSE 'desc' END;

    SELECT COUNT(1) AS TotalCount
    FROM dbo.Tickets AS t
    WHERE (@SearchPattern IS NULL OR t.TicketCode LIKE @SearchPattern OR t.Title LIKE @SearchPattern OR t.Description LIKE @SearchPattern)
      AND (@Status IS NULL OR t.Status = @Status)
      AND (@Priority IS NULL OR t.Priority = @Priority)
      AND (@CategoryId IS NULL OR t.CategoryId = @CategoryId)
      AND (@AssignedUserId IS NULL OR t.AssignedUserId = @AssignedUserId)
      AND (@DateFrom IS NULL OR t.CreatedAt >= @DateFrom)
      AND (@DateTo IS NULL OR t.CreatedAt <= @DateTo)
      AND (@OnlyOverdue IS NULL OR @OnlyOverdue = 0 OR (t.Status IN (1, 2) AND t.SlaDueAt IS NOT NULL AND t.SlaDueAt < @Now))
      AND (
          @ScopeRole IS NULL
          OR @ScopeRole = 'Admin'
          OR (@ScopeRole = 'Requester' AND t.CreatedByUserId = @ScopeUserId)
          OR (@ScopeRole = 'Agent' AND (t.AssignedUserId = @ScopeUserId OR t.AssignedUserId IS NULL OR t.CreatedByUserId = @ScopeUserId))
      );

    SELECT
        t.Id,
        t.TicketCode,
        t.Title,
        t.Description,
        t.CategoryId,
        c.Name AS CategoryName,
        t.CreatedByUserId,
        cu.FullName AS CreatedByName,
        cu.Email AS CreatedByEmail,
        t.AssignedUserId,
        au.FullName AS AssignedUserName,
        au.Email AS AssignedUserEmail,
        t.Priority,
        t.Status,
        t.SlaDueAt,
        t.SlaEscalatedAt,
        t.CreatedAt,
        t.UpdatedAt
    FROM dbo.Tickets AS t
    INNER JOIN dbo.Categories AS c ON c.Id = t.CategoryId
    INNER JOIN dbo.Users AS cu ON cu.Id = t.CreatedByUserId
    LEFT JOIN dbo.Users AS au ON au.Id = t.AssignedUserId
    WHERE (@SearchPattern IS NULL OR t.TicketCode LIKE @SearchPattern OR t.Title LIKE @SearchPattern OR t.Description LIKE @SearchPattern)
      AND (@Status IS NULL OR t.Status = @Status)
      AND (@Priority IS NULL OR t.Priority = @Priority)
      AND (@CategoryId IS NULL OR t.CategoryId = @CategoryId)
      AND (@AssignedUserId IS NULL OR t.AssignedUserId = @AssignedUserId)
      AND (@DateFrom IS NULL OR t.CreatedAt >= @DateFrom)
      AND (@DateTo IS NULL OR t.CreatedAt <= @DateTo)
      AND (@OnlyOverdue IS NULL OR @OnlyOverdue = 0 OR (t.Status IN (1, 2) AND t.SlaDueAt IS NOT NULL AND t.SlaDueAt < @Now))
      AND (
          @ScopeRole IS NULL
          OR @ScopeRole = 'Admin'
          OR (@ScopeRole = 'Requester' AND t.CreatedByUserId = @ScopeUserId)
          OR (@ScopeRole = 'Agent' AND (t.AssignedUserId = @ScopeUserId OR t.AssignedUserId IS NULL OR t.CreatedByUserId = @ScopeUserId))
      )
    ORDER BY
        CASE WHEN @NormalizedSortBy = 'ticketcode' AND @NormalizedSortDir = 'asc'  THEN t.TicketCode END ASC,
        CASE WHEN @NormalizedSortBy = 'ticketcode' AND @NormalizedSortDir = 'desc' THEN t.TicketCode END DESC,
        CASE WHEN @NormalizedSortBy = 'title'      AND @NormalizedSortDir = 'asc'  THEN t.Title END ASC,
        CASE WHEN @NormalizedSortBy = 'title'      AND @NormalizedSortDir = 'desc' THEN t.Title END DESC,
        CASE WHEN @NormalizedSortBy = 'priority'   AND @NormalizedSortDir = 'asc'  THEN t.Priority END ASC,
        CASE WHEN @NormalizedSortBy = 'priority'   AND @NormalizedSortDir = 'desc' THEN t.Priority END DESC,
        CASE WHEN @NormalizedSortBy = 'status'     AND @NormalizedSortDir = 'asc'  THEN t.Status END ASC,
        CASE WHEN @NormalizedSortBy = 'status'     AND @NormalizedSortDir = 'desc' THEN t.Status END DESC,
        CASE WHEN @NormalizedSortBy = 'sladueat'   AND @NormalizedSortDir = 'asc'  THEN t.SlaDueAt END ASC,
        CASE WHEN @NormalizedSortBy = 'sladueat'   AND @NormalizedSortDir = 'desc' THEN t.SlaDueAt END DESC,
        CASE WHEN @NormalizedSortBy = 'updatedat'  AND @NormalizedSortDir = 'asc'  THEN t.UpdatedAt END ASC,
        CASE WHEN @NormalizedSortBy = 'updatedat'  AND @NormalizedSortDir = 'desc' THEN t.UpdatedAt END DESC,
        CASE WHEN @NormalizedSortBy = 'createdat'  AND @NormalizedSortDir = 'asc'  THEN t.CreatedAt END ASC,
        CASE WHEN @NormalizedSortBy = 'createdat'  AND @NormalizedSortDir = 'desc' THEN t.CreatedAt END DESC,
        t.Id DESC
    OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
END
GO

IF OBJECT_ID(N'dbo.sp_Ticket_ChangePriority', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Ticket_ChangePriority;
GO

CREATE PROCEDURE dbo.sp_Ticket_ChangePriority
    @Id           BIGINT,
    @NewPriority  TINYINT,
    @ActorUserId  INT,
    @NewSlaDueAt  DATETIME2(3) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @OldPriority TINYINT;
    DECLARE @CreatedAt DATETIME2(3);

    BEGIN TRY
        BEGIN TRANSACTION;

        SELECT @OldPriority = Priority, @CreatedAt = CreatedAt
        FROM dbo.Tickets WITH (UPDLOCK)
        WHERE Id = @Id;

        IF @OldPriority IS NULL
            THROW 50004, N'Ticket not found.', 1;

        IF @OldPriority <> @NewPriority
        BEGIN
            IF @NewSlaDueAt IS NULL
            BEGIN
                SET @NewSlaDueAt = CASE @NewPriority
                    WHEN 4 THEN DATEADD(HOUR, 4, @CreatedAt)
                    WHEN 3 THEN DATEADD(HOUR, 8, @CreatedAt)
                    WHEN 2 THEN DATEADD(HOUR, 24, @CreatedAt)
                    ELSE DATEADD(HOUR, 72, @CreatedAt)
                END;
            END

            UPDATE dbo.Tickets
            SET Priority = @NewPriority,
                SlaDueAt = @NewSlaDueAt,
                UpdatedAt = @Now
            WHERE Id = @Id;

            DECLARE @OldLabel NVARCHAR(20) = CASE @OldPriority WHEN 1 THEN N'Low' WHEN 2 THEN N'Normal' WHEN 3 THEN N'High' WHEN 4 THEN N'Urgent' ELSE N'Unknown' END;
            DECLARE @NewLabel NVARCHAR(20) = CASE @NewPriority WHEN 1 THEN N'Low' WHEN 2 THEN N'Normal' WHEN 3 THEN N'High' WHEN 4 THEN N'Urgent' ELSE N'Unknown' END;

            INSERT INTO dbo.TicketHistory (TicketId, UserId, Action, OldValue, NewValue, CreatedAt)
            VALUES (@Id, @ActorUserId, 'PriorityChanged', @OldLabel, @NewLabel, @Now);
        END

        COMMIT TRANSACTION;

        EXEC dbo.sp_Ticket_GetById @Id = @Id;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

IF OBJECT_ID(N'dbo.sp_Dashboard_GetSummary', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Dashboard_GetSummary;
GO

CREATE PROCEDURE dbo.sp_Dashboard_GetSummary
    @ScopeUserId INT = NULL,
    @ScopeRole   VARCHAR(30) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @SevenDaysAgo DATETIME2(3) = DATEADD(DAY, -6, CAST(CAST(@Now AS DATE) AS DATETIME2(3)));

    SELECT
        COUNT(1) AS TotalTickets,
        ISNULL(SUM(CASE WHEN t.Status = 1 THEN 1 ELSE 0 END), 0) AS OpenTickets,
        ISNULL(SUM(CASE WHEN t.Status = 2 THEN 1 ELSE 0 END), 0) AS InProgressTickets,
        ISNULL(SUM(CASE WHEN t.Status = 3 THEN 1 ELSE 0 END), 0) AS ResolvedTickets,
        ISNULL(SUM(CASE WHEN t.Status = 4 THEN 1 ELSE 0 END), 0) AS ClosedTickets,
        ISNULL(SUM(CASE WHEN t.Priority IN (3, 4) THEN 1 ELSE 0 END), 0) AS HighPriorityTickets,
        ISNULL(SUM(CASE WHEN t.CreatedAt >= @SevenDaysAgo THEN 1 ELSE 0 END), 0) AS TicketsLast7Days,
        ISNULL(SUM(CASE WHEN t.Status IN (1, 2) AND t.SlaDueAt IS NOT NULL AND t.SlaDueAt < @Now THEN 1 ELSE 0 END), 0) AS OverdueTickets
    FROM dbo.Tickets AS t
    WHERE (
        @ScopeRole IS NULL
        OR @ScopeRole = 'Admin'
        OR (@ScopeRole = 'Requester' AND t.CreatedByUserId = @ScopeUserId)
        OR (@ScopeRole = 'Agent' AND (t.AssignedUserId = @ScopeUserId OR t.AssignedUserId IS NULL OR t.CreatedByUserId = @ScopeUserId))
    );
END
GO

-- ============================================================================
-- 6. SLA Overdue Escalation Stored Procedures
-- ============================================================================
IF OBJECT_ID(N'dbo.sp_Ticket_GetPendingSlaEscalations', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Ticket_GetPendingSlaEscalations;
GO

CREATE PROCEDURE dbo.sp_Ticket_GetPendingSlaEscalations
    @NowUtc DATETIME2(3) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @NowUtc IS NULL SET @NowUtc = SYSUTCDATETIME();

    SELECT
        t.Id,
        t.TicketCode,
        t.Title,
        t.Description,
        t.CategoryId,
        c.Name AS CategoryName,
        t.CreatedByUserId,
        cu.FullName AS CreatedByName,
        cu.Email AS CreatedByEmail,
        t.AssignedUserId,
        au.FullName AS AssignedUserName,
        au.Email AS AssignedUserEmail,
        t.Priority,
        t.Status,
        t.SlaDueAt,
        t.SlaEscalatedAt,
        t.CreatedAt,
        t.UpdatedAt
    FROM dbo.Tickets AS t
    INNER JOIN dbo.Categories AS c ON c.Id = t.CategoryId
    INNER JOIN dbo.Users AS cu ON cu.Id = t.CreatedByUserId
    LEFT JOIN dbo.Users AS au ON au.Id = t.AssignedUserId
    WHERE t.Status IN (1, 2) -- Open or InProgress
      AND t.SlaDueAt IS NOT NULL
      AND t.SlaDueAt < @NowUtc
      AND t.SlaEscalatedAt IS NULL
    ORDER BY t.SlaDueAt ASC;
END
GO

IF OBJECT_ID(N'dbo.sp_Ticket_MarkSlaEscalated', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Ticket_MarkSlaEscalated;
GO

CREATE PROCEDURE dbo.sp_Ticket_MarkSlaEscalated
    @TicketId    BIGINT,
    @ActorUserId INT,
    @EscalatedAt DATETIME2(3) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @EscalatedAt IS NULL SET @EscalatedAt = SYSUTCDATETIME();

    BEGIN TRY
        BEGIN TRANSACTION;

        UPDATE dbo.Tickets
        SET SlaEscalatedAt = @EscalatedAt,
            UpdatedAt = @EscalatedAt
        WHERE Id = @TicketId
          AND SlaEscalatedAt IS NULL
          AND Status IN (1, 2);

        IF @@ROWCOUNT > 0
        BEGIN
            INSERT INTO dbo.TicketHistory (TicketId, UserId, Action, OldValue, NewValue, CreatedAt)
            VALUES (
                @TicketId,
                @ActorUserId,
                'SlaEscalated',
                N'Not Escalated',
                N'Overdue SLA escalation reminder dispatched',
                @EscalatedAt
            );

            COMMIT TRANSACTION;
            SELECT CAST(1 AS BIT) AS WasEscalated;
        END
        ELSE
        BEGIN
            COMMIT TRANSACTION;
            SELECT CAST(0 AS BIT) AS WasEscalated;
        END
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

-- ============================================================================
-- 7. Ticket Attachment Stored Procedures
-- ============================================================================
IF OBJECT_ID(N'dbo.sp_Attachment_Create', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Attachment_Create;
GO

CREATE PROCEDURE dbo.sp_Attachment_Create
    @TicketId         BIGINT,
    @UploadedByUserId INT,
    @OriginalFileName NVARCHAR(255),
    @StoredFileName   VARCHAR(100),
    @ContentType      VARCHAR(150),
    @FileSizeBytes    BIGINT,
    @Sha256Hash       VARCHAR(64),
    @VirusScanStatus  VARCHAR(30)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @NewId BIGINT;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.Tickets WHERE Id = @TicketId)
            THROW 50004, N'Ticket not found.', 1;

        INSERT INTO dbo.TicketAttachments
        (
            TicketId, UploadedByUserId, OriginalFileName, StoredFileName,
            ContentType, FileSizeBytes, Sha256Hash, VirusScanStatus, CreatedAt
        )
        VALUES
        (
            @TicketId, @UploadedByUserId, @OriginalFileName, @StoredFileName,
            @ContentType, @FileSizeBytes, @Sha256Hash, @VirusScanStatus, @Now
        );

        SET @NewId = SCOPE_IDENTITY();

        INSERT INTO dbo.TicketHistory (TicketId, UserId, Action, OldValue, NewValue, CreatedAt)
        VALUES (@TicketId, @UploadedByUserId, 'AttachmentAdded', NULL, @OriginalFileName, @Now);

        UPDATE dbo.Tickets SET UpdatedAt = @Now WHERE Id = @TicketId;

        COMMIT TRANSACTION;

        SELECT
            a.Id,
            a.TicketId,
            a.UploadedByUserId,
            u.FullName AS UploadedByName,
            a.OriginalFileName,
            a.StoredFileName,
            a.ContentType,
            a.FileSizeBytes,
            a.Sha256Hash,
            a.VirusScanStatus,
            a.CreatedAt
        FROM dbo.TicketAttachments AS a
        INNER JOIN dbo.Users AS u ON u.Id = a.UploadedByUserId
        WHERE a.Id = @NewId;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

IF OBJECT_ID(N'dbo.sp_Attachment_GetByTicket', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Attachment_GetByTicket;
GO

CREATE PROCEDURE dbo.sp_Attachment_GetByTicket
    @TicketId BIGINT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        a.Id,
        a.TicketId,
        a.UploadedByUserId,
        u.FullName AS UploadedByName,
        a.OriginalFileName,
        a.StoredFileName,
        a.ContentType,
        a.FileSizeBytes,
        a.Sha256Hash,
        a.VirusScanStatus,
        a.CreatedAt
    FROM dbo.TicketAttachments AS a
    INNER JOIN dbo.Users AS u ON u.Id = a.UploadedByUserId
    WHERE a.TicketId = @TicketId
    ORDER BY a.CreatedAt DESC, a.Id DESC;
END
GO

IF OBJECT_ID(N'dbo.sp_Attachment_Delete', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Attachment_Delete;
GO

CREATE PROCEDURE dbo.sp_Attachment_Delete
    @AttachmentId BIGINT,
    @ActorUserId  INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @TicketId BIGINT;
    DECLARE @OriginalFileName NVARCHAR(255);
    DECLARE @StoredFileName VARCHAR(100);

    BEGIN TRY
        BEGIN TRANSACTION;

        SELECT
            @TicketId = TicketId,
            @OriginalFileName = OriginalFileName,
            @StoredFileName = StoredFileName
        FROM dbo.TicketAttachments WITH (UPDLOCK)
        WHERE Id = @AttachmentId;

        IF @TicketId IS NULL
            THROW 50004, N'Attachment not found.', 1;

        DELETE FROM dbo.TicketAttachments WHERE Id = @AttachmentId;

        INSERT INTO dbo.TicketHistory (TicketId, UserId, Action, OldValue, NewValue, CreatedAt)
        VALUES (@TicketId, @ActorUserId, 'AttachmentRemoved', @OriginalFileName, NULL, @Now);

        UPDATE dbo.Tickets SET UpdatedAt = @Now WHERE Id = @TicketId;

        COMMIT TRANSACTION;

        SELECT @StoredFileName AS StoredFileName;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO
