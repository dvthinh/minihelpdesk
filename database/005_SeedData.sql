/*
    MiniHelpdesk - 005_SeedData.sql
    Idempotent development/demo seed data:
      - 5 users (Admin, 2 Agents, 2 Requesters) with BCrypt (cost 11) password hashes
      - 5 categories
      - 30 realistic support tickets spread across statuses, priorities, categories, and recent days
      - 52 ticket comments
      - Complete TicketHistory audit records

    DEVELOPMENT-ONLY DEMO CREDENTIALS (never use in production):
      admin@minihelpdesk.local      / Admin@123!
      agent@minihelpdesk.local      / Agent@123!
      agent2@minihelpdesk.local     / Agent@123!
      requester@minihelpdesk.local  / Requester@123!
      requester2@minihelpdesk.local / Requester@123!

    Compatible with SQL Server 2016 and later.
*/
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
DECLARE @Year INT = YEAR(@Now);
DECLARE @YearPrefix VARCHAR(10) = CONCAT('HD-', CAST(@Year AS VARCHAR(4)), '-');

-- ============================================================================
-- 1. Seed Users (idempotent by Email)
-- ============================================================================
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = 'admin@minihelpdesk.local')
    INSERT INTO dbo.Users (FullName, Email, PasswordHash, Role, IsActive, CreatedAt)
    VALUES (N'Alex Morgan', 'admin@minihelpdesk.local', '$2a$11$7BpE5XvYJJaiMALzyy..DOqnB7XNeuNbCJERGAnWvOphzHPxFgr1m', 'Admin', 1, DATEADD(DAY, -60, @Now));

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = 'agent@minihelpdesk.local')
    INSERT INTO dbo.Users (FullName, Email, PasswordHash, Role, IsActive, CreatedAt)
    VALUES (N'Jordan Lee', 'agent@minihelpdesk.local', '$2a$11$blOCH2f4bRBNdam3Qk1Jrep9tmHRurwOPdSUwIzjyrQ7jShxvVs5m', 'Agent', 1, DATEADD(DAY, -55, @Now));

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = 'agent2@minihelpdesk.local')
    INSERT INTO dbo.Users (FullName, Email, PasswordHash, Role, IsActive, CreatedAt)
    VALUES (N'Priya Patel', 'agent2@minihelpdesk.local', '$2a$11$blOCH2f4bRBNdam3Qk1Jrep9tmHRurwOPdSUwIzjyrQ7jShxvVs5m', 'Agent', 1, DATEADD(DAY, -50, @Now));

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = 'requester@minihelpdesk.local')
    INSERT INTO dbo.Users (FullName, Email, PasswordHash, Role, IsActive, CreatedAt)
    VALUES (N'Samira Nguyen', 'requester@minihelpdesk.local', '$2a$11$4InbtCh04K5ICm9px/SNauyVHfUEcs2hiYEf89hsfIe7v4yowFAqW', 'Requester', 1, DATEADD(DAY, -45, @Now));

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = 'requester2@minihelpdesk.local')
    INSERT INTO dbo.Users (FullName, Email, PasswordHash, Role, IsActive, CreatedAt)
    VALUES (N'David Carter', 'requester2@minihelpdesk.local', '$2a$11$4InbtCh04K5ICm9px/SNauyVHfUEcs2hiYEf89hsfIe7v4yowFAqW', 'Requester', 1, DATEADD(DAY, -40, @Now));

DECLARE @AdminId      INT = (SELECT Id FROM dbo.Users WHERE Email = 'admin@minihelpdesk.local');
DECLARE @Agent1Id     INT = (SELECT Id FROM dbo.Users WHERE Email = 'agent@minihelpdesk.local');
DECLARE @Agent2Id     INT = (SELECT Id FROM dbo.Users WHERE Email = 'agent2@minihelpdesk.local');
DECLARE @Requester1Id INT = (SELECT Id FROM dbo.Users WHERE Email = 'requester@minihelpdesk.local');
DECLARE @Requester2Id INT = (SELECT Id FROM dbo.Users WHERE Email = 'requester2@minihelpdesk.local');

