/*
    MiniHelpdesk - 001_CreateDatabase.sql
    Creates the MiniHelpdeskDB database if it does not already exist.
    Compatible with SQL Server 2016 and later.
*/
IF DB_ID(N'MiniHelpdeskDB') IS NULL
BEGIN
    CREATE DATABASE [MiniHelpdeskDB];
END
GO
