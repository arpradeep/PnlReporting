IF DB_ID(N'PnlReporting') IS NULL
    CREATE DATABASE PnlReporting;
GO
-- The API startup creates the initial schema and applies the additive compatibility
-- updates below for existing local databases. For production, use EF Core migrations.
IF DB_ID(N'PnlReporting') IS NOT NULL
BEGIN
    USE PnlReporting;
    IF COL_LENGTH(N'dbo.AspNetUsers', N'RequestedRole') IS NULL
        ALTER TABLE dbo.AspNetUsers ADD RequestedRole nvarchar(max) NOT NULL CONSTRAINT DF_AspNetUsers_RequestedRole DEFAULT N'Viewer' WITH VALUES;
    IF COL_LENGTH(N'dbo.AspNetUsers', N'RoleApproved') IS NULL
        ALTER TABLE dbo.AspNetUsers ADD RoleApproved bit NOT NULL CONSTRAINT DF_AspNetUsers_RoleApproved DEFAULT (1) WITH VALUES;
    IF OBJECT_ID(N'dbo.PnlRecordSequence', N'SO') IS NULL
        EXEC(N'CREATE SEQUENCE dbo.PnlRecordSequence AS bigint START WITH 1 INCREMENT BY 1');
    IF OBJECT_ID(N'dbo.NegativePnL', N'U') IS NULL
        CREATE TABLE dbo.NegativePnL (
            Id bigint NOT NULL CONSTRAINT DF_NegativePnL_Id DEFAULT (NEXT VALUE FOR dbo.PnlRecordSequence) CONSTRAINT PK_NegativePnL PRIMARY KEY,
            SourceSystem nvarchar(100) NOT NULL,
            AccountNumber int NOT NULL,
            PnlAmount int NOT NULL,
            FeedType int NOT NULL,
            BusinessDate date NOT NULL,
            ReceivedDate datetime2 NOT NULL,
            ProcessedDate datetime2 NOT NULL,
            MessageId nvarchar(100) NULL,
            Status int NOT NULL,
            ExclusionReason nvarchar(max) NULL
        );
END