-- ============================================================================
-- 2. Seed Categories (idempotent by Name)
-- ============================================================================
IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Name = N'Technical Support')
    INSERT INTO dbo.Categories (Name, Description, IsActive, CreatedAt)
    VALUES (N'Technical Support', N'Hardware, network, VPN, email, and workstation troubleshooting.', 1, DATEADD(DAY, -60, @Now));

IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Name = N'Account Management')
    INSERT INTO dbo.Categories (Name, Description, IsActive, CreatedAt)
    VALUES (N'Account Management', N'Password resets, MFA enrollment, permissions, and onboarding/offboarding.', 1, DATEADD(DAY, -60, @Now));

IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Name = N'Billing')
    INSERT INTO dbo.Categories (Name, Description, IsActive, CreatedAt)
    VALUES (N'Billing', N'Invoices, software license renewals, expense approvals, and vendor payments.', 1, DATEADD(DAY, -60, @Now));

IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Name = N'Software Issues')
    INSERT INTO dbo.Categories (Name, Description, IsActive, CreatedAt)
    VALUES (N'Software Issues', N'Application crashes, bug reports, CRM/ERP errors, and plugin updates.', 1, DATEADD(DAY, -60, @Now));

IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Name = N'General Inquiry')
    INSERT INTO dbo.Categories (Name, Description, IsActive, CreatedAt)
    VALUES (N'General Inquiry', N'IT policy questions, equipment requests, and general assistance.', 1, DATEADD(DAY, -60, @Now));

DECLARE @CatTech INT = (SELECT Id FROM dbo.Categories WHERE Name = N'Technical Support');
DECLARE @CatAcct INT = (SELECT Id FROM dbo.Categories WHERE Name = N'Account Management');
DECLARE @CatBill INT = (SELECT Id FROM dbo.Categories WHERE Name = N'Billing');
DECLARE @CatSoft INT = (SELECT Id FROM dbo.Categories WHERE Name = N'Software Issues');
DECLARE @CatGen  INT = (SELECT Id FROM dbo.Categories WHERE Name = N'General Inquiry');

-- ============================================================================
-- 3. Seed 30 Realistic Tickets (idempotent by TicketCode)
-- ============================================================================
DECLARE @SeedTickets TABLE
(
    SeqNum          INT           NOT NULL,
    Title           NVARCHAR(200) NOT NULL,
    Description     NVARCHAR(MAX) NOT NULL,
    CategoryId      INT           NOT NULL,
    CreatedByUserId INT           NOT NULL,
    AssignedUserId  INT           NULL,
    Priority        TINYINT       NOT NULL, -- 1 Low, 2 Normal, 3 High, 4 Urgent
    Status          TINYINT       NOT NULL, -- 1 Open, 2 InProgress, 3 Resolved, 4 Closed
    DaysAgo         INT           NOT NULL
);

