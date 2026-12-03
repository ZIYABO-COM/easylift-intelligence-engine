/* P01 R2-F on SQL Server - FOR REVIEW AND EXECUTION BY THE AUTHORIZED ENVIRONMENT OWNER ONLY.
   The preview reads all facts in ONE read-only SNAPSHOT transaction. SQL Server allows SNAPSHOT isolation only
   when ALLOW_SNAPSHOT_ISOLATION is ON. This keeps row versions in tempdb (more tempdb use); it does NOT change the
   isolation level of existing EasyLift transactions (READ_COMMITTED_SNAPSHOT is a separate setting and is NOT changed).
   Plan a maintenance window, check tempdb sizing, and get explicit authorization first. */
-- 1. Current state (read-only).
SELECT name, snapshot_isolation_state_desc, is_read_committed_snapshot_on FROM sys.databases WHERE name = N'EasyLiftDb';
GO
-- 2. Enable (environment owner only; uncomment after authorization).
-- ALTER DATABASE [EasyLiftDb] SET ALLOW_SNAPSHOT_ISOLATION ON;
-- GO
-- 3. Verify: snapshot_isolation_state_desc must be ON.
-- SELECT name, snapshot_isolation_state_desc FROM sys.databases WHERE name = N'EasyLiftDb';
