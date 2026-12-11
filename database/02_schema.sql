/* =====================================================================
   FinTracker - Step 2: schema
   Safe to re-run: every object is created only if it does not exist.
   Run against the FinTracker database:   USE [FinTracker];

   Tables
   ------
   People            Partners, Directors and Managers (one row per person/role)
   Clients           Client master
   ServiceAreas      Service area lookup
   Projects          One row per WBS-L2 (the engagement)
   InvoiceTracking   One row per Direct-billed project per month
   RecurringActions  Templates that generate an action item every period
   ActionItems       Every task: manual, invoice-driven or recurring
   ActionItemUpdates Dated progress updates against an action item
   GeneralActionItems       Action items not tied to any project, allocated to a person
   GeneralActionItemUpdates Dated progress updates against a general action item
   GeneralUpdates    Free-text updates for a WBS-L2, stamped with date and time
   ProjectNotes      Dated comment history per project
   AuditLog          Who changed what and when
   ===================================================================== */

/* ---------- People ---------- */
IF OBJECT_ID(N'dbo.People', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.People
    (
        PersonId    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_People PRIMARY KEY,
        FullName    NVARCHAR(150)     NOT NULL,
        Email       NVARCHAR(200)     NULL,
        Role        NVARCHAR(20)      NOT NULL,
        IsActive    BIT               NOT NULL CONSTRAINT DF_People_IsActive DEFAULT (1),
        CreatedAt   DATETIME2(0)      NOT NULL CONSTRAINT DF_People_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT CK_People_Role CHECK (Role IN (N'Partner', N'Director', N'Manager')),
        CONSTRAINT UQ_People_Name_Role UNIQUE (FullName, Role)
    );
END
GO

/* ---------- Clients ---------- */
IF OBJECT_ID(N'dbo.Clients', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Clients
    (
        ClientId    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Clients PRIMARY KEY,
        Name        NVARCHAR(200)     NOT NULL,
        IsActive    BIT               NOT NULL CONSTRAINT DF_Clients_IsActive DEFAULT (1),
        CreatedAt   DATETIME2(0)      NOT NULL CONSTRAINT DF_Clients_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT UQ_Clients_Name UNIQUE (Name)
    );
END
GO

/* ---------- ServiceAreas ---------- */
IF OBJECT_ID(N'dbo.ServiceAreas', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ServiceAreas
    (
        ServiceAreaId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ServiceAreas PRIMARY KEY,
        Name          NVARCHAR(150)     NOT NULL,
        IsActive      BIT               NOT NULL CONSTRAINT DF_ServiceAreas_IsActive DEFAULT (1),
        CONSTRAINT UQ_ServiceAreas_Name UNIQUE (Name)
    );
END
GO

/* ---------- Projects (one row per WBS-L2) ---------- */
IF OBJECT_ID(N'dbo.Projects', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Projects
    (
        ProjectId       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Projects PRIMARY KEY,
        WbsL2           NVARCHAR(50)      NOT NULL,
        WbsDescription  NVARCHAR(500)     NULL,
        ClientId        INT               NOT NULL CONSTRAINT FK_Projects_Clients      REFERENCES dbo.Clients(ClientId),
        PartnerId       INT               NOT NULL CONSTRAINT FK_Projects_Partner      REFERENCES dbo.People(PersonId),
        DirectorId      INT               NULL     CONSTRAINT FK_Projects_Director     REFERENCES dbo.People(PersonId),
        ManagerId       INT               NOT NULL CONSTRAINT FK_Projects_Manager      REFERENCES dbo.People(PersonId),
        ServiceAreaId   INT               NULL     CONSTRAINT FK_Projects_ServiceAreas REFERENCES dbo.ServiceAreas(ServiceAreaId),
        BillingType     NVARCHAR(10)      NOT NULL CONSTRAINT DF_Projects_BillingType DEFAULT (N'Direct'),
        Status          NVARCHAR(10)      NOT NULL CONSTRAINT DF_Projects_Status      DEFAULT (N'Active'),
        StartDate       DATE              NULL,
        ClosedDate      DATE              NULL,
        ClosureReason   NVARCHAR(500)     NULL,
        CreatedAt       DATETIME2(0)      NOT NULL CONSTRAINT DF_Projects_CreatedAt DEFAULT (SYSUTCDATETIME()),
        UpdatedAt       DATETIME2(0)      NOT NULL CONSTRAINT DF_Projects_UpdatedAt DEFAULT (SYSUTCDATETIME()),
        UpdatedBy       NVARCHAR(100)     NULL,
        CONSTRAINT UQ_Projects_WbsL2 UNIQUE (WbsL2),
        CONSTRAINT CK_Projects_BillingType CHECK (BillingType IN (N'Direct', N'Central')),
        CONSTRAINT CK_Projects_Status      CHECK (Status IN (N'Active', N'Closed')),
        CONSTRAINT CK_Projects_Closed      CHECK (Status = N'Active' OR ClosedDate IS NOT NULL)
    );

    CREATE INDEX IX_Projects_Partner  ON dbo.Projects (PartnerId, Status);
    CREATE INDEX IX_Projects_Manager  ON dbo.Projects (ManagerId, Status);
    CREATE INDEX IX_Projects_Client   ON dbo.Projects (ClientId);
END
GO

/* ---------- ProjectFinancials (NSR and WIP per WBS-L2) ---------- */
IF OBJECT_ID(N'dbo.ProjectFinancials', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProjectFinancials
    (
        WbsCode NVARCHAR(50)  NOT NULL CONSTRAINT PK_ProjectFinancials PRIMARY KEY,
        Nsr     DECIMAL(18,2) NOT NULL CONSTRAINT DF_ProjectFinancials_Nsr DEFAULT (0),
        Wip     DECIMAL(18,2) NOT NULL CONSTRAINT DF_ProjectFinancials_Wip DEFAULT (0),
        CONSTRAINT FK_ProjectFinancials_Projects
            FOREIGN KEY (WbsCode) REFERENCES dbo.Projects(WbsL2)
            ON UPDATE CASCADE
            ON DELETE CASCADE
    );
END
GO

/* ---------- InvoiceTracking (Direct projects only, one row per month) ---------- */
IF OBJECT_ID(N'dbo.InvoiceTracking', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InvoiceTracking
    (
        InvoiceTrackingId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_InvoiceTracking PRIMARY KEY,
        ProjectId         INT               NOT NULL CONSTRAINT FK_InvoiceTracking_Projects REFERENCES dbo.Projects(ProjectId),
        PeriodMonth       DATE              NOT NULL,   -- always the 1st of the month
        Status            NVARCHAR(15)      NOT NULL CONSTRAINT DF_InvoiceTracking_Status DEFAULT (N'Pending'),
        InvoiceNumber     NVARCHAR(50)      NULL,       -- optional
        InvoiceAmount     DECIMAL(18,2)     NULL,       -- optional
        InvoiceDate       DATE              NULL,       -- optional
        Remarks           NVARCHAR(1000)    NULL,
        UpdatedAt         DATETIME2(0)      NOT NULL CONSTRAINT DF_InvoiceTracking_UpdatedAt DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT UQ_InvoiceTracking_Project_Month UNIQUE (ProjectId, PeriodMonth),
        CONSTRAINT CK_InvoiceTracking_Status CHECK (Status IN (N'Pending', N'ToBeRaised', N'OnHold', N'Raised', N'NotRequired')),
        CONSTRAINT CK_InvoiceTracking_Month  CHECK (DAY(PeriodMonth) = 1)
    );

    CREATE INDEX IX_InvoiceTracking_Month ON dbo.InvoiceTracking (PeriodMonth, Status);
END
GO

/* ---------- RecurringActions (templates) ---------- */
IF OBJECT_ID(N'dbo.RecurringActions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RecurringActions
    (
        RecurringActionId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_RecurringActions PRIMARY KEY,
        ProjectId         INT               NOT NULL CONSTRAINT FK_RecurringActions_Projects REFERENCES dbo.Projects(ProjectId),
        Title             NVARCHAR(300)     NOT NULL,
        Description       NVARCHAR(1000)    NULL,
        Frequency         NVARCHAR(10)      NOT NULL CONSTRAINT DF_RecurringActions_Frequency DEFAULT (N'Monthly'),
        DueDay            TINYINT           NOT NULL CONSTRAINT DF_RecurringActions_DueDay    DEFAULT (5),
        StartMonth        DATE              NOT NULL,
        EndMonth          DATE              NULL,
        IsActive          BIT               NOT NULL CONSTRAINT DF_RecurringActions_IsActive  DEFAULT (1),
        CreatedAt         DATETIME2(0)      NOT NULL CONSTRAINT DF_RecurringActions_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT CK_RecurringActions_Frequency CHECK (Frequency IN (N'Monthly', N'Quarterly')),
        CONSTRAINT CK_RecurringActions_DueDay    CHECK (DueDay BETWEEN 1 AND 28),
        CONSTRAINT CK_RecurringActions_Start     CHECK (DAY(StartMonth) = 1)
    );

    CREATE INDEX IX_RecurringActions_Project ON dbo.RecurringActions (ProjectId, IsActive);
END
GO

/* ---------- ActionItems ---------- */
IF OBJECT_ID(N'dbo.ActionItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ActionItems
    (
        ActionItemId      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ActionItems PRIMARY KEY,
        ProjectId         INT               NOT NULL CONSTRAINT FK_ActionItems_Projects         REFERENCES dbo.Projects(ProjectId),
        Title             NVARCHAR(300)     NOT NULL,
        Description       NVARCHAR(1000)    NULL,
        Source            NVARCHAR(10)      NOT NULL CONSTRAINT DF_ActionItems_Source   DEFAULT (N'Manual'),
        Status            NVARCHAR(12)      NOT NULL CONSTRAINT DF_ActionItems_Status   DEFAULT (N'Open'),
        Priority          NVARCHAR(6)       NOT NULL CONSTRAINT DF_ActionItems_Priority DEFAULT (N'Normal'),
        DueDate           DATE              NULL,
        PeriodMonth       DATE              NULL,       -- set for invoice / recurring items
        InvoiceTrackingId INT               NULL     CONSTRAINT FK_ActionItems_InvoiceTracking  REFERENCES dbo.InvoiceTracking(InvoiceTrackingId),
        RecurringActionId INT               NULL     CONSTRAINT FK_ActionItems_RecurringActions REFERENCES dbo.RecurringActions(RecurringActionId),
        CompletedDate     DATE              NULL,
        CreatedAt         DATETIME2(0)      NOT NULL CONSTRAINT DF_ActionItems_CreatedAt DEFAULT (SYSUTCDATETIME()),
        UpdatedAt         DATETIME2(0)      NOT NULL CONSTRAINT DF_ActionItems_UpdatedAt DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT CK_ActionItems_Source   CHECK (Source   IN (N'Manual', N'Invoice', N'Recurring')),
        CONSTRAINT CK_ActionItems_Status   CHECK (Status   IN (N'Open', N'InProgress', N'Done', N'Cancelled')),
        CONSTRAINT CK_ActionItems_Priority CHECK (Priority IN (N'Low', N'Normal', N'High'))
    );

    CREATE INDEX IX_ActionItems_Project_Status ON dbo.ActionItems (ProjectId, Status);
    CREATE INDEX IX_ActionItems_Status_Due     ON dbo.ActionItems (Status, DueDate);

    -- one action item per invoice-tracking row, one per recurring template per month
    CREATE UNIQUE INDEX UX_ActionItems_Invoice   ON dbo.ActionItems (InvoiceTrackingId)
        WHERE InvoiceTrackingId IS NOT NULL;
    CREATE UNIQUE INDEX UX_ActionItems_Recurring ON dbo.ActionItems (RecurringActionId, PeriodMonth)
        WHERE RecurringActionId IS NOT NULL;
END
GO

/* ---------- ActionItemUpdates (progress log per action item) ---------- */
IF OBJECT_ID(N'dbo.ActionItemUpdates', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ActionItemUpdates
    (
        UpdateId      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ActionItemUpdates PRIMARY KEY,
        ActionItemId  INT               NOT NULL CONSTRAINT FK_ActionItemUpdates_ActionItems REFERENCES dbo.ActionItems(ActionItemId),
        UpdateDate    DATE              NOT NULL,
        [UpdateText]  NVARCHAR(2000)    NOT NULL,
        CreatedAt     DATETIME2(0)      NOT NULL CONSTRAINT DF_ActionItemUpdates_CreatedAt DEFAULT (SYSUTCDATETIME())
    );

    CREATE INDEX IX_ActionItemUpdates_Item ON dbo.ActionItemUpdates (ActionItemId, UpdateDate DESC);
END
GO

/* ---------- GeneralActionItems (tasks not tied to a project, allocated to a person) ---------- */
IF OBJECT_ID(N'dbo.GeneralActionItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.GeneralActionItems
    (
        GeneralActionItemId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_GeneralActionItems PRIMARY KEY,
        PersonId            INT               NOT NULL CONSTRAINT FK_GeneralActionItems_People REFERENCES dbo.People(PersonId),
        Title               NVARCHAR(300)     NOT NULL,
        Description         NVARCHAR(1000)    NULL,
        Status              NVARCHAR(12)      NOT NULL CONSTRAINT DF_GeneralActionItems_Status   DEFAULT (N'Open'),
        Priority            NVARCHAR(6)       NOT NULL CONSTRAINT DF_GeneralActionItems_Priority DEFAULT (N'Normal'),
        DueDate             DATE              NULL,
        CompletedDate       DATE              NULL,
        CreatedAt           DATETIME2(0)      NOT NULL CONSTRAINT DF_GeneralActionItems_CreatedAt DEFAULT (SYSUTCDATETIME()),
        UpdatedAt           DATETIME2(0)      NOT NULL CONSTRAINT DF_GeneralActionItems_UpdatedAt DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT CK_GeneralActionItems_Status   CHECK (Status   IN (N'Open', N'InProgress', N'Done', N'Cancelled')),
        CONSTRAINT CK_GeneralActionItems_Priority CHECK (Priority IN (N'Low', N'Normal', N'High'))
    );

    CREATE INDEX IX_GeneralActionItems_Person_Status ON dbo.GeneralActionItems (PersonId, Status);
    CREATE INDEX IX_GeneralActionItems_Status_Due    ON dbo.GeneralActionItems (Status, DueDate);
END
GO

/* ---------- GeneralActionItemUpdates (progress log per general action item) ---------- */
IF OBJECT_ID(N'dbo.GeneralActionItemUpdates', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.GeneralActionItemUpdates
    (
        UpdateId            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_GeneralActionItemUpdates PRIMARY KEY,
        GeneralActionItemId INT               NOT NULL CONSTRAINT FK_GeneralActionItemUpdates_Items REFERENCES dbo.GeneralActionItems(GeneralActionItemId),
        UpdateDate          DATE              NOT NULL,
        [UpdateText]        NVARCHAR(2000)    NOT NULL,
        CreatedAt           DATETIME2(0)      NOT NULL CONSTRAINT DF_GeneralActionItemUpdates_CreatedAt DEFAULT (SYSUTCDATETIME())
    );

    CREATE INDEX IX_GeneralActionItemUpdates_Item ON dbo.GeneralActionItemUpdates (GeneralActionItemId, UpdateDate DESC);
END
GO

/* ---------- GeneralUpdates (free-text update for a WBS-L2, stamped with date and time) ---------- */
IF OBJECT_ID(N'dbo.GeneralUpdates', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.GeneralUpdates
    (
        GeneralUpdateId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_GeneralUpdates PRIMARY KEY,
        ProjectId       INT               NOT NULL CONSTRAINT FK_GeneralUpdates_Projects REFERENCES dbo.Projects(ProjectId),
        [UpdateText]    NVARCHAR(2000)    NOT NULL,
        CreatedAt       DATETIME2(0)      NOT NULL CONSTRAINT DF_GeneralUpdates_CreatedAt DEFAULT (SYSUTCDATETIME())   -- UTC
    );

    CREATE INDEX IX_GeneralUpdates_Project ON dbo.GeneralUpdates (ProjectId, CreatedAt DESC);
END
GO

/* ---------- ProjectNotes ---------- */
IF OBJECT_ID(N'dbo.ProjectNotes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProjectNotes
    (
        NoteId      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProjectNotes PRIMARY KEY,
        ProjectId   INT               NOT NULL CONSTRAINT FK_ProjectNotes_Projects REFERENCES dbo.Projects(ProjectId),
        NoteDate    DATE              NOT NULL,
        NoteText    NVARCHAR(MAX)     NOT NULL,
        CreatedAt   DATETIME2(0)      NOT NULL CONSTRAINT DF_ProjectNotes_CreatedAt DEFAULT (SYSUTCDATETIME())
    );

    CREATE INDEX IX_ProjectNotes_Project ON dbo.ProjectNotes (ProjectId, NoteDate DESC);
END
GO

/* ---------- AuditLog ---------- */
IF OBJECT_ID(N'dbo.AuditLog', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLog
    (
        AuditId     BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditLog PRIMARY KEY,
        EntityName  NVARCHAR(50)         NOT NULL,
        EntityId    INT                  NOT NULL,
        Action      NVARCHAR(30)         NOT NULL,
        Details     NVARCHAR(2000)       NULL,
        ChangedBy   NVARCHAR(100)        NULL,
        ChangedAt   DATETIME2(0)         NOT NULL CONSTRAINT DF_AuditLog_ChangedAt DEFAULT (SYSUTCDATETIME())
    );

    CREATE INDEX IX_AuditLog_Entity ON dbo.AuditLog (EntityName, EntityId);
END
GO

/* ---------- Reporting view: current state of every project ---------- */
CREATE OR ALTER VIEW dbo.vw_ProjectOverview
AS
SELECT  p.ProjectId,
        p.WbsL2,
        p.WbsDescription,
        c.Name           AS ClientName,
        pp.FullName      AS PartnerName,
        pd.FullName      AS DirectorName,
        pm.FullName      AS ManagerName,
        sa.Name          AS ServiceArea,
        p.BillingType,
        p.Status,
        (SELECT COUNT(*) FROM dbo.ActionItems a
          WHERE a.ProjectId = p.ProjectId AND a.Status IN (N'Open', N'InProgress')) AS OpenActionItems
FROM    dbo.Projects p
JOIN    dbo.Clients  c  ON c.ClientId  = p.ClientId
JOIN    dbo.People   pp ON pp.PersonId = p.PartnerId
LEFT JOIN dbo.People pd ON pd.PersonId = p.DirectorId
JOIN    dbo.People   pm ON pm.PersonId = p.ManagerId
LEFT JOIN dbo.ServiceAreas sa ON sa.ServiceAreaId = p.ServiceAreaId;
GO
