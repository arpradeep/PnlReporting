IF DB_ID(N'PnlReporting') IS NULL
    CREATE DATABASE PnlReporting;
GO
-- The web/API startup creates the Identity and reporting tables on a fresh database.
-- For production schema changes, add and apply EF Core migrations instead of EnsureCreated.
