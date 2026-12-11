/* =====================================================================
   FinTracker - Step 3 (OPTIONAL): sample data for a quick demo.
   Skip this if you will import your own Excel file.
   Monthly invoice rows and recurring action items are created by the
   app automatically when you open the Monthly Tracker.
   ===================================================================== */

IF NOT EXISTS (SELECT 1 FROM dbo.Projects)
BEGIN
    INSERT INTO dbo.People (FullName, Email, Role) VALUES
        (N'Anita Sharma',  N'anita.sharma@example.com',  N'Partner'),
        (N'Rahul Verma',   N'rahul.verma@example.com',   N'Director'),
        (N'Priya Nair',    N'priya.nair@example.com',    N'Director'),
        (N'Karan Mehta',   N'karan.mehta@example.com',   N'Manager'),
        (N'Sneha Iyer',    N'sneha.iyer@example.com',    N'Manager');

    INSERT INTO dbo.Clients (Name) VALUES (N'Acme Industries'), (N'Globex Retail'), (N'Initech Bank');

    INSERT INTO dbo.ServiceAreas (Name) VALUES (N'Audit & Assurance'), (N'Tax'), (N'Consulting');

    DECLARE @partner INT = (SELECT PersonId FROM dbo.People WHERE FullName = N'Anita Sharma');
    DECLARE @dir1    INT = (SELECT PersonId FROM dbo.People WHERE FullName = N'Rahul Verma');
    DECLARE @dir2    INT = (SELECT PersonId FROM dbo.People WHERE FullName = N'Priya Nair');
    DECLARE @mgr1    INT = (SELECT PersonId FROM dbo.People WHERE FullName = N'Karan Mehta');
    DECLARE @mgr2    INT = (SELECT PersonId FROM dbo.People WHERE FullName = N'Sneha Iyer');

    DECLARE @acme    INT = (SELECT ClientId FROM dbo.Clients WHERE Name = N'Acme Industries');
    DECLARE @globex  INT = (SELECT ClientId FROM dbo.Clients WHERE Name = N'Globex Retail');
    DECLARE @initech INT = (SELECT ClientId FROM dbo.Clients WHERE Name = N'Initech Bank');

    DECLARE @audit   INT = (SELECT ServiceAreaId FROM dbo.ServiceAreas WHERE Name = N'Audit & Assurance');
    DECLARE @tax     INT = (SELECT ServiceAreaId FROM dbo.ServiceAreas WHERE Name = N'Tax');
    DECLARE @cons    INT = (SELECT ServiceAreaId FROM dbo.ServiceAreas WHERE Name = N'Consulting');

    INSERT INTO dbo.Projects (WbsL2, WbsDescription, ClientId, PartnerId, DirectorId, ManagerId, ServiceAreaId, BillingType, StartDate) VALUES
        (N'IN-ACM-0101', N'Statutory audit FY26',          @acme,    @partner, @dir1, @mgr1, @audit, N'Direct',  '2026-04-01'),
        (N'IN-ACM-0102', N'Transfer pricing study',        @acme,    @partner, @dir2, @mgr2, @tax,   N'Direct',  '2026-06-01'),
        (N'IN-GLX-0201', N'ERP implementation support',    @globex,  @partner, @dir1, @mgr1, @cons,  N'Central', '2026-01-01'),
        (N'IN-INI-0301', N'Internal audit - retail branch', @initech, @partner, @dir2, @mgr2, @audit, N'Direct',  '2026-05-01');

    DECLARE @glx INT = (SELECT ProjectId FROM dbo.Projects WHERE WbsL2 = N'IN-GLX-0201');
    INSERT INTO dbo.RecurringActions (ProjectId, Title, Frequency, DueDay, StartMonth)
    VALUES (@glx, N'Send timesheet for approval', N'Monthly', 3, DATEFROMPARTS(YEAR(GETDATE()), MONTH(GETDATE()), 1));

    DECLARE @acm1 INT = (SELECT ProjectId FROM dbo.Projects WHERE WbsL2 = N'IN-ACM-0101');
    INSERT INTO dbo.ActionItems (ProjectId, Title, Source, Status, Priority, DueDate)
    VALUES (@acm1, N'Get revised fee letter signed by client', N'Manual', N'Open', N'High', DATEADD(DAY, 7, CAST(GETDATE() AS DATE)));

    INSERT INTO dbo.ProjectNotes (ProjectId, NoteDate, NoteText)
    VALUES (@acm1, CAST(GETDATE() AS DATE), N'Kick-off done. Fee letter revision under discussion with client CFO.');
END
GO
