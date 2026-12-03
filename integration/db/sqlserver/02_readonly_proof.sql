/* P01 R2-C (SQL Server) - denied-write proof. FOR THE AUTHORIZED ENVIRONMENT OWNER; run on a NON-PRODUCTION copy.
   Every write attempt runs as the reader inside a transaction that is always rolled back.
   Expected: every attempt prints "DENIED (as expected)". Any "ALLOWED" line is a failure. */
USE [EasyLiftDb];
GO
SET NOCOUNT ON;
DECLARE @tests TABLE (name nvarchar(100), sql nvarchar(max));
INSERT INTO @tests VALUES
 (N'UPDATE Quotations',        N'UPDATE TOP (1) [dbo].[Quotations] SET [Notes] = [Notes];'),
 (N'DELETE QuotationLines',    N'DELETE TOP (1) FROM [dbo].[QuotationLines] WHERE 1 = 0;'),
 (N'UPDATE Equipment',         N'UPDATE TOP (1) [dbo].[Equipment] SET [Name] = [Name];'),
 (N'INSERT Mobilizations',     N'INSERT INTO [dbo].[Mobilizations] DEFAULT VALUES;'),
 (N'CREATE TABLE',             N'CREATE TABLE [dbo].[intel_probe] (id int);'),
 (N'SELECT Customers (no grant)', N'SELECT TOP (1) 1 FROM [dbo].[Customers];');
DECLARE @name nvarchar(100), @sql nvarchar(max);
DECLARE c CURSOR LOCAL FAST_FORWARD FOR SELECT name, sql FROM @tests;
OPEN c; FETCH NEXT FROM c INTO @name, @sql;
WHILE @@FETCH_STATUS = 0
BEGIN
    BEGIN TRY
        BEGIN TRANSACTION;
        EXECUTE AS USER = N'easylift_intel_reader';
        EXEC sp_executesql @sql;
        REVERT;
        ROLLBACK TRANSACTION;
        PRINT @name + N': ALLOWED  <-- FAILURE';
    END TRY
    BEGIN CATCH
        IF USER_NAME() = N'easylift_intel_reader' REVERT;
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        PRINT @name + N': DENIED (as expected) - ' + ERROR_MESSAGE();
    END CATCH;
    FETCH NEXT FROM c INTO @name, @sql;
END
CLOSE c; DEALLOCATE c;
-- Positive control: the 6 permitted reads work.
EXECUTE AS USER = N'easylift_intel_reader';
SELECT (SELECT COUNT(*) FROM [dbo].[Quotations]) AS quotations, (SELECT COUNT(*) FROM [dbo].[QuotationLines]) AS lines,
       (SELECT COUNT(*) FROM [dbo].[Equipment]) AS equipment, (SELECT COUNT(*) FROM [dbo].[RentalOrders]) AS orders,
       (SELECT COUNT(*) FROM [dbo].[RentalOrderLines]) AS order_lines, (SELECT COUNT(*) FROM [dbo].[Mobilizations]) AS mobilizations;
REVERT;
GO
