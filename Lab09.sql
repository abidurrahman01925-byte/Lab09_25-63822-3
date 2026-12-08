IF DB_ID('ShopEaseDB') IS NULL CREATE DATABASE ShopEaseDB;
GO
USE ShopEaseDB;
GO
IF OBJECT_ID('dbo.Users') IS NULL
CREATE TABLE dbo.Users (
    UserId INT IDENTITY(1,1) PRIMARY KEY,
    FullName NVARCHAR(100) NOT NULL,
    Username NVARCHAR(50) NOT NULL UNIQUE,
    PasswordHash NVARCHAR(64) NOT NULL,
    Email NVARCHAR(100) NOT NULL UNIQUE,
    Phone NVARCHAR(20) NULL,
    Role NVARCHAR(20) NOT NULL CHECK (Role IN ('SuperAdmin','ShopOwner','Customer')),
    Status NVARCHAR(20) NOT NULL DEFAULT 'Active' CHECK (Status IN ('Active','Pending','Suspended')),
    CreatedAt DATETIME NOT NULL DEFAULT GETDATE()
);
GO
IF OBJECT_ID('dbo.Shops') IS NULL
CREATE TABLE dbo.Shops (
    ShopId INT IDENTITY(1,1) PRIMARY KEY,
    OwnerId INT NOT NULL UNIQUE REFERENCES dbo.Users(UserId),
    ShopName NVARCHAR(100) NOT NULL,
    Location NVARCHAR(100) NOT NULL
);
GO
-- Sample users, password of each is 1234 (stored as SHA-256 hash)
DECLARE @h NVARCHAR(64) = LOWER(CONVERT(NVARCHAR(64), HASHBYTES('SHA2_256', '1234'), 2));

IF NOT EXISTS (SELECT 1 FROM Users WHERE Username = 'admin')
    INSERT INTO Users (FullName, Username, PasswordHash, Email, Role)
    VALUES ('Super Admin', 'admin', @h, 'admin@shopease.com', 'SuperAdmin');

IF NOT EXISTS (SELECT 1 FROM Users WHERE Username = 'rafi')
    INSERT INTO Users (FullName, Username, PasswordHash, Email, Role)
    VALUES ('Rafi Ahmed', 'rafi', @h, 'rafi@shopease.com', 'Customer');

IF NOT EXISTS (SELECT 1 FROM Users WHERE Username = 'karim')
BEGIN
    INSERT INTO Users (FullName, Username, PasswordHash, Email, Role)
    VALUES ('Karim Uddin', 'karim', @h, 'karim@shopease.com', 'ShopOwner');
    INSERT INTO Shops (OwnerId, ShopName, Location)
    VALUES (SCOPE_IDENTITY(), 'Karim Store', 'Dhaka');
END
