/* P02 EL-W02-02 (SQL Server) - PREPARED ONLY. NOT EXECUTED (no SQL Server test instance).
   FOR REVIEW AND EXECUTION BY THE AUTHORIZED ENVIRONMENT OWNER ONLY.
   Same column-level grants as integration/db/postgres/06_reader_grants_p02_step2.sql:
   no money columns, no customer, no notes, no investor party names. */
USE [EasyLiftDb];   -- <- the target EasyLift database
GO
GRANT SELECT ON OBJECT::[dbo].[SubRentalOrders] (
    [Id], [SubRentalOrderNumber], [SupplierId], [Status],
    [RentalStartDate], [RentalEndDate], [ExpectedReturnDate], [ActualReturnDate],
    [LinkedQuotationId], [LinkedSalesOrderId], [LinkedRentalOrderId],
    [EquipmentCategoryId], [PlateNumber], [DriverIncluded], [Quantity], [IsDeleted]
) TO [easylift_intel_reader];

GRANT SELECT ON OBJECT::[dbo].[EquipmentOwnershipShares] (
    [Id], [EquipmentId], [PartyType], [SharePercentage], [IsDeleted]
) TO [easylift_intel_reader];
GO
-- Check: the reader must NOT be able to read money or names (expect "permission denied" on both):
--   EXECUTE AS USER = 'easylift_intel_reader';
--   SELECT TOP 1 [UnitRate] FROM [dbo].[SubRentalOrders];
--   SELECT TOP 1 [PartyName] FROM [dbo].[EquipmentOwnershipShares];
--   REVERT;
