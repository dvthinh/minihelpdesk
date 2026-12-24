/*
    MiniHelpdesk - 002_CreateTables.sql
    Idempotently creates all normalized tables, keys, defaults, and check constraints.
    Compatible with SQL Server 2016 and later.
*/
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users
    (
        Id            INT IDENTITY(1,1) NOT NULL,
        FullName      NVARCHAR(150)     NOT NULL,
        Email         VARCHAR(255)      NOT NULL,
        PasswordHash  VARCHAR(255)      NOT NULL,
        Role          VARCHAR(30)       NOT NULL,
        IsActive      BIT               NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),
        CreatedAt     DATETIME2(3)      NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (SYSUTCDATETIME()),

        CONSTRAINT PK_Users PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT UQ_Users_Email UNIQUE (Email),
        CONSTRAINT CK_Users_Role CHECK (Role IN ('Admin', 'Agent', 'Requester'))
    );
END
GO

IF OBJECT_ID(N'dbo.Categories', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Categories
    (
        Id            INT IDENTITY(1,1) NOT NULL,
        Name          NVARCHAR(100)     NOT NULL,
        Description   NVARCHAR(500)     NULL,
        IsActive      BIT               NOT NULL CONSTRAINT DF_Categories_IsActive DEFAULT (1),
        CreatedAt     DATETIME2(3)      NOT NULL CONSTRAINT DF_Categories_CreatedAt DEFAULT (SYSUTCDATETIME()),

        CONSTRAINT PK_Categories PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT UQ_Categories_Name UNIQUE (Name)
    );
END
GO

IF OBJECT_ID(N'dbo.TicketCodeSequences', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.TicketCodeSequences
    (
        [Year]        INT NOT NULL,
        LastNumber    INT NOT NULL CONSTRAINT DF_TicketCodeSequences_LastNumber DEFAULT (0),

        CONSTRAINT PK_TicketCodeSequences PRIMARY KEY CLUSTERED ([Year])
    );
END
GO

IF OBJECT_ID(N'dbo.Tickets', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Tickets
    (
        Id              BIGINT IDENTITY(1,1) NOT NULL,
        TicketCode      VARCHAR(30)          NOT NULL,
        Title           NVARCHAR(200)        NOT NULL,
        Description     NVARCHAR(MAX)        NOT NULL,
        CategoryId      INT                  NOT NULL,
        CreatedByUserId INT                  NOT NULL,
        AssignedUserId  INT                  NULL,
        Priority        TINYINT              NOT NULL CONSTRAINT DF_Tickets_Priority DEFAULT (2),
        Status          TINYINT              NOT NULL CONSTRAINT DF_Tickets_Status DEFAULT (1),
        CreatedAt       DATETIME2(3)         NOT NULL CONSTRAINT DF_Tickets_CreatedAt DEFAULT (SYSUTCDATETIME()),
        UpdatedAt       DATETIME2(3)         NOT NULL CONSTRAINT DF_Tickets_UpdatedAt DEFAULT (SYSUTCDATETIME()),

        CONSTRAINT PK_Tickets PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT UQ_Tickets_TicketCode UNIQUE (TicketCode),
        CONSTRAINT FK_Tickets_Categories FOREIGN KEY (CategoryId) REFERENCES dbo.Categories (Id),
        CONSTRAINT FK_Tickets_CreatedByUser FOREIGN KEY (CreatedByUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_Tickets_AssignedUser FOREIGN KEY (AssignedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT CK_Tickets_Priority CHECK (Priority BETWEEN 1 AND 4),
        CONSTRAINT CK_Tickets_Status CHECK (Status BETWEEN 1 AND 4)
    );
END
GO

IF OBJECT_ID(N'dbo.TicketComments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.TicketComments
    (
        Id            BIGINT IDENTITY(1,1) NOT NULL,
        TicketId      BIGINT               NOT NULL,
        UserId        INT                  NOT NULL,
        Content       NVARCHAR(2000)       NOT NULL,
        CreatedAt     DATETIME2(3)         NOT NULL CONSTRAINT DF_TicketComments_CreatedAt DEFAULT (SYSUTCDATETIME()),

        CONSTRAINT PK_TicketComments PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT FK_TicketComments_Tickets FOREIGN KEY (TicketId) REFERENCES dbo.Tickets (Id),
        CONSTRAINT FK_TicketComments_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.TicketHistory', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.TicketHistory
    (
        Id            BIGINT IDENTITY(1,1) NOT NULL,
        TicketId      BIGINT               NOT NULL,
        UserId        INT                  NOT NULL,
        Action        VARCHAR(50)          NOT NULL,
        OldValue      NVARCHAR(500)        NULL,
        NewValue      NVARCHAR(500)        NULL,
        CreatedAt     DATETIME2(3)         NOT NULL CONSTRAINT DF_TicketHistory_CreatedAt DEFAULT (SYSUTCDATETIME()),

        CONSTRAINT PK_TicketHistory PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT FK_TicketHistory_Tickets FOREIGN KEY (TicketId) REFERENCES dbo.Tickets (Id),
        CONSTRAINT FK_TicketHistory_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (Id)
    );
END
GO
