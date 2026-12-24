/*
    MiniHelpdesk - 007_CommentReplies.sql
    Idempotently adds threaded Reply Comment support on dbo.TicketComments.
    Compatible with SQL Server 2016 and later (no CREATE OR ALTER or STRING_AGG).
*/
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 1. Add ParentCommentId column & self-referencing FK
IF COL_LENGTH(N'dbo.TicketComments', N'ParentCommentId') IS NULL
BEGIN
    ALTER TABLE dbo.TicketComments ADD ParentCommentId BIGINT NULL;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys
    WHERE name = N'FK_TicketComments_ParentComment'
      AND parent_object_id = OBJECT_ID(N'dbo.TicketComments')
)
BEGIN
    ALTER TABLE dbo.TicketComments
        ADD CONSTRAINT FK_TicketComments_ParentComment
        FOREIGN KEY (ParentCommentId) REFERENCES dbo.TicketComments (Id);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_TicketComments_ParentCommentId'
      AND object_id = OBJECT_ID(N'dbo.TicketComments')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_TicketComments_ParentCommentId
        ON dbo.TicketComments (ParentCommentId)
        WHERE ParentCommentId IS NOT NULL;
END
GO

-- 2. Update sp_Ticket_GetComments to return reply metadata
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
        cm.ParentCommentId,
        pu.Id AS ParentUserId,
        pu.FullName AS ParentUserFullName,
        pu.Email AS ParentUserEmail,
        CASE
            WHEN pcm.Content IS NULL THEN NULL
            WHEN LEN(pcm.Content) > 120 THEN LEFT(pcm.Content, 120) + N'...'
            ELSE pcm.Content
        END AS ParentContentPreview,
        cm.Content,
        cm.CreatedAt
    FROM dbo.TicketComments AS cm
    INNER JOIN dbo.Users AS u ON u.Id = cm.UserId
    LEFT JOIN dbo.TicketComments AS pcm ON pcm.Id = cm.ParentCommentId
    LEFT JOIN dbo.Users AS pu ON pu.Id = pcm.UserId
    WHERE cm.TicketId = @TicketId
    ORDER BY cm.CreatedAt ASC, cm.Id ASC;
END
GO

-- 3. Update sp_Ticket_AddComment to validate & persist optional ParentCommentId
IF OBJECT_ID(N'dbo.sp_Ticket_AddComment', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_Ticket_AddComment;
GO

CREATE PROCEDURE dbo.sp_Ticket_AddComment
    @TicketId        BIGINT,
    @UserId          INT,
    @Content         NVARCHAR(2000),
    @ParentCommentId BIGINT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @NewCommentId BIGINT;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.Tickets WHERE Id = @TicketId)
            THROW 50004, N'Ticket not found.', 1;

        IF @ParentCommentId IS NOT NULL
           AND NOT EXISTS (
               SELECT 1 FROM dbo.TicketComments
               WHERE Id = @ParentCommentId AND TicketId = @TicketId
           )
        BEGIN
            THROW 50005, N'Parent comment does not exist on this ticket.', 1;
        END

        INSERT INTO dbo.TicketComments (TicketId, UserId, ParentCommentId, Content, CreatedAt)
        VALUES (@TicketId, @UserId, @ParentCommentId, @Content, @Now);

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
            cm.ParentCommentId,
            pu.Id AS ParentUserId,
            pu.FullName AS ParentUserFullName,
            pu.Email AS ParentUserEmail,
            CASE
                WHEN pcm.Content IS NULL THEN NULL
                WHEN LEN(pcm.Content) > 120 THEN LEFT(pcm.Content, 120) + N'...'
                ELSE pcm.Content
            END AS ParentContentPreview,
            cm.Content,
            cm.CreatedAt
        FROM dbo.TicketComments AS cm
        INNER JOIN dbo.Users AS u ON u.Id = cm.UserId
        LEFT JOIN dbo.TicketComments AS pcm ON pcm.Id = cm.ParentCommentId
        LEFT JOIN dbo.Users AS pu ON pu.Id = pcm.UserId
        WHERE cm.Id = @NewCommentId;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO
