-- Shared by the legacy and the modern application.
SET NOCOUNT ON;
GO

CREATE TABLE dbo.Users
(
    Id           int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    UserName     nvarchar(50)  NOT NULL CONSTRAINT UQ_Users_UserName UNIQUE,
    DisplayName  nvarchar(100) NOT NULL,
    PasswordHash nvarchar(200) NOT NULL,
    Role         nvarchar(20)  NOT NULL CONSTRAINT CK_Users_Role CHECK (Role IN (N'Admin', N'Staff'))
);

CREATE TABLE dbo.Products
(
    Id            int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Products PRIMARY KEY,
    Sku           nvarchar(30)  NOT NULL CONSTRAINT UQ_Products_Sku UNIQUE,
    Name          nvarchar(150) NOT NULL,
    Category      nvarchar(50)  NOT NULL,
    UnitPrice     decimal(18,2) NOT NULL CONSTRAINT CK_Products_UnitPrice CHECK (UnitPrice >= 0),
    StockQuantity int           NOT NULL CONSTRAINT CK_Products_StockQuantity CHECK (StockQuantity >= 0),
    CreatedAt     datetime2(3)  NOT NULL,
    UpdatedAt     datetime2(3)  NOT NULL,
    RowVersion    rowversion    NOT NULL
);

CREATE INDEX IX_Products_Name ON dbo.Products (Name);

-- Status: 1 = Active, 2 = Cancelled
CREATE TABLE dbo.Orders
(
    Id                int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Orders PRIMARY KEY,
    CustomerName      nvarchar(150) NOT NULL,
    Status            int           NOT NULL CONSTRAINT CK_Orders_Status CHECK (Status IN (1, 2)),
    TotalAmount       decimal(18,2) NOT NULL,
    CreatedAt         datetime2(3)  NOT NULL,
    CreatedByUserId   int           NOT NULL CONSTRAINT FK_Orders_CreatedBy REFERENCES dbo.Users (Id),
    CancelledAt       datetime2(3)  NULL,
    CancelledByUserId int           NULL CONSTRAINT FK_Orders_CancelledBy REFERENCES dbo.Users (Id)
);

CREATE INDEX IX_Orders_CreatedAt ON dbo.Orders (CreatedAt DESC, Id DESC);

CREATE TABLE dbo.OrderItems
(
    Id        int IDENTITY(1,1) NOT NULL CONSTRAINT PK_OrderItems PRIMARY KEY,
    OrderId   int           NOT NULL CONSTRAINT FK_OrderItems_Orders REFERENCES dbo.Orders (Id),
    ProductId int           NOT NULL CONSTRAINT FK_OrderItems_Products REFERENCES dbo.Products (Id),
    Quantity  int           NOT NULL CONSTRAINT CK_OrderItems_Quantity CHECK (Quantity > 0),
    UnitPrice decimal(18,2) NOT NULL,
    CONSTRAINT UQ_OrderItems_Order_Product UNIQUE (OrderId, ProductId)
);

CREATE INDEX IX_OrderItems_ProductId ON dbo.OrderItems (ProductId);
GO
