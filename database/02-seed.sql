-- Deterministic, entirely fictional sample data: 6,000 products and 25,000 orders.
-- Expects users 1 (Admin) and 2 (Staff), which scripts/setup-database.ps1 inserts.
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

CREATE TABLE #Adjectives (Id int PRIMARY KEY, Value nvarchar(30));
INSERT #Adjectives VALUES
(0,N'Compact'),(1,N'Heavy Duty'),(2,N'Classic'),(3,N'Premium'),(4,N'Basic'),(5,N'Industrial'),(6,N'Portable'),
(7,N'Adjustable'),(8,N'Reinforced'),(9,N'Lightweight'),(10,N'Magnetic'),(11,N'Insulated'),(12,N'Galvanized'),
(13,N'Stainless'),(14,N'Waterproof'),(15,N'Flexible'),(16,N'Precision'),(17,N'Universal'),(18,N'Folding'),(19,N'Matte Black');

CREATE TABLE #Items (Id int PRIMARY KEY, Value nvarchar(30), Category nvarchar(50), Prefix nvarchar(3));
INSERT #Items VALUES
(0,N'Hammer',N'Hand Tools',N'HT'),(1,N'Screwdriver',N'Hand Tools',N'HT'),(2,N'Wrench',N'Hand Tools',N'HT'),
(3,N'Pliers',N'Hand Tools',N'HT'),(4,N'Tape Measure',N'Hand Tools',N'HT'),(5,N'Drill Bit',N'Power Tools',N'PT'),
(6,N'Saw Blade',N'Power Tools',N'PT'),(7,N'Sanding Disc',N'Power Tools',N'PT'),(8,N'Cordless Drill',N'Power Tools',N'PT'),
(9,N'Hinge',N'Fasteners',N'FS'),(10,N'Bolt Set',N'Fasteners',N'FS'),(11,N'Wood Screw Pack',N'Fasteners',N'FS'),
(12,N'Anchor Kit',N'Fasteners',N'FS'),(13,N'Bracket',N'Fasteners',N'FS'),(14,N'Extension Cord',N'Electrical',N'EL'),
(15,N'Junction Box',N'Electrical',N'EL'),(16,N'LED Lamp',N'Electrical',N'EL'),(17,N'Cable Tie Pack',N'Electrical',N'EL'),
(18,N'Pipe Fitting',N'Plumbing',N'PL'),(19,N'Ball Valve',N'Plumbing',N'PL'),(20,N'Garden Hose',N'Plumbing',N'PL'),
(21,N'Safety Gloves',N'Safety',N'SF'),(22,N'Goggles',N'Safety',N'SF'),(23,N'Storage Bin',N'Storage',N'ST'),
(24,N'Tool Box',N'Storage',N'ST');

SELECT TOP (25000) CAST(ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS int) AS N
INTO #Numbers
FROM sys.all_columns a CROSS JOIN sys.all_columns b;
CREATE UNIQUE CLUSTERED INDEX IX_Numbers ON #Numbers (N);

-- 20 adjectives x 25 items x 12 models = 6,000 unique names.
INSERT dbo.Products (Sku, Name, Category, UnitPrice, StockQuantity, CreatedAt, UpdatedAt)
SELECT
    CONCAT(i.Prefix, N'-', RIGHT(CONCAT(N'00000', n.N), 5)),
    CONCAT(a.Value, N' ', i.Value, N' M', 10 + (n.N - 1) / 500),
    i.Category,
    CAST(2 + (ABS(CAST(CHECKSUM(CONCAT(N'price', n.N)) AS bigint)) % 24800) / 100.0 AS decimal(18,2)),
    CASE WHEN n.N % 40 = 0 THEN 0 ELSE 5 + ABS(CAST(CHECKSUM(CONCAT(N'stock', n.N)) AS bigint)) % 496 END,
    DATEADD(minute, n.N, '2023-06-01'),
    DATEADD(minute, n.N, '2023-06-01')
