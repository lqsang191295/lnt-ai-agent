:ON ERROR EXIT
USE master;
GO
IF DB_ID(N'LntAgentMvp') IS NULL
    CREATE DATABASE LntAgentMvp;
GO
USE LntAgentMvp;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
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

IF COL_LENGTH(N'dbo.DeleteBatch', N'TargetTable') IS NULL
BEGIN
    ALTER TABLE dbo.DeleteBatch ADD
        TargetTable varchar(32) NOT NULL CONSTRAINT DF_DeleteBatch_TargetTable DEFAULT ('InventoryLine'),
        FilterText nvarchar(300) NULL;
END;

IF COL_LENGTH(N'dbo.DeleteBatch', N'RequestText') < 2000
    ALTER TABLE dbo.DeleteBatch ALTER COLUMN RequestText nvarchar(1000) NOT NULL;

IF OBJECT_ID(N'dbo.BV_PhieuThuBHYT', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BV_PhieuThuBHYT (
        Id int NOT NULL CONSTRAINT PK_BV_PhieuThuBHYT PRIMARY KEY,
        SoPhieu varchar(20) NOT NULL CONSTRAINT UQ_BV_PhieuThuBHYT_SoPhieu UNIQUE,
        GioiTinh nvarchar(10) NOT NULL,
        Ngay datetime2(3) NOT NULL,
        Version rowversion NOT NULL
    );
    CREATE INDEX IX_BV_PhieuThuBHYT_Ngay ON dbo.BV_PhieuThuBHYT(Ngay, Id);

    INSERT dbo.BV_PhieuThuBHYT (Id, SoPhieu, GioiTinh, Ngay) VALUES
        (101, 'BHYT-101', N'Nữ', '2026-12-13T23:59:59.999'),
        (102, 'BHYT-102', N'Nữ', '2026-12-14T00:00:00.000'),
        (103, 'BHYT-103', N'Nam', '2026-12-14T15:30:00.000'),
        (104, 'BHYT-104', N'Nữ', '2026-12-15T14:30:00.000'),
        (105, 'BHYT-105', N'Nữ', '2026-12-15T23:59:59.999'),
        (106, 'BHYT-106', N'Nữ', '2026-12-16T00:00:00.000');
END;

IF OBJECT_ID(N'dbo.DeletedInsuranceReceipt', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DeletedInsuranceReceipt (
        BatchId uniqueidentifier NOT NULL CONSTRAINT FK_DeletedInsuranceReceipt_Batch REFERENCES dbo.DeleteBatch(Id),
        LineId int NOT NULL,
        SoPhieu varchar(20) NOT NULL,
        GioiTinh nvarchar(10) NOT NULL,
        Ngay datetime2(3) NOT NULL,
        RestoredAt datetime2(3) NULL,
        RestoredBy nvarchar(100) NULL,
        CONSTRAINT PK_DeletedInsuranceReceipt PRIMARY KEY (BatchId, LineId)
    );
END;
COMMIT;
GO

IF TYPE_ID(N'dbo.AgentPreviewRows') IS NULL
    EXEC(N'CREATE TYPE dbo.AgentPreviewRows AS TABLE (Id int NOT NULL PRIMARY KEY, Version binary(8) NOT NULL)');
GO

IF OBJECT_ID(N'dbo.AgentCheckInventory', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentCheckInventory AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentCheckInventory
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP (0) Id, Code, ItemName, Quantity, Unit, Version FROM dbo.InventoryLine;
    SELECT TOP (0) Id, Code, RequestText, DeletedAt, DeletedBy, TargetTable, FilterText FROM dbo.DeleteBatch;
    SELECT TOP (0) BatchId, LineId, RestoredAt, RestoredBy FROM dbo.DeletedLine;
    SELECT TOP (0) Id, SoPhieu, GioiTinh, Ngay, Version FROM dbo.BV_PhieuThuBHYT;
    SELECT TOP (0) BatchId, LineId, SoPhieu, GioiTinh, Ngay, RestoredAt, RestoredBy FROM dbo.DeletedInsuranceReceipt;
END;
GO

IF OBJECT_ID(N'dbo.AgentInventoryHistory', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentInventoryHistory AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentInventoryHistory
    @skip int, @take int
AS
BEGIN
    SET NOCOUNT ON;
    WITH Batches AS (
        SELECT Id, Code, RequestText, DeletedAt, DeletedBy, TargetTable, FilterText
        FROM dbo.DeleteBatch
        ORDER BY DeletedAt DESC, Id DESC
        OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY
    )
    SELECT b.Id, b.Code, b.RequestText, b.DeletedAt, b.DeletedBy,
           l.LineId, l.ItemName, l.Quantity, l.Unit, l.RestoredAt, l.RestoredBy,
           b.TargetTable, b.FilterText, l.SoPhieu, l.GioiTinh, l.Ngay
    FROM Batches b
    CROSS APPLY (
        SELECT LineId, ItemName, Quantity, Unit, RestoredAt, RestoredBy,
               NULL AS SoPhieu, NULL AS GioiTinh, NULL AS Ngay
        FROM dbo.DeletedLine WHERE BatchId = b.Id
        UNION ALL
        SELECT LineId, NULL, NULL, NULL, RestoredAt, RestoredBy, SoPhieu, GioiTinh, Ngay
        FROM dbo.DeletedInsuranceReceipt WHERE BatchId = b.Id
    ) l
    ORDER BY b.DeletedAt DESC, b.Id DESC, l.LineId;
END;
GO

IF OBJECT_ID(N'dbo.AgentInventoryPreview', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentInventoryPreview AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentInventoryPreview
    @code varchar(10) = NULL, @gender nvarchar(10) = NULL,
    @since datetime2 = NULL, @before datetime2 = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF @code IS NOT NULL
        SELECT TOP (101) Id, ItemName, Quantity, Unit, Version
        FROM dbo.InventoryLine WHERE Code=@code ORDER BY Id;
    ELSE
        SELECT TOP (101) Id, SoPhieu, GioiTinh, Ngay, Version
        FROM dbo.BV_PhieuThuBHYT WHERE (@gender IS NULL OR GioiTinh=@gender)
              AND (@since IS NULL OR Ngay>=@since) AND (@before IS NULL OR Ngay<@before)
        ORDER BY Id;
END;
GO

IF OBJECT_ID(N'dbo.AgentInventoryDelete', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentInventoryDelete AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentInventoryDelete
    @batchId uniqueidentifier, @code varchar(10), @request nvarchar(1000),
    @actor nvarchar(100), @table varchar(32), @filter nvarchar(300),
    @gender nvarchar(10), @since datetime2, @before datetime2, @expected dbo.AgentPreviewRows READONLY
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
    BEGIN TRANSACTION;

    DECLARE @savedCount int, @deleted int;
    SELECT @savedCount=(SELECT COUNT(*) FROM dbo.DeletedLine WHERE BatchId=b.Id)
        + (SELECT COUNT(*) FROM dbo.DeletedInsuranceReceipt WHERE BatchId=b.Id)
    FROM dbo.DeleteBatch b WITH (UPDLOCK, HOLDLOCK) WHERE b.Id=@batchId;
    IF @savedCount IS NOT NULL
    BEGIN
        COMMIT;
        SELECT @savedCount;
        RETURN;
    END;
    IF @table IS NULL
    BEGIN
        ROLLBACK;
        SELECT -1;
        RETURN;
    END;
    IF @table NOT IN ('InventoryLine','BV_PhieuThuBHYT') OR NOT EXISTS (SELECT 1 FROM @expected)
        OR (@table='InventoryLine' AND NULLIF(@code,'') IS NULL)
        OR (@table='BV_PhieuThuBHYT' AND @gender IS NULL AND @since IS NULL AND @before IS NULL)
    BEGIN
        ROLLBACK;
        SELECT -2;
        RETURN;
    END;

    DECLARE @current dbo.AgentPreviewRows;
    IF @table='InventoryLine'
        INSERT @current(Id,Version)
        SELECT TOP (101) Id,Version FROM dbo.InventoryLine WITH (UPDLOCK,HOLDLOCK)
        WHERE Code=@code ORDER BY Id;
    ELSE
        INSERT @current(Id,Version)
        SELECT TOP (101) Id,Version FROM dbo.BV_PhieuThuBHYT WITH (UPDLOCK,HOLDLOCK)
        WHERE (@gender IS NULL OR GioiTinh=@gender)
              AND (@since IS NULL OR Ngay>=@since) AND (@before IS NULL OR Ngay<@before)
        ORDER BY Id;

    IF EXISTS (SELECT Id,Version FROM @current EXCEPT SELECT Id,Version FROM @expected)
        OR EXISTS (SELECT Id,Version FROM @expected EXCEPT SELECT Id,Version FROM @current)
    BEGIN
        ROLLBACK;
        SELECT -2;
        RETURN;
    END;

    INSERT dbo.DeleteBatch(Id,Code,RequestText,DeletedAt,DeletedBy,TargetTable,FilterText)
    VALUES (@batchId,@code,@request,SYSUTCDATETIME(),@actor,@table,@filter);

    IF @table='InventoryLine'
    BEGIN
        INSERT dbo.DeletedLine(BatchId,LineId,ItemName,Quantity,Unit)
        SELECT @batchId,l.Id,l.ItemName,l.Quantity,l.Unit FROM dbo.InventoryLine l JOIN @current c ON c.Id=l.Id;
        DELETE l FROM dbo.InventoryLine l JOIN @current c ON c.Id=l.Id;
        SET @deleted=@@ROWCOUNT;
    END
    ELSE
    BEGIN
        INSERT dbo.DeletedInsuranceReceipt(BatchId,LineId,SoPhieu,GioiTinh,Ngay)
        SELECT @batchId,r.Id,r.SoPhieu,r.GioiTinh,r.Ngay FROM dbo.BV_PhieuThuBHYT r JOIN @current c ON c.Id=r.Id;
        DELETE r FROM dbo.BV_PhieuThuBHYT r JOIN @current c ON c.Id=r.Id;
        SET @deleted=@@ROWCOUNT;
    END;

    IF @deleted<>(SELECT COUNT(*) FROM @current)
    BEGIN
        ROLLBACK;
        SELECT -3;
        RETURN;
    END;
    COMMIT;
    SELECT @deleted;
END;
GO

IF OBJECT_ID(N'dbo.AgentInventoryRestore', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentInventoryRestore AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentInventoryRestore
    @batchId uniqueidentifier, @lineId int = NULL, @actor nvarchar(100)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
    BEGIN TRANSACTION;

    DECLARE @table varchar(32), @code varchar(10), @restored int;
    SELECT @table=TargetTable, @code=Code FROM dbo.DeleteBatch WITH (UPDLOCK,HOLDLOCK) WHERE Id=@batchId;
    IF @table='InventoryLine'
    BEGIN
        IF @code IS NULL OR (@lineId IS NOT NULL AND NOT EXISTS (
            SELECT 1 FROM dbo.DeletedLine WHERE BatchId = @batchId AND LineId = @lineId
        ))
        BEGIN
            ROLLBACK;
            SELECT -1;
            RETURN;
        END;

        IF EXISTS (
            SELECT 1
            FROM dbo.DeletedLine d
            JOIN dbo.InventoryLine l WITH (UPDLOCK, HOLDLOCK) ON l.Id = d.LineId
            WHERE d.BatchId = @batchId AND d.RestoredAt IS NULL
              AND (@lineId IS NULL OR d.LineId = @lineId)
        )
        BEGIN
            ROLLBACK;
            SELECT -2;
            RETURN;
        END;

        INSERT dbo.InventoryLine (Id, Code, ItemName, Quantity, Unit)
        SELECT LineId, @code, ItemName, Quantity, Unit FROM dbo.DeletedLine
        WHERE BatchId = @batchId AND RestoredAt IS NULL AND (@lineId IS NULL OR LineId = @lineId);

        UPDATE dbo.DeletedLine SET RestoredAt = SYSUTCDATETIME(), RestoredBy = @actor
        WHERE BatchId = @batchId AND RestoredAt IS NULL AND (@lineId IS NULL OR LineId = @lineId);
        SET @restored=@@ROWCOUNT;
    END
    ELSE IF @table='BV_PhieuThuBHYT'
    BEGIN
        IF @lineId IS NOT NULL AND NOT EXISTS (
            SELECT 1 FROM dbo.DeletedInsuranceReceipt WHERE BatchId = @batchId AND LineId = @lineId
        )
        BEGIN
            ROLLBACK;
            SELECT -1;
            RETURN;
        END;

        IF EXISTS (
            SELECT 1 FROM dbo.DeletedInsuranceReceipt d
            JOIN dbo.BV_PhieuThuBHYT r WITH (UPDLOCK, HOLDLOCK) ON r.Id = d.LineId OR r.SoPhieu = d.SoPhieu
            WHERE d.BatchId = @batchId AND d.RestoredAt IS NULL AND (@lineId IS NULL OR d.LineId = @lineId)
        )
        BEGIN
            ROLLBACK;
            SELECT -2;
            RETURN;
        END;

        INSERT dbo.BV_PhieuThuBHYT (Id, SoPhieu, GioiTinh, Ngay)
        SELECT LineId, SoPhieu, GioiTinh, Ngay FROM dbo.DeletedInsuranceReceipt
        WHERE BatchId = @batchId AND RestoredAt IS NULL AND (@lineId IS NULL OR LineId = @lineId);

        UPDATE dbo.DeletedInsuranceReceipt SET RestoredAt = SYSUTCDATETIME(), RestoredBy = @actor
        WHERE BatchId = @batchId AND RestoredAt IS NULL AND (@lineId IS NULL OR LineId = @lineId);
        SET @restored=@@ROWCOUNT;
    END
    ELSE
    BEGIN
        ROLLBACK;
        SELECT -1;
        RETURN;
    END;

    COMMIT;
    SELECT @restored;
END;
GO

IF OBJECT_ID(N'dbo.AgentReadableTable', N'U') IS NULL
    CREATE TABLE dbo.AgentReadableTable (
        SchemaName sysname NOT NULL,
        TableName sysname NOT NULL,
        CONSTRAINT PK_AgentReadableTable PRIMARY KEY (SchemaName, TableName)
    );

INSERT dbo.AgentReadableTable(SchemaName,TableName)
SELECT N'dbo',s.TableName
FROM (VALUES (N'InventoryLine'),(N'BV_PhieuThuBHYT')) s(TableName)
WHERE NOT EXISTS (SELECT 1 FROM dbo.AgentReadableTable a WHERE a.SchemaName=N'dbo' AND a.TableName=s.TableName);
GO

IF TYPE_ID(N'dbo.AgentReadFilters') IS NULL
    EXEC(N'CREATE TYPE dbo.AgentReadFilters AS TABLE (
        Ordinal int NOT NULL PRIMARY KEY, ColumnName sysname NOT NULL, Op varchar(12) NOT NULL,
        Value nvarchar(520) NULL, EndValue nvarchar(30) NULL, Scale tinyint NOT NULL
    )');
GO

IF OBJECT_ID(N'dbo.AgentReadSchema', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentReadSchema AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentReadSchema
    @name nvarchar(257)
WITH EXECUTE AS OWNER
AS
BEGIN
    SET NOCOUNT ON;
    SELECT c.name, TYPE_NAME(c.system_type_id), COALESCE(k.key_ordinal,CONVERT(tinyint,0))
    FROM dbo.AgentReadableTable a
    JOIN sys.schemas s ON s.name=a.SchemaName
    JOIN sys.tables t ON t.schema_id=s.schema_id AND t.name=a.TableName
    JOIN sys.columns c ON c.object_id=t.object_id
    LEFT JOIN sys.indexes i ON i.object_id=c.object_id AND i.is_primary_key=1
    LEFT JOIN sys.index_columns k ON k.object_id=i.object_id AND k.index_id=i.index_id AND k.column_id=c.column_id
    WHERE a.SchemaName+N'.'+a.TableName=@name AND c.is_hidden=0 AND c.system_type_id<>189
    ORDER BY c.column_id;
END;
GO

IF OBJECT_ID(N'dbo.AgentReadPage', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentReadPage AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentReadPage
    @name nvarchar(257), @filters dbo.AgentReadFilters READONLY, @skip bigint, @take int, @countOnly bit = 0
WITH EXECUTE AS OWNER
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @objectId int, @qualified nvarchar(517);
    SELECT @objectId=t.object_id,@qualified=QUOTENAME(s.name)+N'.'+QUOTENAME(t.name)
    FROM dbo.AgentReadableTable a
    JOIN sys.schemas s ON s.name=a.SchemaName
    JOIN sys.tables t ON t.schema_id=s.schema_id AND t.name=a.TableName
    WHERE a.SchemaName+N'.'+a.TableName=@name;

    IF @objectId IS NULL OR @skip<0 OR @take NOT BETWEEN 1 AND 51 OR (SELECT COUNT(*) FROM @filters)>8
        THROW 51001, 'Invalid read request.', 1;

    DECLARE @columns nvarchar(max), @primaryKey nvarchar(max);
    SELECT @columns=STUFF((
        SELECT N','+QUOTENAME(name)
        FROM sys.columns WHERE object_id=@objectId AND is_hidden=0 AND system_type_id<>189
        ORDER BY column_id FOR XML PATH(''), TYPE
    ).value('.', 'nvarchar(max)'),1,1,N'');

    SELECT @primaryKey=STUFF((
        SELECT N','+QUOTENAME(c.name)
        FROM sys.indexes i
        JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
        JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
        WHERE i.object_id=@objectId AND i.is_primary_key=1 AND ic.key_ordinal>0
          AND c.is_hidden=0 AND c.system_type_id<>189
        ORDER BY ic.key_ordinal FOR XML PATH(''), TYPE
    ).value('.', 'nvarchar(max)'),1,1,N'');

    IF @columns IS NULL OR @primaryKey IS NULL
        THROW 51001, 'Invalid read table.', 1;

    DECLARE @where nvarchar(max)=N'', @ordinal int, @field nvarchar(320), @type sysname, @op varchar(12), @scale tinyint;
    DECLARE filters CURSOR LOCAL FAST_FORWARD FOR
        SELECT f.Ordinal,QUOTENAME(c.name),TYPE_NAME(c.system_type_id),f.Op,f.Scale
        FROM @filters f
        LEFT JOIN sys.columns c ON c.object_id=@objectId AND c.name=f.ColumnName AND c.is_hidden=0 AND c.system_type_id<>189
        ORDER BY f.Ordinal;
    OPEN filters;
    FETCH NEXT FROM filters INTO @ordinal,@field,@type,@op,@scale;
    WHILE @@FETCH_STATUS=0
    BEGIN
        IF @field IS NULL OR @ordinal NOT BETWEEN 0 AND 7 OR @scale>28
            THROW 51001, 'Invalid filter column.', 1;

        DECLARE @predicate nvarchar(max), @conversion nvarchar(32)=NULL;
        DECLARE @comparison nvarchar(4)=CASE @op
            WHEN 'eq' THEN N'=' WHEN 'neq' THEN N'<>' WHEN 'gte' THEN N'>='
            WHEN 'lte' THEN N'<=' WHEN 'gt' THEN N'>' WHEN 'lt' THEN N'<' WHEN 'contains' THEN N'LIKE' END;
        DECLARE @value nvarchar(240)=N'(SELECT Value FROM @filters WHERE Ordinal='+CONVERT(nvarchar(11),@ordinal)+N')';
        DECLARE @endValue nvarchar(240)=N'(SELECT EndValue FROM @filters WHERE Ordinal='+CONVERT(nvarchar(11),@ordinal)+N')';

        IF @op IN ('isnull','notnull')
            SET @predicate=@field+CASE WHEN @op='isnull' THEN N' IS NULL' ELSE N' IS NOT NULL' END;
        ELSE IF @type IN ('date','datetime','datetime2','smalldatetime') AND @op IN ('range','outside')
        BEGIN
            SET @value=N'CONVERT(datetime2,'+@value+N',126)';
            SET @endValue=N'CONVERT(datetime2,'+@endValue+N',126)';
            SET @predicate=CASE WHEN @op='range'
                THEN N'('+@field+N'>='+@value+N' AND '+@field+N'<'+@endValue+N')'
                ELSE N'('+@field+N'<'+@value+N' OR '+@field+N'>='+@endValue+N')' END;
        END
        ELSE
        BEGIN
            IF @type IN ('char','nchar','varchar','nvarchar','text','ntext')
            BEGIN
                IF @type IN ('text','ntext') SET @field=N'CONVERT(nvarchar(max),'+@field+N')';
            END
            ELSE
            BEGIN
                SET @conversion=CASE
                    WHEN @op<>'contains' AND @type IN ('date','datetime','datetime2','smalldatetime') THEN N'datetime2'
                    WHEN @op<>'contains' AND @type IN ('tinyint','smallint','int','bigint','decimal','numeric','money','smallmoney','float','real')
                        THEN N'decimal(38,'+CONVERT(nvarchar(2),@scale)+N')'
                    WHEN @op IN ('eq','neq') AND @type IN ('bit','uniqueidentifier') THEN @type END;
                IF @conversion IS NULL THROW 51001, 'Invalid filter type.', 1;
                SET @value=N'CONVERT('+@conversion+N','+@value+CASE WHEN @conversion=N'datetime2' THEN N',126)' ELSE N')' END;
            END;
            IF @comparison IS NULL THROW 51001, 'Invalid filter operator.', 1;
            SET @predicate=@field+N' '+@comparison+N' '+@value
                +CASE WHEN @op='contains' THEN N' ESCAPE ''~''' ELSE N'' END;
        END;
        SET @where=@where+CASE WHEN @where=N'' THEN N' WHERE ' ELSE N' AND ' END+@predicate;
        FETCH NEXT FROM filters INTO @ordinal,@field,@type,@op,@scale;
    END;
    CLOSE filters;
    DEALLOCATE filters;

    DECLARE @statement nvarchar(max);
    IF @countOnly=1
        SET @statement=N'SELECT COUNT_BIG(*) FROM '+@qualified+@where+N';';
    ELSE
        SET @statement=N'SELECT '+@columns+N' FROM '+@qualified+@where
            +N' ORDER BY '+@primaryKey+N' OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY;';
    EXEC sys.sp_executesql @statement,
        N'@filters dbo.AgentReadFilters READONLY, @skip bigint, @take int', @filters, @skip, @take;
END;
GO
