/* =====================================================================
   FinTracker - Step 1: create the database
   Run this once in SSMS / Azure Data Studio connected to your local
   SQL Server (e.g. (localdb)\MSSQLLocalDB or .\SQLEXPRESS).

   NOTE: The API can also do this for you automatically on first run
   (see "Database:AutoInitialize" in appsettings.json). Running the
   scripts manually is only needed if you prefer to create it yourself.
   ===================================================================== */

IF DB_ID(N'FinTracker') IS NULL
BEGIN
    CREATE DATABASE [FinTracker];
END
GO
