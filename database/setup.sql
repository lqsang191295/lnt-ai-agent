:ON ERROR EXIT
USE master;
GO
IF DB_ID(N'LntAgentMvp') IS NULL
    CREATE DATABASE LntAgentMvp;
GO
USE LntAgentMvp;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.InventoryLine', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InventoryLine (
        Id int NOT NULL CONSTRAINT PK_InventoryLine PRIMARY KEY,
        Code varchar(10) NOT NULL,
        ItemName nvarchar(120) NOT NULL,
        Quantity int NOT NULL CONSTRAINT CK_InventoryLine_Quantity CHECK (Quantity > 0),
        Unit nvarchar(30) NOT NULL,
        Version rowversion NOT NULL
    );
    CREATE INDEX IX_InventoryLine_Code ON dbo.InventoryLine(Code, Id);

    INSERT dbo.InventoryLine (Id, Code, ItemName, Quantity, Unit) VALUES
        (1, 'PN101', N'Găng tay nitrile', 30, N'Hộp'),
        (2, 'PN101', N'Khẩu trang y tế', 12, N'Hộp'),
        (3, 'PN101', N'Bông gạc vô trùng', 24, N'Gói'),
        (4, 'PN102', N'Cồn sát khuẩn', 8, N'Chai'),
        (5, 'PN102', N'Băng keo y tế', 20, N'Cuộn'),
        (6, 'PN103', N'Ống đựng mẫu', 15, N'Hộp');

    CREATE TABLE dbo.DeleteBatch (
        Id uniqueidentifier NOT NULL CONSTRAINT PK_DeleteBatch PRIMARY KEY,
        Code varchar(10) NOT NULL,
        RequestText nvarchar(200) NOT NULL,
        DeletedAt datetime2(3) NOT NULL,
        DeletedBy nvarchar(100) NOT NULL
    );
    CREATE INDEX IX_DeleteBatch_DeletedAt ON dbo.DeleteBatch(DeletedAt DESC, Id DESC);

    CREATE TABLE dbo.DeletedLine (
        BatchId uniqueidentifier NOT NULL CONSTRAINT FK_DeletedLine_Batch REFERENCES dbo.DeleteBatch(Id),
        LineId int NOT NULL,
        ItemName nvarchar(120) NOT NULL,
        Quantity int NOT NULL,
        Unit nvarchar(30) NOT NULL,
        RestoredAt datetime2(3) NULL,
        RestoredBy nvarchar(100) NULL,
        CONSTRAINT PK_DeletedLine PRIMARY KEY (BatchId, LineId)
    );
END;
COMMIT;
GO
