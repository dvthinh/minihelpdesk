/*
    MiniHelpdesk - 004_CreateStoredProcedures.sql
    Creates all stored procedures for ticket workflows, dashboard metrics, and reports.
    Compatible with SQL Server 2016 and later (does NOT use CREATE OR ALTER or STRING_AGG).
*/
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ============================================================================
   1. sp_Ticket_GetById
   Retrieves a single ticket with joined category, creator, and assignee names.
   Defined before write procedures so SQL Server resolves dependencies cleanly.
   ============================================================================ */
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
        t.CreatedAt,
        t.UpdatedAt
    FROM dbo.Tickets AS t
    INNER JOIN dbo.Categories AS c ON c.Id = t.CategoryId
    INNER JOIN dbo.Users AS cu ON cu.Id = t.CreatedByUserId
    LEFT JOIN dbo.Users AS au ON au.Id = t.AssignedUserId
    WHERE t.Id = @Id;
END
GO

/* ============================================================================
   2. sp_Ticket_Create
   Generates a concurrency-safe TicketCode (HD-YYYY-NNNNNN), creates the ticket,
   and writes the initial TicketHistory record inside a single transaction.
   ============================================================================ */
IF OBJECT_ID(N'dbo.sp_Ticket_Create', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Ticket_Create;
GO

CREATE PROCEDURE dbo.sp_Ticket_Create
    @Title           NVARCHAR(200),
    @Description     NVARCHAR(MAX),
    @CategoryId      INT,
    @CreatedByUserId INT,
    @AssignedUserId  INT = NULL,
    @Priority        TINYINT = 2
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @Year INT = YEAR(@Now);
    DECLARE @NextNumber INT;
    DECLARE @TicketCode VARCHAR(30);
    DECLARE @NewTicketId BIGINT;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Id = @CategoryId AND IsActive = 1)
        BEGIN
            THROW 50001, N'Selected category does not exist or is inactive.', 1;
        END

        IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Id = @CreatedByUserId AND IsActive = 1)
        BEGIN
            THROW 50002, N'Creator user does not exist or is inactive.', 1;
        END

        IF @AssignedUserId IS NOT NULL
           AND NOT EXISTS (
               SELECT 1 FROM dbo.Users
               WHERE Id = @AssignedUserId AND IsActive = 1 AND Role IN ('Admin', 'Agent')
           )
        BEGIN
            THROW 50003, N'Assigned user must be an active Admin or Agent.', 1;
        END

        IF NOT EXISTS (SELECT 1 FROM dbo.TicketCodeSequences WITH (UPDLOCK, HOLDLOCK) WHERE [Year] = @Year)
        BEGIN
            INSERT INTO dbo.TicketCodeSequences ([Year], LastNumber)
            VALUES (@Year, 1);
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
            TicketCode,
            Title,
            Description,
            CategoryId,
            CreatedByUserId,
            AssignedUserId,
            Priority,
            Status,
            CreatedAt,
            UpdatedAt
        )
        VALUES
        (
            @TicketCode,
            @Title,
            @Description,
            @CategoryId,
            @CreatedByUserId,
            @AssignedUserId,
            @Priority,
            1, -- Open
            @Now,
            @Now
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

/* ============================================================================
   3. sp_Ticket_Search
   Database-level filtering, role scoping, safe sorting, and pagination.
   Returns 2 result sets: (1) TotalCount, (2) Paginated Ticket rows.
   ============================================================================ */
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
    @SortBy          VARCHAR(30) = 'createdAt',
    @SortDir         VARCHAR(4) = 'desc',
    @ScopeUserId     INT = NULL,
    @ScopeRole       VARCHAR(30) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Defensive pagination clamping
    IF @PageNumber IS NULL OR @PageNumber < 1 SET @PageNumber = 1;
    IF @PageSize IS NULL OR @PageSize < 1 SET @PageSize = 10;
    IF @PageSize > 100 SET @PageSize = 100;

    DECLARE @Offset INT = (@PageNumber - 1) * @PageSize;
    DECLARE @SearchPattern NVARCHAR(204) = NULL;

    IF @Keyword IS NOT NULL AND LEN(LTRIM(RTRIM(@Keyword))) > 0
        SET @SearchPattern = N'%' + LTRIM(RTRIM(@Keyword)) + N'%';

    DECLARE @NormalizedSortBy VARCHAR(30) = LOWER(ISNULL(@SortBy, 'createdat'));
    DECLARE @NormalizedSortDir VARCHAR(4) = CASE WHEN LOWER(ISNULL(@SortDir, 'desc')) = 'asc' THEN 'asc' ELSE 'desc' END;

    -- Result set 1: Total matching count
    SELECT COUNT(1) AS TotalCount
    FROM dbo.Tickets AS t
    WHERE (@SearchPattern IS NULL OR t.TicketCode LIKE @SearchPattern OR t.Title LIKE @SearchPattern OR t.Description LIKE @SearchPattern)
      AND (@Status IS NULL OR t.Status = @Status)
      AND (@Priority IS NULL OR t.Priority = @Priority)
      AND (@CategoryId IS NULL OR t.CategoryId = @CategoryId)
      AND (@AssignedUserId IS NULL OR t.AssignedUserId = @AssignedUserId)
      AND (@DateFrom IS NULL OR t.CreatedAt >= @DateFrom)
      AND (@DateTo IS NULL OR t.CreatedAt <= @DateTo)
      AND (
          @ScopeRole IS NULL
          OR @ScopeRole = 'Admin'
          OR (@ScopeRole = 'Requester' AND t.CreatedByUserId = @ScopeUserId)
          OR (@ScopeRole = 'Agent' AND (t.AssignedUserId = @ScopeUserId OR t.AssignedUserId IS NULL OR t.CreatedByUserId = @ScopeUserId))
      );

    -- Result set 2: Paginated rows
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
        CASE WHEN @NormalizedSortBy = 'updatedat'  AND @NormalizedSortDir = 'asc'  THEN t.UpdatedAt END ASC,
        CASE WHEN @NormalizedSortBy = 'updatedat'  AND @NormalizedSortDir = 'desc' THEN t.UpdatedAt END DESC,
        CASE WHEN @NormalizedSortBy = 'createdat'  AND @NormalizedSortDir = 'asc'  THEN t.CreatedAt END ASC,
        CASE WHEN @NormalizedSortBy = 'createdat'  AND @NormalizedSortDir = 'desc' THEN t.CreatedAt END DESC,
        t.Id DESC
    OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
END
GO

/* ============================================================================
   4. sp_Ticket_Update
   Transactionally updates ticket metadata and writes TicketHistory entries.
   ============================================================================ */
IF OBJECT_ID(N'dbo.sp_Ticket_Update', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Ticket_Update;
GO

CREATE PROCEDURE dbo.sp_Ticket_Update
    @Id           BIGINT,
    @Title        NVARCHAR(200),
    @Description  NVARCHAR(MAX),
    @CategoryId   INT,
    @Priority     TINYINT,
    @ActorUserId  INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @OldTitle NVARCHAR(200);
    DECLARE @OldDescription NVARCHAR(MAX);
    DECLARE @OldCategoryId INT;
    DECLARE @OldCategoryName NVARCHAR(100);
    DECLARE @NewCategoryName NVARCHAR(100);
    DECLARE @OldPriority TINYINT;

    BEGIN TRY
        BEGIN TRANSACTION;

        SELECT
            @OldTitle = t.Title,
            @OldDescription = t.Description,
            @OldCategoryId = t.CategoryId,
            @OldCategoryName = c.Name,
            @OldPriority = t.Priority
        FROM dbo.Tickets AS t WITH (UPDLOCK)
        INNER JOIN dbo.Categories AS c ON c.Id = t.CategoryId
        WHERE t.Id = @Id;

        IF @OldTitle IS NULL
        BEGIN
            THROW 50004, N'Ticket not found.', 1;
        END

        SELECT @NewCategoryName = Name
        FROM dbo.Categories
        WHERE Id = @CategoryId AND (IsActive = 1 OR Id = @OldCategoryId);

        IF @NewCategoryName IS NULL
        BEGIN
            THROW 50001, N'Selected category does not exist or is inactive.', 1;
        END

        UPDATE dbo.Tickets
        SET Title = @Title,
            Description = @Description,
            CategoryId = @CategoryId,
            Priority = @Priority,
            UpdatedAt = @Now
        WHERE Id = @Id;

        IF @OldTitle <> @Title OR @OldDescription <> @Description OR @OldCategoryId <> @CategoryId
        BEGIN
            INSERT INTO dbo.TicketHistory (TicketId, UserId, Action, OldValue, NewValue, CreatedAt)
            VALUES (
                @Id,
                @ActorUserId,
                'Updated',
                CONCAT(N'Title: ', @OldTitle, N' | Category: ', @OldCategoryName),
                CONCAT(N'Title: ', @Title, N' | Category: ', @NewCategoryName),
                @Now
            );
        END

        IF @OldPriority <> @Priority
        BEGIN
            DECLARE @OldPriorityLabel NVARCHAR(20) = CASE @OldPriority WHEN 1 THEN N'Low' WHEN 2 THEN N'Normal' WHEN 3 THEN N'High' WHEN 4 THEN N'Urgent' ELSE N'Unknown' END;
            DECLARE @NewPriorityLabel NVARCHAR(20) = CASE @Priority    WHEN 1 THEN N'Low' WHEN 2 THEN N'Normal' WHEN 3 THEN N'High' WHEN 4 THEN N'Urgent' ELSE N'Unknown' END;

            INSERT INTO dbo.TicketHistory (TicketId, UserId, Action, OldValue, NewValue, CreatedAt)
            VALUES (@Id, @ActorUserId, 'PriorityChanged', @OldPriorityLabel, @NewPriorityLabel, @Now);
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

/* ============================================================================
   5. sp_Ticket_ChangeStatus
   Transactionally updates ticket status and records a StatusChanged history row.
   ============================================================================ */
IF OBJECT_ID(N'dbo.sp_Ticket_ChangeStatus', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Ticket_ChangeStatus;
GO

CREATE PROCEDURE dbo.sp_Ticket_ChangeStatus
    @Id           BIGINT,
    @NewStatus    TINYINT,
    @ActorUserId  INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @OldStatus TINYINT;

    BEGIN TRY
        BEGIN TRANSACTION;

        SELECT @OldStatus = Status
        FROM dbo.Tickets WITH (UPDLOCK)
        WHERE Id = @Id;

        IF @OldStatus IS NULL
        BEGIN
            THROW 50004, N'Ticket not found.', 1;
        END

        IF @OldStatus <> @NewStatus
        BEGIN
            UPDATE dbo.Tickets
            SET Status = @NewStatus,
                UpdatedAt = @Now
            WHERE Id = @Id;

            DECLARE @OldLabel NVARCHAR(20) = CASE @OldStatus WHEN 1 THEN N'Open' WHEN 2 THEN N'InProgress' WHEN 3 THEN N'Resolved' WHEN 4 THEN N'Closed' ELSE N'Unknown' END;
            DECLARE @NewLabel NVARCHAR(20) = CASE @NewStatus WHEN 1 THEN N'Open' WHEN 2 THEN N'InProgress' WHEN 3 THEN N'Resolved' WHEN 4 THEN N'Closed' ELSE N'Unknown' END;

            INSERT INTO dbo.TicketHistory (TicketId, UserId, Action, OldValue, NewValue, CreatedAt)
            VALUES (@Id, @ActorUserId, 'StatusChanged', @OldLabel, @NewLabel, @Now);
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

/* ============================================================================
   6. sp_Ticket_ChangePriority
   Transactionally updates ticket priority and records a PriorityChanged history row.
   ============================================================================ */
IF OBJECT_ID(N'dbo.sp_Ticket_ChangePriority', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Ticket_ChangePriority;
GO

CREATE PROCEDURE dbo.sp_Ticket_ChangePriority
    @Id           BIGINT,
    @NewPriority  TINYINT,
    @ActorUserId  INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @OldPriority TINYINT;

    BEGIN TRY
        BEGIN TRANSACTION;

        SELECT @OldPriority = Priority
        FROM dbo.Tickets WITH (UPDLOCK)
        WHERE Id = @Id;

        IF @OldPriority IS NULL
        BEGIN
            THROW 50004, N'Ticket not found.', 1;
        END

        IF @OldPriority <> @NewPriority
        BEGIN
            UPDATE dbo.Tickets
            SET Priority = @NewPriority,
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

/* ============================================================================
   7. sp_Ticket_Assign
   Transactionally assigns or unassigns an agent and writes an Assigned history row.
   ============================================================================ */
IF OBJECT_ID(N'dbo.sp_Ticket_Assign', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Ticket_Assign;
GO

CREATE PROCEDURE dbo.sp_Ticket_Assign
    @Id              BIGINT,
    @AssignedUserId  INT = NULL,
    @ActorUserId     INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @OldAssignedUserId INT;
    DECLARE @OldAssigneeName NVARCHAR(150);
    DECLARE @NewAssigneeName NVARCHAR(150);

    BEGIN TRY
        BEGIN TRANSACTION;

        SELECT
            @OldAssignedUserId = t.AssignedUserId,
            @OldAssigneeName = ISNULL(u.FullName, N'Unassigned')
        FROM dbo.Tickets AS t WITH (UPDLOCK)
        LEFT JOIN dbo.Users AS u ON u.Id = t.AssignedUserId
        WHERE t.Id = @Id;

        IF NOT EXISTS (SELECT 1 FROM dbo.Tickets WHERE Id = @Id)
        BEGIN
            THROW 50004, N'Ticket not found.', 1;
        END

        IF @AssignedUserId IS NOT NULL
        BEGIN
            SELECT @NewAssigneeName = FullName
            FROM dbo.Users
            WHERE Id = @AssignedUserId AND IsActive = 1 AND Role IN ('Admin', 'Agent');

            IF @NewAssigneeName IS NULL
            BEGIN
                THROW 50003, N'Assigned user must be an active Admin or Agent.', 1;
            END
        END
        ELSE
        BEGIN
            SET @NewAssigneeName = N'Unassigned';
        END

        IF ISNULL(@OldAssignedUserId, -1) <> ISNULL(@AssignedUserId, -1)
        BEGIN
            UPDATE dbo.Tickets
            SET AssignedUserId = @AssignedUserId,
                UpdatedAt = @Now
            WHERE Id = @Id;

            INSERT INTO dbo.TicketHistory (TicketId, UserId, Action, OldValue, NewValue, CreatedAt)
            VALUES (@Id, @ActorUserId, 'Assigned', @OldAssigneeName, @NewAssigneeName, @Now);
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

/* ============================================================================
   8. sp_Ticket_GetHistory
   Returns audit history for a ticket ordered from newest to oldest.
   ============================================================================ */
IF OBJECT_ID(N'dbo.sp_Ticket_GetHistory', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Ticket_GetHistory;
GO

CREATE PROCEDURE dbo.sp_Ticket_GetHistory
    @TicketId BIGINT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        h.Id,
        h.TicketId,
        h.UserId,
        u.FullName AS UserFullName,
        u.Role AS UserRole,
        h.Action,
        h.OldValue,
        h.NewValue,
        h.CreatedAt
    FROM dbo.TicketHistory AS h
    INNER JOIN dbo.Users AS u ON u.Id = h.UserId
    WHERE h.TicketId = @TicketId
    ORDER BY h.CreatedAt DESC, h.Id DESC;
END
GO

/* ============================================================================
   9. sp_Ticket_GetComments & sp_Ticket_AddComment
   ============================================================================ */
IF OBJECT_ID(N'dbo.sp_Ticket_GetComments', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Ticket_GetComments;
GO

CREATE PROCEDURE dbo.sp_Ticket_GetComments
    @TicketId BIGINT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        cm.Id,
        cm.TicketId,
        cm.UserId,
        u.FullName AS UserFullName,
        u.Role AS UserRole,
        cm.Content,
        cm.CreatedAt
    FROM dbo.TicketComments AS cm
    INNER JOIN dbo.Users AS u ON u.Id = cm.UserId
    WHERE cm.TicketId = @TicketId
    ORDER BY cm.CreatedAt ASC, cm.Id ASC;
END
GO

IF OBJECT_ID(N'dbo.sp_Ticket_AddComment', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Ticket_AddComment;
GO

CREATE PROCEDURE dbo.sp_Ticket_AddComment
    @TicketId BIGINT,
    @UserId   INT,
    @Content  NVARCHAR(2000)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @NewCommentId BIGINT;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.Tickets WHERE Id = @TicketId)
        BEGIN
            THROW 50004, N'Ticket not found.', 1;
        END

        INSERT INTO dbo.TicketComments (TicketId, UserId, Content, CreatedAt)
        VALUES (@TicketId, @UserId, @Content, @Now);

        SET @NewCommentId = SCOPE_IDENTITY();

        UPDATE dbo.Tickets
        SET UpdatedAt = @Now
        WHERE Id = @TicketId;

        COMMIT TRANSACTION;

        SELECT
            cm.Id,
            cm.TicketId,
            cm.UserId,
            u.FullName AS UserFullName,
            u.Role AS UserRole,
            cm.Content,
            cm.CreatedAt
        FROM dbo.TicketComments AS cm
        INNER JOIN dbo.Users AS u ON u.Id = cm.UserId
        WHERE cm.Id = @NewCommentId;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

/* ============================================================================
   10. sp_Dashboard_GetSummary
   Returns KPI counters scoped by user role.
   ============================================================================ */
IF OBJECT_ID(N'dbo.sp_Dashboard_GetSummary', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Dashboard_GetSummary;
GO

CREATE PROCEDURE dbo.sp_Dashboard_GetSummary
    @ScopeUserId INT = NULL,
    @ScopeRole   VARCHAR(30) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @SevenDaysAgo DATETIME2(3) = DATEADD(DAY, -6, CAST(CAST(SYSUTCDATETIME() AS DATE) AS DATETIME2(3)));

    SELECT
        COUNT(1) AS TotalTickets,
        SUM(CASE WHEN t.Status = 1 THEN 1 ELSE 0 END) AS OpenTickets,
        SUM(CASE WHEN t.Status = 2 THEN 1 ELSE 0 END) AS InProgressTickets,
        SUM(CASE WHEN t.Status = 3 THEN 1 ELSE 0 END) AS ResolvedTickets,
        SUM(CASE WHEN t.Status = 4 THEN 1 ELSE 0 END) AS ClosedTickets,
        SUM(CASE WHEN t.Priority IN (3, 4) THEN 1 ELSE 0 END) AS HighPriorityTickets,
        SUM(CASE WHEN t.CreatedAt >= @SevenDaysAgo THEN 1 ELSE 0 END) AS TicketsLast7Days
    FROM dbo.Tickets AS t
    WHERE (
        @ScopeRole IS NULL
        OR @ScopeRole = 'Admin'
        OR (@ScopeRole = 'Requester' AND t.CreatedByUserId = @ScopeUserId)
        OR (@ScopeRole = 'Agent' AND (t.AssignedUserId = @ScopeUserId OR t.AssignedUserId IS NULL OR t.CreatedByUserId = @ScopeUserId))
    );
END
GO

/* ============================================================================
   11. sp_Dashboard_GetCharts
   Returns 3 result sets:
     1) Tickets created per day over the last 7 UTC days
     2) Distribution by Status
     3) Distribution by Priority
   ============================================================================ */
IF OBJECT_ID(N'dbo.sp_Dashboard_GetCharts', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Dashboard_GetCharts;
GO

CREATE PROCEDURE dbo.sp_Dashboard_GetCharts
    @ScopeUserId INT = NULL,
    @ScopeRole   VARCHAR(30) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Today DATE = CAST(SYSUTCDATETIME() AS DATE);
    DECLARE @StartDate DATE = DATEADD(DAY, -6, @Today);

    ;WITH Last7Days AS
    (
        SELECT @StartDate AS TicketDate
        UNION ALL
        SELECT DATEADD(DAY, 1, TicketDate)
        FROM Last7Days
        WHERE TicketDate < @Today
    ),
    ScopedTickets AS
    (
        SELECT t.Id, t.Status, t.Priority, t.CreatedAt
        FROM dbo.Tickets AS t
        WHERE (
            @ScopeRole IS NULL
            OR @ScopeRole = 'Admin'
            OR (@ScopeRole = 'Requester' AND t.CreatedByUserId = @ScopeUserId)
            OR (@ScopeRole = 'Agent' AND (t.AssignedUserId = @ScopeUserId OR t.AssignedUserId IS NULL OR t.CreatedByUserId = @ScopeUserId))
        )
    )
    SELECT
        CONVERT(VARCHAR(10), d.TicketDate, 23) AS DateLabel,
        COUNT(st.Id) AS TicketCount
    FROM Last7Days AS d
    LEFT JOIN ScopedTickets AS st
        ON CAST(st.CreatedAt AS DATE) = d.TicketDate
    GROUP BY d.TicketDate
    ORDER BY d.TicketDate ASC;

    ;WITH StatusCatalog AS
    (
        SELECT CAST(1 AS TINYINT) AS StatusId, N'Open' AS StatusName
        UNION ALL SELECT 2, N'InProgress'
        UNION ALL SELECT 3, N'Resolved'
        UNION ALL SELECT 4, N'Closed'
    )
    SELECT
        sc.StatusId,
        sc.StatusName,
        COUNT(t.Id) AS TicketCount
    FROM StatusCatalog AS sc
    LEFT JOIN dbo.Tickets AS t
        ON t.Status = sc.StatusId
       AND (
           @ScopeRole IS NULL
           OR @ScopeRole = 'Admin'
           OR (@ScopeRole = 'Requester' AND t.CreatedByUserId = @ScopeUserId)
           OR (@ScopeRole = 'Agent' AND (t.AssignedUserId = @ScopeUserId OR t.AssignedUserId IS NULL OR t.CreatedByUserId = @ScopeUserId))
       )
    GROUP BY sc.StatusId, sc.StatusName
    ORDER BY sc.StatusId ASC;

    ;WITH PriorityCatalog AS
    (
        SELECT CAST(1 AS TINYINT) AS PriorityId, N'Low' AS PriorityName
        UNION ALL SELECT 2, N'Normal'
        UNION ALL SELECT 3, N'High'
        UNION ALL SELECT 4, N'Urgent'
    )
    SELECT
        pc.PriorityId,
        pc.PriorityName,
        COUNT(t.Id) AS TicketCount
    FROM PriorityCatalog AS pc
    LEFT JOIN dbo.Tickets AS t
        ON t.Priority = pc.PriorityId
       AND (
           @ScopeRole IS NULL
           OR @ScopeRole = 'Admin'
           OR (@ScopeRole = 'Requester' AND t.CreatedByUserId = @ScopeUserId)
           OR (@ScopeRole = 'Agent' AND (t.AssignedUserId = @ScopeUserId OR t.AssignedUserId IS NULL OR t.CreatedByUserId = @ScopeUserId))
       )
    GROUP BY pc.PriorityId, pc.PriorityName
    ORDER BY pc.PriorityId ASC;
END
GO

/* ============================================================================
   12. sp_Report_TicketsByStatus
   ============================================================================ */
IF OBJECT_ID(N'dbo.sp_Report_TicketsByStatus', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Report_TicketsByStatus;
GO

CREATE PROCEDURE dbo.sp_Report_TicketsByStatus
    @DateFrom DATETIME2(3) = NULL,
    @DateTo   DATETIME2(3) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    ;WITH StatusCatalog AS
    (
        SELECT CAST(1 AS TINYINT) AS StatusId, N'Open' AS Label
        UNION ALL SELECT 2, N'InProgress'
        UNION ALL SELECT 3, N'Resolved'
        UNION ALL SELECT 4, N'Closed'
    )
    SELECT
        sc.StatusId AS KeyId,
        sc.Label,
        COUNT(t.Id) AS TicketCount
    FROM StatusCatalog AS sc
    LEFT JOIN dbo.Tickets AS t
        ON t.Status = sc.StatusId
       AND (@DateFrom IS NULL OR t.CreatedAt >= @DateFrom)
       AND (@DateTo IS NULL OR t.CreatedAt <= @DateTo)
    GROUP BY sc.StatusId, sc.Label
    ORDER BY sc.StatusId ASC;
END
GO

/* ============================================================================
   13. sp_Report_TicketsByPriority
   ============================================================================ */
IF OBJECT_ID(N'dbo.sp_Report_TicketsByPriority', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Report_TicketsByPriority;
GO

CREATE PROCEDURE dbo.sp_Report_TicketsByPriority
    @DateFrom DATETIME2(3) = NULL,
    @DateTo   DATETIME2(3) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    ;WITH PriorityCatalog AS
    (
        SELECT CAST(1 AS TINYINT) AS PriorityId, N'Low' AS Label
        UNION ALL SELECT 2, N'Normal'
        UNION ALL SELECT 3, N'High'
        UNION ALL SELECT 4, N'Urgent'
    )
    SELECT
        pc.PriorityId AS KeyId,
        pc.Label,
        COUNT(t.Id) AS TicketCount
    FROM PriorityCatalog AS pc
    LEFT JOIN dbo.Tickets AS t
        ON t.Priority = pc.PriorityId
       AND (@DateFrom IS NULL OR t.CreatedAt >= @DateFrom)
       AND (@DateTo IS NULL OR t.CreatedAt <= @DateTo)
    GROUP BY pc.PriorityId, pc.Label
    ORDER BY pc.PriorityId ASC;
END
GO

/* ============================================================================
   14. sp_Report_TicketsByCategory
   ============================================================================ */
IF OBJECT_ID(N'dbo.sp_Report_TicketsByCategory', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Report_TicketsByCategory;
GO

CREATE PROCEDURE dbo.sp_Report_TicketsByCategory
    @DateFrom DATETIME2(3) = NULL,
    @DateTo   DATETIME2(3) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        c.Id AS KeyId,
        c.Name AS Label,
        COUNT(t.Id) AS TicketCount
    FROM dbo.Categories AS c
    LEFT JOIN dbo.Tickets AS t
        ON t.CategoryId = c.Id
       AND (@DateFrom IS NULL OR t.CreatedAt >= @DateFrom)
       AND (@DateTo IS NULL OR t.CreatedAt <= @DateTo)
    GROUP BY c.Id, c.Name
    ORDER BY COUNT(t.Id) DESC, c.Name ASC;
END
GO

/* ============================================================================
   15. sp_Report_AgentPerformance
   ============================================================================ */
IF OBJECT_ID(N'dbo.sp_Report_AgentPerformance', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Report_AgentPerformance;
GO

CREATE PROCEDURE dbo.sp_Report_AgentPerformance
    @DateFrom DATETIME2(3) = NULL,
    @DateTo   DATETIME2(3) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        u.Id AS AgentId,
        u.FullName AS AgentName,
        u.Email AS AgentEmail,
        COUNT(t.Id) AS TotalAssigned,
        SUM(CASE WHEN t.Status = 1 THEN 1 ELSE 0 END) AS OpenCount,
        SUM(CASE WHEN t.Status = 2 THEN 1 ELSE 0 END) AS InProgressCount,
        SUM(CASE WHEN t.Status = 3 THEN 1 ELSE 0 END) AS ResolvedCount,
        SUM(CASE WHEN t.Status = 4 THEN 1 ELSE 0 END) AS ClosedCount
    FROM dbo.Users AS u
    LEFT JOIN dbo.Tickets AS t
        ON t.AssignedUserId = u.Id
       AND (@DateFrom IS NULL OR t.CreatedAt >= @DateFrom)
       AND (@DateTo IS NULL OR t.CreatedAt <= @DateTo)
    WHERE u.Role IN ('Admin', 'Agent')
    GROUP BY u.Id, u.FullName, u.Email
    ORDER BY TotalAssigned DESC, u.FullName ASC;
END
GO

/* ============================================================================
   16. sp_Report_ExportTickets
   Returns filtered ticket rows for CSV export.
   ============================================================================ */
IF OBJECT_ID(N'dbo.sp_Report_ExportTickets', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Report_ExportTickets;
GO

CREATE PROCEDURE dbo.sp_Report_ExportTickets
    @DateFrom       DATETIME2(3) = NULL,
    @DateTo         DATETIME2(3) = NULL,
    @Status         TINYINT = NULL,
    @Priority       TINYINT = NULL,
    @CategoryId     INT = NULL,
    @AssignedUserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        t.TicketCode,
        t.Title,
        c.Name AS CategoryName,
        CASE t.Priority WHEN 1 THEN N'Low' WHEN 2 THEN N'Normal' WHEN 3 THEN N'High' WHEN 4 THEN N'Urgent' ELSE N'Unknown' END AS PriorityName,
        CASE t.Status   WHEN 1 THEN N'Open' WHEN 2 THEN N'InProgress' WHEN 3 THEN N'Resolved' WHEN 4 THEN N'Closed' ELSE N'Unknown' END AS StatusName,
        cu.FullName AS CreatedByName,
        ISNULL(au.FullName, N'Unassigned') AS AssignedUserName,
        t.CreatedAt,
        t.UpdatedAt
    FROM dbo.Tickets AS t
    INNER JOIN dbo.Categories AS c ON c.Id = t.CategoryId
    INNER JOIN dbo.Users AS cu ON cu.Id = t.CreatedByUserId
    LEFT JOIN dbo.Users AS au ON au.Id = t.AssignedUserId
    WHERE (@DateFrom IS NULL OR t.CreatedAt >= @DateFrom)
      AND (@DateTo IS NULL OR t.CreatedAt <= @DateTo)
      AND (@Status IS NULL OR t.Status = @Status)
      AND (@Priority IS NULL OR t.Priority = @Priority)
      AND (@CategoryId IS NULL OR t.CategoryId = @CategoryId)
      AND (@AssignedUserId IS NULL OR t.AssignedUserId = @AssignedUserId)
    ORDER BY t.CreatedAt DESC, t.Id DESC;
END
GO
