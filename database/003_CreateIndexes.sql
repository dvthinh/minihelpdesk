/*
    MiniHelpdesk - 003_CreateIndexes.sql
    Idempotently creates non-redundant indexes aligned with actual query, filter, sort, and report patterns.
    Note: TicketCode already has a unique index via UQ_Tickets_TicketCode, and Users.Email has UQ_Users_Email.
    Compatible with SQL Server 2016 and later.
*/
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- Composite index supporting default list sorting by CreatedAt DESC and date range filtering
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Tickets_CreatedAt_Status_Priority'
      AND object_id = OBJECT_ID(N'dbo.Tickets')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_Tickets_CreatedAt_Status_Priority
        ON dbo.Tickets (CreatedAt DESC, Status, Priority)
        INCLUDE (TicketCode, Title, CategoryId, CreatedByUserId, AssignedUserId, UpdatedAt);
END
GO

-- Composite index supporting filtering by Status and Priority, sorted by CreatedAt DESC
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Tickets_Status_Priority_CreatedAt'
      AND object_id = OBJECT_ID(N'dbo.Tickets')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_Tickets_Status_Priority_CreatedAt
        ON dbo.Tickets (Status, Priority, CreatedAt DESC)
        INCLUDE (CategoryId, AssignedUserId, CreatedByUserId);
END
GO

-- Index for Priority filter and Priority distribution reports
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Tickets_Priority_CreatedAt'
      AND object_id = OBJECT_ID(N'dbo.Tickets')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_Tickets_Priority_CreatedAt
        ON dbo.Tickets (Priority, CreatedAt DESC)
        INCLUDE (Status);
END
GO

-- Index for Category filtering, reports, and category reference checks
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Tickets_CategoryId_CreatedAt'
      AND object_id = OBJECT_ID(N'dbo.Tickets')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_Tickets_CategoryId_CreatedAt
        ON dbo.Tickets (CategoryId, CreatedAt DESC)
        INCLUDE (Status, Priority);
END
GO

-- Index for Requester scoping (my tickets)
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Tickets_CreatedByUserId_CreatedAt'
      AND object_id = OBJECT_ID(N'dbo.Tickets')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_Tickets_CreatedByUserId_CreatedAt
        ON dbo.Tickets (CreatedByUserId, CreatedAt DESC)
        INCLUDE (Status, Priority, AssignedUserId);
END
GO

-- Index for Agent queue scoping and Agent performance reports
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Tickets_AssignedUserId_Status_CreatedAt'
      AND object_id = OBJECT_ID(N'dbo.Tickets')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_Tickets_AssignedUserId_Status_CreatedAt
        ON dbo.Tickets (AssignedUserId, Status, CreatedAt DESC)
        INCLUDE (Priority, CategoryId);
END
GO

-- Index for loading comments belonging to a ticket in chronological order
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_TicketComments_TicketId_CreatedAt'
      AND object_id = OBJECT_ID(N'dbo.TicketComments')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_TicketComments_TicketId_CreatedAt
        ON dbo.TicketComments (TicketId, CreatedAt ASC)
        INCLUDE (UserId);
END
GO

-- Index for loading audit history belonging to a ticket in reverse chronological order
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_TicketHistory_TicketId_CreatedAt'
      AND object_id = OBJECT_ID(N'dbo.TicketHistory')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_TicketHistory_TicketId_CreatedAt
        ON dbo.TicketHistory (TicketId, CreatedAt DESC, Id DESC)
        INCLUDE (UserId, Action);
END
GO

-- Index for filtering active users by role (e.g., listing assignable agents)
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Users_Role_IsActive'
      AND object_id = OBJECT_ID(N'dbo.Users')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_Users_Role_IsActive
        ON dbo.Users (Role, IsActive)
        INCLUDE (FullName, Email);
END
GO
