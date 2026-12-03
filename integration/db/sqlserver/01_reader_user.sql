/* P01 R2-C (SQL Server) - FOR REVIEW AND EXECUTION BY THE AUTHORIZED ENVIRONMENT OWNER ONLY.
   Not executed by the developer. Do not run on a shared or production server without explicit authorization.
   Creates a read-only login/user for the Intelligence preview with SELECT on exactly the 6 tables it reads.
   Replace the database name and the placeholder password before running. Never commit a real password. */
USE [master];
GO
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'easylift_intel_reader')
    CREATE LOGIN [easylift_intel_reader] WITH PASSWORD = N'PUT_YOUR_OWN_PASSWORD_HERE',
        CHECK_POLICY = ON, DEFAULT_DATABASE = [EasyLiftDb];
GO
USE [EasyLiftDb];   -- <- the target EasyLift database
GO
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'easylift_intel_reader')
    CREATE USER [easylift_intel_reader] FOR LOGIN [easylift_intel_reader] WITH DEFAULT_SCHEMA = [dbo];
GO
-- Read access to exactly the 6 tables the preview reads. No database roles (no db_datareader, no db_owner).
GRANT SELECT ON OBJECT::[dbo].[Quotations]       TO [easylift_intel_reader];
GRANT SELECT ON OBJECT::[dbo].[QuotationLines]   TO [easylift_intel_reader];
GRANT SELECT ON OBJECT::[dbo].[Equipment]        TO [easylift_intel_reader];
GRANT SELECT ON OBJECT::[dbo].[RentalOrders]     TO [easylift_intel_reader];
GRANT SELECT ON OBJECT::[dbo].[RentalOrderLines] TO [easylift_intel_reader];
GRANT SELECT ON OBJECT::[dbo].[Mobilizations]    TO [easylift_intel_reader];
GO
-- Belt and braces: explicitly deny writes and DDL on the schema (DENY wins over any later GRANT).
DENY INSERT, UPDATE, DELETE, ALTER, EXECUTE, REFERENCES, CONTROL, TAKE OWNERSHIP ON SCHEMA::[dbo] TO [easylift_intel_reader];
DENY CREATE TABLE, CREATE VIEW, CREATE PROCEDURE, CREATE FUNCTION, CREATE SCHEMA TO [easylift_intel_reader];
GO