FROM #Numbers n
JOIN #Adjectives a ON a.Id = (n.N - 1) % 20
JOIN #Items i ON i.Id = ((n.N - 1) / 20) % 25
WHERE n.N <= 6000
ORDER BY n.N;

CREATE TABLE #Names (Id int PRIMARY KEY, Value nvarchar(30));
INSERT #Names VALUES
(0,N'Alderbrook'),(1,N'Birchfield'),(2,N'Copperline'),(3,N'Dunmore'),(4,N'Eastmere'),(5,N'Fernhollow'),(6,N'Greystone'),
(7,N'Hazelmoor'),(8,N'Ironvale'),(9,N'Juniper Row'),(10,N'Kestrel Bay'),(11,N'Larkspur'),(12,N'Millbrook'),(13,N'Northgate'),
(14,N'Oakhurst'),(15,N'Pinecrest'),(16,N'Quarry Lane'),(17,N'Redwater'),(18,N'Silverbirch'),(19,N'Thornbury');
CREATE TABLE #Suffixes (Id int PRIMARY KEY, Value nvarchar(30));
INSERT #Suffixes VALUES
(0,N'Supply'),(1,N'Hardware'),(2,N'Workshop'),(3,N'Builders'),(4,N'Maintenance'),(5,N'Interiors'),(6,N'Garden Centre'),(7,N'Trading');

INSERT dbo.Orders (CustomerName, Status, TotalAmount, CreatedAt, CreatedByUserId, CancelledAt, CancelledByUserId)
SELECT
    CONCAT(nm.Value, N' ', sf.Value),
    CASE WHEN h.CancelHash % 12 = 0 THEN 2 ELSE 1 END,
    0,
    d.CreatedAt,
    1 + n.N % 2,
    CASE WHEN h.CancelHash % 12 = 0 THEN DATEADD(minute, 30 + h.CancelHash % 2880, d.CreatedAt) END,
    CASE WHEN h.CancelHash % 12 = 0 THEN 1 END
FROM #Numbers n
CROSS APPLY (SELECT
    ABS(CAST(CHECKSUM(CONCAT(N'cancel', n.N)) AS bigint)) AS CancelHash,
    ABS(CAST(CHECKSUM(CONCAT(N'name', n.N)) AS bigint)) AS NameHash) h
CROSS APPLY (SELECT DATEADD(minute, n.N * 42, CAST('2024-01-01' AS datetime2(3))) AS CreatedAt) d
JOIN #Names nm ON nm.Id = h.NameHash % 20
JOIN #Suffixes sf ON sf.Id = (h.NameHash / 20) % 8
ORDER BY n.N;

-- One to four lines per order. The offset keeps products distinct within an order.
INSERT dbo.OrderItems (OrderId, ProductId, Quantity, UnitPrice)
SELECT o.Id, p.Id, 1 + ABS(CAST(CHECKSUM(CONCAT(N'qty', o.Id, N'-', l.LineNumber)) AS bigint)) % 8, p.UnitPrice
FROM dbo.Orders o
JOIN (VALUES (0),(1),(2),(3)) l (LineNumber)
    ON l.LineNumber <= ABS(CAST(CHECKSUM(CONCAT(N'lines', o.Id)) AS bigint)) % 4
JOIN dbo.Products p
    ON p.Id = 1 + (ABS(CAST(CHECKSUM(CONCAT(N'product', o.Id)) AS bigint)) + l.LineNumber * 1013) % 6000
ORDER BY o.Id, l.LineNumber;

UPDATE o
SET TotalAmount = t.Total
FROM dbo.Orders o
JOIN (SELECT OrderId, SUM(Quantity * UnitPrice) AS Total FROM dbo.OrderItems GROUP BY OrderId) t ON t.OrderId = o.Id;
GO

ALTER INDEX ALL ON dbo.Products REBUILD;
ALTER INDEX ALL ON dbo.Orders REBUILD;
ALTER INDEX ALL ON dbo.OrderItems REBUILD;
GO
