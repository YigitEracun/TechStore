-- =============================================
-- TECHSTORE STOCK MANAGEMENT - FULL SCHEMA
-- =============================================

-- =====================================
-- CATEGORIES
-- =====================================
CREATE TABLE Categories (
    CategoryId      INT PRIMARY KEY IDENTITY(1,1),
    CategoryName    NVARCHAR(100) NOT NULL,
    ParentCategoryId INT NULL,
    FOREIGN KEY (ParentCategoryId) REFERENCES Categories(CategoryId)
);

-- ── Category Seed Data ─────────────────────────────────────────────────────

-- Level 1 (Root)
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Electronics', NULL);           -- 1

-- Level 2
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Computers', 1);               -- 2
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Computer Parts', 1);          -- 3
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Mobile', 1);                  -- 4
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Accessories', 1);             -- 5
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Gaming', 1);                  -- 6
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Networking', 1);              -- 7
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Office Equipment', 1);        -- 8
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Security', 1);                -- 9

-- Level 3: Computers
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Laptops', 2);                 -- 10
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Desktops', 2);                -- 11
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Monitors', 2);                -- 12
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('All-in-One PCs', 2);          -- 13

-- Level 3: Computer Parts
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Processors (CPU)', 3);        -- 14
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Motherboards', 3);            -- 15
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Graphics Cards (GPU)', 3);    -- 16
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('RAM', 3);                     -- 17
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Storage', 3);                 -- 18
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Power Supplies (PSU)', 3);    -- 19
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('CPU Coolers', 3);             -- 20
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('PC Cases', 3);                -- 21
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Case Fans', 3);               -- 22
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Sound Cards', 3);             -- 23
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Network Cards', 3);           -- 24

-- Level 4: CPU sub-brands
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Intel', 14);                  -- 25
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('AMD', 14);                    -- 26

-- Level 4: Motherboard sub-brands
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Intel Socket', 15);           -- 27
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('AMD Socket', 15);             -- 28

-- Level 4: GPU sub-brands
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('NVIDIA', 16);                 -- 29
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('AMD', 16);                    -- 30

-- Level 4: RAM types
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('DDR4', 17);                   -- 31
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('DDR5', 17);                   -- 32

-- Level 4: Storage types
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('SSD', 18);                    -- 33
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('NVMe', 18);                   -- 34
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('HDD', 18);                    -- 35

-- Level 3: Mobile
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Smartphones', 4);             -- 36
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Tablets', 4);                 -- 37
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Smart Watches', 4);           -- 38

-- Level 3: Accessories
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Keyboards', 5);               -- 39
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Mouse', 5);                   -- 40
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Headsets', 5);                -- 41
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Chargers', 5);                -- 42
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Cables', 5);                  -- 43

-- Level 3: Gaming
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Consoles', 6);                -- 44
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Controllers', 6);             -- 45
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Gaming Chairs', 6);           -- 46
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Gaming Peripherals', 6);      -- 47

-- Level 3: Networking
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Routers', 7);                 -- 48
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Modems', 7);                  -- 49
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Switches', 7);                -- 50
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Access Points', 7);           -- 51

-- Level 3: Office Equipment
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Printers', 8);                -- 52
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Scanners', 8);                -- 53
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Toners', 8);                  -- 54

-- Level 3: Security
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Cameras', 9);                 -- 55
INSERT INTO Categories (CategoryName, ParentCategoryId) VALUES ('Smart Locks', 9);             -- 56


-- =====================================
-- ATTRIBUTES (per leaf/mid category)
-- =====================================
CREATE TABLE Attributes (
    AttributeId   INT PRIMARY KEY IDENTITY(1,1),
    CategoryId    INT NOT NULL,
    AttributeName NVARCHAR(100) NOT NULL,
    DataType      NVARCHAR(50),  -- Text / Number / Boolean
    FOREIGN KEY (CategoryId) REFERENCES Categories(CategoryId)
);

