-- =====================================
-- CATEGORIES
-- =====================================
CREATE TABLE Categories (
    CategoryId INT PRIMARY KEY IDENTITY(1,1),
    CategoryName NVARCHAR(100) NOT NULL,
    ParentCategoryId INT NULL,
    
    FOREIGN KEY (ParentCategoryId)
        REFERENCES Categories(CategoryId)
);
-------------------------------------------------
-- =====================================
-- PRODUCTS
-- =====================================
CREATE TABLE Products (
    ProductId INT PRIMARY KEY IDENTITY(1,1),
    ProductName NVARCHAR(150) NOT NULL,
    SKU NVARCHAR(50) UNIQUE,
    Brand NVARCHAR(50),
    CostPrice DECIMAL(18,2),
    SalePrice DECIMAL(18,2),
    StockQuantity INT DEFAULT 0,
    CategoryId INT NOT NULL,
    FOREIGN KEY (CategoryId)
       REFERENCES Categories(CategoryId)
);
-------------------------------------------------
-- =====================================
-- ATTRIBUTES
-- =====================================
CREATE TABLE Attributes (
    AttributeId INT PRIMARY KEY IDENTITY(1,1),
    CategoryId INT NOT NULL,
    AttributeName NVARCHAR(100) NOT NULL,
    DataType NVARCHAR(50), 
    -- Text / Number / Boolean
    FOREIGN KEY (CategoryId)
      REFERENCES Categories(CategoryId)
);
-------------------------------------------------
-- =====================================
-- PRODUCT ATTRIBUTE VALUES
-- =====================================
CREATE TABLE ProductAttributeValues (
    ValueId INT PRIMARY KEY IDENTITY(1,1),
    ProductId INT NOT NULL,
    AttributeId INT NOT NULL,
    AttributeValue NVARCHAR(255),
    FOREIGN KEY (ProductId)
       REFERENCES Products(ProductId),
    FOREIGN KEY (AttributeId)
       REFERENCES Attributes(AttributeId)
);
-------------------------------------------------
-- =====================================
-- COMPATIBILITY RULES
-- =====================================
CREATE TABLE CompatibilityRules (
    RuleId INT PRIMARY KEY IDENTITY(1,1),
    SourceCategoryId INT,
    TargetCategoryId INT,
    SourceAttributeId INT,
    TargetAttributeId INT,
    RuleType NVARCHAR(50),
    -- EQUALS / LESS_THAN / GREATER_THAN
    FOREIGN KEY (SourceCategoryId)
       REFERENCES Categories(CategoryId),
    FOREIGN KEY (TargetCategoryId)
       REFERENCES Categories(CategoryId)
);