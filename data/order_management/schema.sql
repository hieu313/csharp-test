-- Chạy bằng sqlcmd (cần SQLCMD mode vì dùng biến $(DB_NAME)):
--   sqlcmd -C -S <host> -U sa -b -i data/order_management/schema.sql -v DB_NAME=OrderManagement
-- Idempotent: chạy lại nhiều lần vẫn an toàn.

IF DB_ID('$(DB_NAME)') IS NULL
    CREATE DATABASE [$(DB_NAME)];
GO

-- khoá update lock -> các req get vẫn đọc được
IF EXISTS (SELECT 1 FROM sys.databases WHERE name = '$(DB_NAME)' AND is_read_committed_snapshot_on = 0)
    ALTER DATABASE [$(DB_NAME)] SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
GO

USE [$(DB_NAME)];
GO

IF OBJECT_ID('dbo.Products', 'U') IS NULL
    CREATE TABLE Products (
        id         UNIQUEIDENTIFIER DEFAULT NEWID() NOT NULL PRIMARY KEY,
        name       NVARCHAR (255)   NOT NULL,
        sku        VARCHAR (50)     NOT NULL UNIQUE,
        price      DECIMAL (15, 2)  NOT NULL CHECK (price >= 0),
        stock      INT              DEFAULT 0 NOT NULL CHECK (stock >= 0),
        created_at DATETIME2        DEFAULT SYSUTCDATETIME() NOT NULL,
        updated_at DATETIME2        DEFAULT SYSUTCDATETIME() NOT NULL
    );
GO

IF OBJECT_ID('dbo.Orders', 'U') IS NULL
    CREATE TABLE Orders (
        id            UNIQUEIDENTIFIER DEFAULT NEWID() NOT NULL PRIMARY KEY,
        customer_id   UNIQUEIDENTIFIER NOT NULL,         -- id bên UserManagement (khác DB nên không có FK)
        status        VARCHAR (20)     DEFAULT 'pending' NOT NULL CHECK (status IN (
                                                                      'pending',
                                                                      'confirmed',
                                                                      'completed',
                                                                      'cancelled'
                                                                  )),
        total_amount  DECIMAL (15, 2)  DEFAULT 0 NOT NULL,
        created_at    DATETIME2        DEFAULT SYSUTCDATETIME() NOT NULL,
        updated_at    DATETIME2        DEFAULT SYSUTCDATETIME() NOT NULL
    );
GO

IF OBJECT_ID('dbo.OrderDetails', 'U') IS NULL
    CREATE TABLE OrderDetails (
        id         UNIQUEIDENTIFIER DEFAULT NEWID() NOT NULL PRIMARY KEY,
        order_id   UNIQUEIDENTIFIER NOT NULL,
        product_id UNIQUEIDENTIFIER NOT NULL,
        quantity   INT              NOT NULL CHECK (quantity >= 1),
        unit_price DECIMAL (15, 2)  NOT NULL CHECK (unit_price >= 0),
        discount   DECIMAL (15, 2)  DEFAULT 0 NOT NULL CHECK (discount >= 0),
        subtotal   DECIMAL (15, 2)  NOT NULL CHECK (subtotal >= 0),
        notes      NVARCHAR (500)   NULL,
        created_at DATETIME2        DEFAULT SYSUTCDATETIME() NOT NULL,
        updated_at DATETIME2        DEFAULT SYSUTCDATETIME() NOT NULL,
        CONSTRAINT FK_OrderDetails_Orders FOREIGN KEY (order_id) REFERENCES Orders (id),
        CONSTRAINT FK_OrderDetails_Products FOREIGN KEY (product_id) REFERENCES Products (id)
    );
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Orders_CustomerId' AND object_id = OBJECT_ID('dbo.Orders'))
    CREATE INDEX IX_Orders_CustomerId ON Orders(customer_id);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_OrderDetails_OrderId' AND object_id = OBJECT_ID('dbo.OrderDetails'))
    CREATE INDEX IX_OrderDetails_OrderId ON OrderDetails(order_id);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_OrderDetails_ProductId' AND object_id = OBJECT_ID('dbo.OrderDetails'))
    CREATE INDEX IX_OrderDetails_ProductId ON OrderDetails(product_id);
GO

IF OBJECT_ID('dbo.OutboxMessages', 'U') IS NULL
    CREATE TABLE OutboxMessages (
        id             UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        type           VARCHAR (100)    NOT NULL,
        routing_key    VARCHAR (255)    NOT NULL,
        payload        NVARCHAR (MAX)   NOT NULL,
        correlation_id VARCHAR (64)     NULL,
        created_at     DATETIME2        NOT NULL,
        processed_at   DATETIME2        NULL
    );
GO

IF COL_LENGTH('dbo.OutboxMessages', 'correlation_id') IS NULL
    ALTER TABLE OutboxMessages ADD correlation_id VARCHAR (64) NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_OutboxMessages_ProcessedAt_CreatedAt' AND object_id = OBJECT_ID('dbo.OutboxMessages'))
    CREATE INDEX IX_OutboxMessages_ProcessedAt_CreatedAt ON OutboxMessages(processed_at, created_at);
GO
