-- Chạy bằng sqlcmd (cần SQLCMD mode vì dùng biến $(DB_NAME)):
--   sqlcmd -C -S <host> -U sa -b -i data/user_management/schema.sql -v DB_NAME=UserManagement
-- Idempotent: chạy lại nhiều lần vẫn an toàn.

IF DB_ID('$(DB_NAME)') IS NULL
    CREATE DATABASE [$(DB_NAME)];
GO

USE [$(DB_NAME)];
GO

IF OBJECT_ID('dbo.Users', 'U') IS NULL
    CREATE TABLE Users (
        id    UNIQUEIDENTIFIER DEFAULT NEWID() NOT NULL PRIMARY KEY,
        name  NVARCHAR (255)   NOT NULL,
        email VARCHAR (255)    NOT NULL,
        CONSTRAINT UQ_Users_Email UNIQUE (email)
    );
GO
