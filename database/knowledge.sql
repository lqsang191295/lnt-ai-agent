:ON ERROR EXIT
USE master;
GO
IF DB_ID(N'LntAgentKnowledge') IS NULL
    CREATE DATABASE LntAgentKnowledge;
GO
IF EXISTS (SELECT 1 FROM sys.databases
    WHERE name=N'LntAgentKnowledge' AND is_read_committed_snapshot_on=0)
    ALTER DATABASE LntAgentKnowledge SET READ_COMMITTED_SNAPSHOT ON;
GO
USE LntAgentKnowledge;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.KnowledgeDocument', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KnowledgeDocument (
        Id uniqueidentifier NOT NULL CONSTRAINT PK_KnowledgeDocument PRIMARY KEY,
        ActiveVersionId uniqueidentifier NULL,
        CreatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME()
    );
    CREATE TABLE dbo.KnowledgeVersion (
        Id uniqueidentifier NOT NULL CONSTRAINT PK_KnowledgeVersion PRIMARY KEY,
        DocumentId uniqueidentifier NOT NULL,
        Revision int NOT NULL,
        FileName nvarchar(200) NOT NULL,
        FileHash binary(32) NOT NULL,
        FileData varbinary(max) NOT NULL,
        Status varchar(12) NOT NULL DEFAULT 'uploaded',
        IndexKey nvarchar(255) NULL,
        Error nvarchar(400) NULL,
        LeaseToken uniqueidentifier NULL,
        LeaseUntil datetime2(3) NULL,
        UpdatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_KnowledgeVersion_Document FOREIGN KEY (DocumentId) REFERENCES dbo.KnowledgeDocument(Id),
        CONSTRAINT UQ_KnowledgeVersion_Revision UNIQUE (DocumentId, Revision),
        CONSTRAINT CK_KnowledgeVersion_Status CHECK (Status IN ('uploaded','queued','processing','ready','failed'))
    );
    CREATE INDEX IX_KnowledgeVersion_Queue ON dbo.KnowledgeVersion(Status, UpdatedAt);
    CREATE INDEX IX_KnowledgeVersion_Hash ON dbo.KnowledgeVersion(FileHash, IndexKey, Status);
    CREATE TABLE dbo.KnowledgeChunk (
        VersionId uniqueidentifier NOT NULL,
        Ordinal int NOT NULL,
        Location nvarchar(120) NOT NULL,
        Body nvarchar(1400) NOT NULL,
        Embedding varbinary(max) NOT NULL,
        CONSTRAINT PK_KnowledgeChunk PRIMARY KEY (VersionId, Ordinal),
        CONSTRAINT FK_KnowledgeChunk_Version FOREIGN KEY (VersionId) REFERENCES dbo.KnowledgeVersion(Id) ON DELETE CASCADE
    );
END;
COMMIT;
GO

IF TYPE_ID(N'dbo.AgentKnowledgeChunkList') IS NULL
    EXEC(N'CREATE TYPE dbo.AgentKnowledgeChunkList AS TABLE (
        Ordinal int NOT NULL PRIMARY KEY, Location nvarchar(120) NOT NULL,
        Body nvarchar(1400) NOT NULL, Embedding varbinary(max) NOT NULL
    )');
GO