-- CPU Attributes (CategoryId = 14, applies to Intel=25 and AMD=26 via parent)
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (14, 'Socket Type',   'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (14, 'Core Count',    'Number');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (14, 'Thread Count',  'Number');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (14, 'Base Clock',    'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (14, 'Boost Clock',   'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (14, 'Cache',         'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (14, 'TDP',           'Text');

-- Motherboard Attributes (15)
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (15, 'Socket Type',   'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (15, 'Chipset',       'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (15, 'Form Factor',   'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (15, 'RAM Slots',     'Number');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (15, 'Max Memory',    'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (15, 'PCIe Version',  'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (15, 'M.2 Slots',     'Number');

-- GPU Attributes (16)
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (16, 'VRAM',          'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (16, 'Memory Type',   'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (16, 'Boost Clock',   'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (16, 'Power Draw',    'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (16, 'PSU Requirement','Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (16, 'PCIe Interface','Text');

-- RAM Attributes (17)
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (17, 'Capacity',      'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (17, 'Speed',         'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (17, 'Memory Type',   'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (17, 'Latency',       'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (17, 'Voltage',       'Text');

-- Storage Attributes (18)
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (18, 'Capacity',      'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (18, 'Read Speed',    'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (18, 'Write Speed',   'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (18, 'Interface',     'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (18, 'Endurance (TBW)','Text');

-- PSU Attributes (19)
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (19, 'Watt',              'Number');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (19, 'Efficiency Rating',  'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (19, 'Modular Type',       'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (19, 'Form Factor',        'Text');

-- CPU Cooler Attributes (20)
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (20, 'Socket Compatibility','Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (20, 'Cooling Type',        'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (20, 'Fan Size',            'Text');

-- PC Case Attributes (21)
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (21, 'Form Factor Support', 'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (21, 'GPU Clearance',       'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (21, 'Fan Support',         'Text');

-- Case Fan Attributes (22)
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (22, 'Fan Size',  'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (22, 'RPM',       'Text');
INSERT INTO Attributes (CategoryId, AttributeName, DataType) VALUES (22, 'Airflow',   'Text');


-- =====================================
-- PRODUCTS
-- =====================================
CREATE TABLE Products (
    ProductId       INT PRIMARY KEY IDENTITY(1,1),
    ProductName     NVARCHAR(150) NOT NULL,
    SKU             NVARCHAR(50) UNIQUE,
    Brand           NVARCHAR(50),
    CostPrice       DECIMAL(18,2),
    SalePrice       DECIMAL(18,2),
    StockQuantity   INT DEFAULT 0,
    MinStockLevel   INT DEFAULT 5,
    CategoryId      INT NOT NULL,
    CreatedAt       DATETIME DEFAULT GETDATE(),
    FOREIGN KEY (CategoryId) REFERENCES Categories(CategoryId)
);


-- =====================================
-- PRODUCT ATTRIBUTE VALUES
-- =====================================
CREATE TABLE ProductAttributeValues (
    ValueId          INT PRIMARY KEY IDENTITY(1,1),
    ProductId        INT NOT NULL,
    AttributeId      INT NOT NULL,
    AttributeValue   NVARCHAR(255),
    FOREIGN KEY (ProductId)   REFERENCES Products(ProductId) ON DELETE CASCADE,
    FOREIGN KEY (AttributeId) REFERENCES Attributes(AttributeId)
);


-- =====================================
-- COMPATIBILITY RULES
-- =====================================
CREATE TABLE CompatibilityRules (
    RuleId            INT PRIMARY KEY IDENTITY(1,1),
    RuleName          NVARCHAR(150),
    SourceCategoryId  INT,
    TargetCategoryId  INT,
    SourceAttributeId INT,
    TargetAttributeId INT,
    RuleType          NVARCHAR(50),  -- EQUALS / LESS_THAN / GREATER_THAN
    FOREIGN KEY (SourceCategoryId) REFERENCES Categories(CategoryId),
    FOREIGN KEY (TargetCategoryId) REFERENCES Categories(CategoryId)
);

-- Örnek kural: CPU socket tipi → Motherboard socket tipi eşleşmeli
INSERT INTO CompatibilityRules
    (RuleName, SourceCategoryId, TargetCategoryId, SourceAttributeId, TargetAttributeId, RuleType)
VALUES
    ('CPU-Motherboard Socket Match', 14, 15, 1, 8, 'EQUALS');
--  AttributeId 1 = CPU Socket Type, AttributeId 8 = Motherboard Socket Type


-- =====================================
-- CUSTOMERS
-- =====================================
CREATE TABLE Customers (
    CustomerId  INT PRIMARY KEY IDENTITY(1,1),
    FullName    NVARCHAR(150) NOT NULL,
    Phone       NVARCHAR(20),
    Email       NVARCHAR(150),
    CreatedAt   DATETIME DEFAULT GETDATE()
);


-- =====================================
-- ORDERS
-- =====================================
CREATE TABLE Orders (
    OrderId     INT PRIMARY KEY IDENTITY(1,1),
    CustomerId  INT,
    TotalPrice  DECIMAL(18,2) DEFAULT 0,
    Status      NVARCHAR(20) DEFAULT 'Pending',  -- Pending / Completed / Cancelled
    CreatedAt   DATETIME DEFAULT GETDATE(),
    FOREIGN KEY (CustomerId) REFERENCES Customers(CustomerId)
);


-- =====================================
-- ORDER ITEMS
-- =====================================
CREATE TABLE OrderItems (
    OrderItemId INT PRIMARY KEY IDENTITY(1,1),
    OrderId     INT NOT NULL,
    ProductId   INT NOT NULL,
    Quantity    INT NOT NULL,
    UnitPrice   DECIMAL(18,2) NOT NULL,   -- SalePrice snapshot at order time
    FOREIGN KEY (OrderId)   REFERENCES Orders(OrderId)   ON DELETE CASCADE,
    FOREIGN KEY (ProductId) REFERENCES Products(ProductId)
);


-- =====================================
-- STOCK MOVEMENTS
-- =====================================
CREATE TABLE StockMovements (
    MovementId  INT PRIMARY KEY IDENTITY(1,1),
    ProductId   INT NOT NULL,
    Quantity    INT NOT NULL,
    Type        NVARCHAR(10) NOT NULL,   -- IN / OUT
    Reason      NVARCHAR(255),
    CreatedAt   DATETIME DEFAULT GETDATE(),
    FOREIGN KEY (ProductId) REFERENCES Products(ProductId)
);


-- =====================================
-- USEFUL VIEWS
-- =====================================

-- Ürün + kategori adı + attribute'ları birleşik görmek için
GO

CREATE VIEW vw_ProductDetails AS
SELECT
    p.ProductId,
    p.SKU,
    p.ProductName,
    p.Brand,
    p.CostPrice,
    p.SalePrice,
    p.StockQuantity,
    p.MinStockLevel,
    c.CategoryName,
    pc.CategoryName AS ParentCategoryName,
    p.CreatedAt
FROM Products p
JOIN Categories c  ON p.CategoryId = c.CategoryId
LEFT JOIN Categories pc ON c.ParentCategoryId = pc.CategoryId;

GO

CREATE VIEW vw_StockStatus AS
SELECT
    p.ProductId,
    p.SKU,
    p.ProductName,
    p.Brand,
    c.CategoryName,
    p.StockQuantity,
    p.MinStockLevel,
    p.CostPrice,
    p.SalePrice,
    CASE
        WHEN p.StockQuantity = 0                   THEN 'Out of Stock'
        WHEN p.StockQuantity <= p.MinStockLevel     THEN 'Low Stock'
        WHEN p.StockQuantity > p.MinStockLevel * 5  THEN 'Overstock'
        ELSE 'OK'
    END AS StockStatus,
    p.StockQuantity * p.CostPrice AS InventoryValue
FROM Products p
JOIN Categories c ON p.CategoryId = c.CategoryId;