INSERT INTO @SeedTickets (SeqNum, Title, Description, CategoryId, CreatedByUserId, AssignedUserId, Priority, Status, DaysAgo)
VALUES
(1,  N'Office VPN disconnects every 15 minutes on Windows 11',         N'Remote staff on Windows 11 24H2 lose VPN tunnel connectivity every 15 minutes and have to re-authenticate.', @CatTech, @Requester1Id, @Agent1Id, 4, 2, 0),
(2,  N'MFA recovery code needed after replacing phone',               N'Replaced mobile device over the weekend and can no longer approve SSO sign-in prompts for Microsoft 365.', @CatAcct, @Requester2Id, @Agent2Id, 3, 1, 0),
(3,  N'Duplicate charge on December cloud hosting invoice',           N'Monthly infrastructure statement #INV-88412 shows two identical charges for staging SQL compute.', @CatBill, @Requester1Id, @Agent1Id, 3, 2, 0),
(4,  N'CRM export to Excel crashes with timeout error',               N'Exporting quarterly customer pipeline (>5,000 rows) times out after 30 seconds with HTTP 504.', @CatSoft, @Requester2Id, @Agent2Id, 4, 1, 0),
(5,  N'Request second monitor for new finance analyst',               N'Onboarding a new analyst starting next Monday; please prepare a 27-inch USB-C monitor and docking station.', @CatGen,  @Requester1Id, NULL,      2, 1, 1),
(6,  N'Shared conference room projector shows No Signal',             N'HDMI cable in Boardroom B fails to detect laptops; wireless casting is also unavailable.', @CatTech, @Requester2Id, @Agent1Id, 3, 3, 1),
(7,  N'Cannot access Q4 budget folder on SharePoint',                 N'Receiving Access Denied when opening the Finance/Q4-Budget site despite being added to the group.', @CatAcct, @Requester1Id, @Agent2Id, 2, 2, 1),
(8,  N'Adobe Creative Cloud license renewal approval',                N'Design team subscription expires in 10 days; please confirm PO approval and seat count for 6 designers.', @CatBill, @Requester2Id, @Agent1Id, 2, 3, 1),
(9,  N'Desktop Slack notifications delayed by 10 minutes',            N'Direct messages appear immediately on mobile but arrive late on Windows desktop client v4.41.', @CatSoft, @Requester1Id, @Agent2Id, 1, 1, 2),
(10, N'Policy question on using personal headphones in office',       N'Clarifying whether Bluetooth headsets require IT asset registration before pairing with company laptops.', @CatGen,  @Requester2Id, @Agent1Id, 1, 4, 2),
(11, N'Wi-Fi dead zone near 3rd floor east wing desks',               N'Signal strength drops below 1 bar near desks E12-E18 causing frequent Teams audio dropouts.', @CatTech, @Requester1Id, @Agent1Id, 3, 2, 2),
(12, N'Create service account for automated nightly backups',         N'Need a least-privilege service account with read-only access to the reporting archive folder.', @CatAcct, @Requester2Id, @AdminId,  3, 3, 2),
(13, N'Update billing contact email on enterprise Zoom account',      N'Please change billing notifications from old-ap@company.local to finance-ap@company.local.', @CatBill, @Requester1Id, @Agent2Id, 2, 4, 3),
(14, N'ERP inventory screen freezes when scanning barcodes',          N'Warehouse tablet freezes for 8-10 seconds after scanning SKU barcodes ending in leading zeros.', @CatSoft, @Requester2Id, @Agent1Id, 4, 2, 3),
(15, N'Request guest Wi-Fi credentials for client workshop',          N'Hosting 12 external visitors on Friday from 9 AM to 4 PM; need temporary guest SSID vouchers.', @CatGen,  @Requester1Id, @Agent2Id, 2, 3, 3),
(16, N'Laptop battery draining from 100% to 20% in 90 minutes',       N'Dell Latitude 7440 battery health warning appeared on BIOS startup; laptop shuts down unexpectedly.', @CatTech, @Requester2Id, @Agent1Id, 3, 2, 4),
(17, N'Disable former contractor accounts after project handoff',     N'Contract ended yesterday; please revoke VPN, GitLab, and email access for two external contractors.', @CatAcct, @Requester1Id, @AdminId,  4, 4, 4),
(18, N'Clarify VAT breakdown on annual antivirus invoice',            N'Accounting needs itemized tax lines on vendor invoice #AV-2026-109 before releasing wire transfer.', @CatBill, @Requester2Id, @Agent2Id, 2, 1, 4),
(19, N'Outlook calendar invites show wrong timezone for EU clients',  N'Recurring meetings created in UTC+7 shift by one hour for attendees in CET after DST change.', @CatSoft, @Requester1Id, @Agent1Id, 2, 3, 5),
(20, N'How to request software installation for Python & VS Code',    N'Junior data analyst needs standard approval steps to install Python 3.12 and Visual Studio Code.', @CatGen,  @Requester2Id, @Agent2Id, 1, 4, 5),
(21, N'Network printer on 2nd floor jamming on duplex jobs',          N'HP LaserJet M608 paper path jams whenever double-sided PDF documents exceed 10 pages.', @CatTech, @Requester1Id, @Agent1Id, 2, 3, 5),
(22, N'Add new sales rep to Salesforce and email distribution list',  N'Please provision CRM seat and add user to sales-apac@company.local before Tuesday kickoff.', @CatAcct, @Requester2Id, @Agent2Id, 2, 4, 6),
(23, N'Reimbursement receipt upload fails for PDFs over 5 MB',        N'Expense portal returns 413 Payload Too Large when uploading scanned multi-page travel receipts.', @CatBill, @Requester1Id, @Agent1Id, 2, 2, 6),
(24, N'GitLab runner jobs stuck in Pending state',                    N'CI pipeline builds for the customer portal repository have been queued for 40 minutes without starting.', @CatSoft, @Requester2Id, @Agent2Id, 4, 3, 6),
(25, N'Request ergonomic keyboard and vertical mouse',                N'Approved by HR wellness program; requesting ergonomic peripheral bundle for workstation W-42.', @CatGen,  @Requester1Id, NULL,      1, 1, 8),
(26, N'Slow file transfer speeds to office NAS storage',              N'Copying 2 GB video assets to \\nas01\marketing averages 4 MB/s instead of usual 90 MB/s.', @CatTech, @Requester2Id, @Agent1Id, 3, 3, 9),
(27, N'Unlock Active Directory account after travel password change', N'Account locked out repeatedly after updating password while mobile mail app kept old credentials.', @CatAcct, @Requester1Id, @Agent2Id, 3, 4, 10),
(28, N'Cancel unused Jira seats before next quarterly billing cycle', N'Audit found 7 inactive Jira Software licenses that can be downgraded before January renewal.', @CatBill, @Requester2Id, @AdminId,  2, 4, 11),
(29, N'PDF viewer fails to render Vietnamese diacritics in forms',    N'Embedded fonts in HR onboarding PDFs display missing glyphs when opened in browser preview.', @CatSoft, @Requester1Id, @Agent1Id, 2, 3, 12),
(30, N'Schedule quarterly security awareness training session',       N'Need link and attendance tracking instructions for the Q1 phishing simulation and workshop.', @CatGen,  @Requester2Id, @Agent2Id, 1, 4, 14);