IF OBJECT_ID(N'dbo.AgentKnowledgeList', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentKnowledgeList AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentKnowledgeList
AS
BEGIN
    SET NOCOUNT ON;
    SELECT d.Id,v.Id,v.FileName,v.Revision,a.Revision,v.Status,v.Error,
           (SELECT COUNT(*) FROM dbo.KnowledgeChunk c WHERE c.VersionId=d.ActiveVersionId),v.UpdatedAt
    FROM dbo.KnowledgeDocument d
    CROSS APPLY (SELECT TOP (1) * FROM dbo.KnowledgeVersion WHERE DocumentId=d.Id ORDER BY Revision DESC) v
    LEFT JOIN dbo.KnowledgeVersion a ON a.Id=d.ActiveVersionId
    ORDER BY d.CreatedAt DESC;
END;
GO

IF OBJECT_ID(N'dbo.AgentKnowledgeUpload', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentKnowledgeUpload AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentKnowledgeUpload
    @replace uniqueidentifier, @document uniqueidentifier, @version uniqueidentifier,
    @name nvarchar(200), @hash binary(32), @data varbinary(max)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    DECLARE @revision int = 1;
    IF @replace IS NULL
        INSERT dbo.KnowledgeDocument(Id) VALUES (@document);
    ELSE
    BEGIN
        IF NOT EXISTS (SELECT 1 FROM dbo.KnowledgeDocument WITH (UPDLOCK, HOLDLOCK) WHERE Id=@document)
        BEGIN
            COMMIT;
            SELECT CONVERT(uniqueidentifier, NULL);
            RETURN;
        END;
        IF EXISTS (SELECT 1 FROM dbo.KnowledgeVersion
            WHERE DocumentId=@document AND Status IN ('queued','processing'))
        BEGIN
            COMMIT;
            SELECT CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000');
            RETURN;
        END;
        DECLARE @latest uniqueidentifier, @latestHash binary(32);
        SELECT TOP (1) @latest=Id, @latestHash=FileHash, @revision=Revision+1
        FROM dbo.KnowledgeVersion WHERE DocumentId=@document ORDER BY Revision DESC;
        IF @latestHash=@hash
        BEGIN
            COMMIT;
            SELECT @latest;
            RETURN;
        END;
    END;
    INSERT dbo.KnowledgeVersion(Id,DocumentId,Revision,FileName,FileHash,FileData)
    VALUES (@version,@document,@revision,@name,@hash,@data);
    COMMIT;
    SELECT @version;
END;
GO

IF OBJECT_ID(N'dbo.AgentKnowledgeQueue', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentKnowledgeQueue AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentKnowledgeQueue
    @id uniqueidentifier, @indexKey nvarchar(255)
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.KnowledgeVersion SET Status='queued', Error=NULL, UpdatedAt=SYSUTCDATETIME()
    WHERE Id=@id AND (Status IN ('uploaded','failed') OR (Status='ready' AND IndexKey<>@indexKey));
    IF @@ROWCOUNT=0 AND NOT EXISTS (SELECT 1 FROM dbo.KnowledgeVersion WHERE Id=@id)
        SELECT 0;
    ELSE SELECT 1;
END;
GO

IF OBJECT_ID(N'dbo.AgentKnowledgeClaim', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentKnowledgeClaim AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentKnowledgeClaim
    @token uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
    WITH nextJob AS (
        SELECT TOP (1) * FROM dbo.KnowledgeVersion WITH (UPDLOCK)
        WHERE Status='queued' OR (Status='processing' AND LeaseUntil<SYSUTCDATETIME())
        ORDER BY UpdatedAt, Id
    )
    UPDATE nextJob SET Status='processing', LeaseToken=@token,
        LeaseUntil=DATEADD(minute, 3, SYSUTCDATETIME()), UpdatedAt=SYSUTCDATETIME()
    OUTPUT inserted.Id,inserted.FileName,inserted.FileHash,inserted.FileData;
END;
GO

IF OBJECT_ID(N'dbo.AgentKnowledgeFindCached', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentKnowledgeFindCached AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentKnowledgeFindCached
    @hash binary(32), @key nvarchar(255)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Location,Body,Embedding
    FROM dbo.KnowledgeChunk WHERE VersionId=(
        SELECT TOP (1) Id FROM dbo.KnowledgeVersion
        WHERE FileHash=@hash AND IndexKey=@key AND Status='ready' ORDER BY UpdatedAt DESC
    ) ORDER BY Ordinal;
END;
GO

IF OBJECT_ID(N'dbo.AgentKnowledgeUpdateLease', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentKnowledgeUpdateLease AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentKnowledgeUpdateLease
    @id uniqueidentifier, @token uniqueidentifier, @error nvarchar(400)
AS
BEGIN
    SET NOCOUNT ON;
    IF @error IS NULL
        UPDATE dbo.KnowledgeVersion SET LeaseUntil=DATEADD(minute, 3, SYSUTCDATETIME())
        WHERE Id=@id AND LeaseToken=@token;
    ELSE
        UPDATE dbo.KnowledgeVersion SET Status='failed', Error=@error,
            LeaseToken=NULL, LeaseUntil=NULL, UpdatedAt=SYSUTCDATETIME()
        WHERE Id=@id AND LeaseToken=@token;
    SELECT @@ROWCOUNT;
END;
GO

IF OBJECT_ID(N'dbo.AgentKnowledgePublish', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentKnowledgePublish AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentKnowledgePublish
    @id uniqueidentifier, @token uniqueidentifier, @key nvarchar(255), @chunks dbo.AgentKnowledgeChunkList READONLY
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    DECLARE @document uniqueidentifier;
    SELECT @document=d.Id FROM dbo.KnowledgeDocument d WITH (UPDLOCK)
    WHERE d.Id=(SELECT DocumentId FROM dbo.KnowledgeVersion WHERE Id=@id);

    UPDATE dbo.KnowledgeVersion SET Status='ready', IndexKey=@key, Error=NULL,
        UpdatedAt=SYSUTCDATETIME(), LeaseToken=NULL, LeaseUntil=NULL
    WHERE Id=@id AND LeaseToken=@token;
    IF @@ROWCOUNT=0
    BEGIN
        ROLLBACK;
        SELECT 0;
        RETURN;
    END;

    DELETE dbo.KnowledgeChunk WHERE VersionId=@id;
    INSERT dbo.KnowledgeChunk(VersionId,Ordinal,Location,Body,Embedding)
    SELECT @id,Ordinal,Location,Body,Embedding FROM @chunks;

    UPDATE d SET ActiveVersionId=v.Id
    FROM dbo.KnowledgeDocument d JOIN dbo.KnowledgeVersion v ON v.DocumentId=d.Id
    LEFT JOIN dbo.KnowledgeVersion old ON old.Id=d.ActiveVersionId
    WHERE v.Id=@id AND (old.Id IS NULL OR old.Revision<=v.Revision);
    COMMIT;
    SELECT 1;
END;
GO

IF OBJECT_ID(N'dbo.AgentConfiguration', N'U') IS NULL
    CREATE TABLE dbo.AgentConfiguration (
        Id tinyint NOT NULL PRIMARY KEY CHECK (Id=1),
        Revision uniqueidentifier NOT NULL,
        SettingsJson nvarchar(max) NOT NULL
    );
GO
IF COL_LENGTH(N'dbo.AgentConfiguration', N'ProtectedSettings') IS NOT NULL
    EXEC sys.sp_rename N'dbo.AgentConfiguration.ProtectedSettings', N'SettingsJson', N'COLUMN';
GO
IF OBJECT_ID(N'dbo.AgentConfigurationGet', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentConfigurationGet AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentConfigurationGet
AS
BEGIN
    SET NOCOUNT ON;
    SELECT SettingsJson FROM dbo.AgentConfiguration WHERE Id=1;
END;
GO
IF OBJECT_ID(N'dbo.AgentConfigurationSave', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentConfigurationSave AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentConfigurationSave
    @expected uniqueidentifier, @revision uniqueidentifier, @settingsJson nvarchar(max)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    IF ISNULL(ISJSON(@settingsJson),0)=0 THROW 51002, 'Invalid agent settings JSON.', 1;
    DECLARE @current uniqueidentifier;
    SELECT @current=Revision FROM dbo.AgentConfiguration WITH (UPDLOCK,HOLDLOCK) WHERE Id=1;
    IF @current IS NULL AND @expected IS NULL
        INSERT dbo.AgentConfiguration(Id,Revision,SettingsJson) VALUES(1,@revision,@settingsJson);
    ELSE IF @current=@expected
        UPDATE dbo.AgentConfiguration SET Revision=@revision,SettingsJson=@settingsJson WHERE Id=1;
    ELSE
    BEGIN
        COMMIT;
        SELECT 0;
        RETURN;
    END;
    COMMIT;
    SELECT 1;
END;
GO

IF OBJECT_ID(N'dbo.AgentKnowledgeHasIndex', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentKnowledgeHasIndex AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentKnowledgeHasIndex
    @key nvarchar(255)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP (1) 1 FROM dbo.KnowledgeDocument d
    JOIN dbo.KnowledgeVersion v ON v.Id=d.ActiveVersionId WHERE v.IndexKey=@key;
END;
GO

IF OBJECT_ID(N'dbo.AgentKnowledgeReadPassages', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentKnowledgeReadPassages AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentKnowledgeReadPassages
    @key nvarchar(255), @documentIds nvarchar(max) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT v.Id,v.FileName,c.Location,c.Body,c.Embedding
    FROM dbo.KnowledgeDocument d JOIN dbo.KnowledgeVersion v ON v.Id=d.ActiveVersionId
    JOIN dbo.KnowledgeChunk c ON c.VersionId=v.Id WHERE v.IndexKey=@key
        AND (@documentIds IS NULL OR d.Id IN (
            SELECT TRY_CONVERT(uniqueidentifier, [value]) FROM OPENJSON(@documentIds)
        ));
END;
GO

IF OBJECT_ID(N'dbo.AgentKnowledgeDownload', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentKnowledgeDownload AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentKnowledgeDownload
    @id uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SELECT FileName,FileData FROM dbo.KnowledgeVersion WHERE Id=@id;
END;
GO

IF OBJECT_ID(N'dbo.AgentKnowledgeRemove', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.AgentKnowledgeRemove AS RETURN 0;');
GO
ALTER PROCEDURE dbo.AgentKnowledgeRemove
    @id uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    IF NOT EXISTS (SELECT 1 FROM dbo.KnowledgeDocument WITH (UPDLOCK, HOLDLOCK) WHERE Id=@id)
    BEGIN
        ROLLBACK;
        SELECT -1;
        RETURN;
    END;
    IF EXISTS (SELECT 1 FROM dbo.KnowledgeVersion WITH (UPDLOCK, HOLDLOCK)
        WHERE DocumentId=@id AND Status IN ('queued','processing'))
    BEGIN
        ROLLBACK;
        SELECT -2;
        RETURN;
    END;
    DELETE dbo.KnowledgeVersion WHERE DocumentId=@id;
    DELETE dbo.KnowledgeDocument WHERE Id=@id;
    COMMIT;
    SELECT 1;
END;
GO
