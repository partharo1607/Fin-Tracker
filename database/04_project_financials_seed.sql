/* =====================================================================
   FinTracker - Step 4 (OPTIONAL): seed random NSR & WIP for projects
   Idempotent: inserts one row per WBS-L2 that does not yet have a row
   in dbo.ProjectFinancials.
   ===================================================================== */

;WITH Numbered AS (
    SELECT WbsL2, ROW_NUMBER() OVER (ORDER BY ProjectId) AS rn
    FROM dbo.Projects
)
INSERT INTO dbo.ProjectFinancials (WbsCode, Nsr, Wip)
SELECT
    n.WbsL2,
    CAST((ABS(CHECKSUM(NEWID())) % 2000 + 100) * 1000 AS DECIMAL(18,2)) AS Nsr,
    CAST(
        CASE WHEN n.rn % 2 = 0 THEN 1 ELSE -1 END * ((ABS(CHECKSUM(NEWID())) % 450 + 10) * 1000)
        AS DECIMAL(18,2)
    ) AS Wip
FROM Numbered n
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.ProjectFinancials pf WHERE pf.WbsCode = n.WbsL2
);
GO