DECLARE @CurSeq INT, @Title NVARCHAR(200), @Desc NVARCHAR(MAX), @CatId INT, @CreatorId INT, @AssigneeId INT, @Prio TINYINT, @Stat TINYINT, @DaysAgo INT;
DECLARE @Code VARCHAR(30), @CreatedAt DATETIME2(3), @UpdatedAt DATETIME2(3), @TicketId BIGINT;

DECLARE ticket_cursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT SeqNum, Title, Description, CategoryId, CreatedByUserId, AssignedUserId, Priority, Status, DaysAgo
    FROM @SeedTickets
    ORDER BY SeqNum ASC;

OPEN ticket_cursor;
FETCH NEXT FROM ticket_cursor INTO @CurSeq, @Title, @Desc, @CatId, @CreatorId, @AssigneeId, @Prio, @Stat, @DaysAgo;

WHILE @@FETCH_STATUS = 0
BEGIN
    SET @Code = CONCAT(@YearPrefix, RIGHT('000000' + CAST(@CurSeq AS VARCHAR(10)), 6));
    SET @CreatedAt = DATEADD(HOUR, -((@CurSeq % 8) + 1), DATEADD(DAY, -@DaysAgo, @Now));
    SET @UpdatedAt = DATEADD(HOUR, 2, @CreatedAt);
    IF @UpdatedAt > @Now SET @UpdatedAt = @Now;

    IF NOT EXISTS (SELECT 1 FROM dbo.Tickets WHERE TicketCode = @Code)
    BEGIN
        INSERT INTO dbo.Tickets
        (
            TicketCode, Title, Description, CategoryId, CreatedByUserId, AssignedUserId, Priority, Status, CreatedAt, UpdatedAt
        )
        VALUES
        (
            @Code, @Title, @Desc, @CatId, @CreatorId, @AssigneeId, @Prio, @Stat, @CreatedAt, @UpdatedAt
        );

        SET @TicketId = SCOPE_IDENTITY();

        -- Initial Created history
        INSERT INTO dbo.TicketHistory (TicketId, UserId, Action, OldValue, NewValue, CreatedAt)
        VALUES (@TicketId, @CreatorId, 'Created', NULL, CONCAT(N'Ticket ', @Code, N' created'), @CreatedAt);

        -- Assignment history
        IF @AssigneeId IS NOT NULL
        BEGIN
            DECLARE @AssigneeName NVARCHAR(150) = (SELECT FullName FROM dbo.Users WHERE Id = @AssigneeId);
            INSERT INTO dbo.TicketHistory (TicketId, UserId, Action, OldValue, NewValue, CreatedAt)
            VALUES (@TicketId, @AdminId, 'Assigned', N'Unassigned', @AssigneeName, DATEADD(MINUTE, 20, @CreatedAt));
        END

        -- Status progression history
        DECLARE @ActorId INT = ISNULL(@AssigneeId, @AdminId);
        IF @Stat >= 2
        BEGIN
            INSERT INTO dbo.TicketHistory (TicketId, UserId, Action, OldValue, NewValue, CreatedAt)
            VALUES (@TicketId, @ActorId, 'StatusChanged', N'Open', N'InProgress', DATEADD(MINUTE, 45, @CreatedAt));
        END
        IF @Stat >= 3
        BEGIN
            INSERT INTO dbo.TicketHistory (TicketId, UserId, Action, OldValue, NewValue, CreatedAt)
            VALUES (@TicketId, @ActorId, 'StatusChanged', N'InProgress', N'Resolved', DATEADD(MINUTE, 90, @CreatedAt));
        END
        IF @Stat = 4
        BEGIN
            INSERT INTO dbo.TicketHistory (TicketId, UserId, Action, OldValue, NewValue, CreatedAt)
            VALUES (@TicketId, @ActorId, 'StatusChanged', N'Resolved', N'Closed', DATEADD(MINUTE, 120, @CreatedAt));
        END

        -- Seed Comments (2 comments for tickets 1..22 = 44; 1 comment for tickets 23..30 = 8 -> total 52 comments)
        INSERT INTO dbo.TicketComments (TicketId, UserId, Content, CreatedAt)
        VALUES (
            @TicketId,
            @ActorId,
            CASE (@CurSeq % 5)
                WHEN 0 THEN N'Thank you for reporting this. I have reviewed the initial details and started investigating.'
                WHEN 1 THEN N'Acknowledged. Checking system logs and recent configuration changes now.'
                WHEN 2 THEN N'Thanks for the ticket. I have reproduced the behavior and am preparing a fix.'
                WHEN 3 THEN N'I am coordinating with the relevant team to verify permissions and billing details.'
                ELSE N'Received and prioritized. I will post an update as soon as diagnostics complete.'
            END,
            DATEADD(MINUTE, 30, @CreatedAt)
        );

        IF @CurSeq <= 22
        BEGIN
            INSERT INTO dbo.TicketComments (TicketId, UserId, Content, CreatedAt)
            VALUES (
                @TicketId,
                CASE WHEN @Stat IN (3, 4) THEN @ActorId ELSE @CreatorId END,
                CASE
                    WHEN @Stat IN (3, 4) THEN N'Resolution applied and verified. Please let us know if you observe any further issues.'
                    ELSE N'Thanks for the quick response! I can be available for a quick screen-share if you need extra logs.'
                END,
                DATEADD(MINUTE, 75, @CreatedAt)
            );
        END
    END

    FETCH NEXT FROM ticket_cursor INTO @CurSeq, @Title, @Desc, @CatId, @CreatorId, @AssigneeId, @Prio, @Stat, @DaysAgo;
END

CLOSE ticket_cursor;
DEALLOCATE ticket_cursor;

-- ============================================================================
-- 4. Synchronize TicketCodeSequences so next created ticket continues cleanly
-- ============================================================================
IF NOT EXISTS (SELECT 1 FROM dbo.TicketCodeSequences WHERE [Year] = @Year)
BEGIN
    INSERT INTO dbo.TicketCodeSequences ([Year], LastNumber) VALUES (@Year, 30);
END
ELSE
BEGIN
    UPDATE dbo.TicketCodeSequences
    SET LastNumber = CASE WHEN LastNumber < 30 THEN 30 ELSE LastNumber END
    WHERE [Year] = @Year;
END
GO
