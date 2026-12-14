-- Creates the database and a least-privilege login for the API.
-- Run by the db-init service as sa; the API itself never connects as sa.
-- Variables: $(AppPassword)

IF DB_ID(N'Ledgerline') IS NULL
    CREATE DATABASE Ledgerline;
GO

IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'ledgerline_app')
    CREATE LOGIN ledgerline_app WITH PASSWORD = N'$(AppPassword)', CHECK_POLICY = ON, DEFAULT_DATABASE = Ledgerline;
ELSE
    ALTER LOGIN ledgerline_app WITH PASSWORD = N'$(AppPassword)';
GO

USE Ledgerline;
GO

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'ledgerline_app')
    CREATE USER ledgerline_app FOR LOGIN ledgerline_app;

ALTER ROLE db_datareader ADD MEMBER ledgerline_app;
ALTER ROLE db_datawriter ADD MEMBER ledgerline_app;
GO
