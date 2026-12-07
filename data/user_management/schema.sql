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
        id          UNIQUEIDENTIFIER DEFAULT NEWID() NOT NULL PRIMARY KEY,
        name        NVARCHAR (255)   NOT NULL,
        email       VARCHAR (255)    NOT NULL,
        order_count INT              NOT NULL CONSTRAINT DF_Users_OrderCount DEFAULT 0,
        CONSTRAINT UQ_Users_Email UNIQUE (email)
    );
GO

-- DB cũ (volume đã có bảng Users từ trước) chưa có cột này: thêm vào.
-- Giá trị được cập nhật bất đồng bộ từ event OrderCreated của Order service.
IF COL_LENGTH('dbo.Users', 'order_count') IS NULL
    ALTER TABLE Users
        ADD order_count INT NOT NULL CONSTRAINT DF_Users_OrderCount DEFAULT 0;
GO

IF OBJECT_ID('dbo.ProcessedMessages', 'U') IS NULL
    CREATE TABLE ProcessedMessages (
        message_id   UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        processed_at DATETIME2        NOT NULL
    );
GO
