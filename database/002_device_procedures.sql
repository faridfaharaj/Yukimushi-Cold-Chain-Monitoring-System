USE Yukimushi;
GO

CREATE OR ALTER PROCEDURE dbo.usp_RegisterDevice
    @Organization NVARCHAR(256),
    @Name         NVARCHAR(256),
    @Model        NVARCHAR(256) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @OrganizationId INT;

    SELECT @OrganizationId = id
    FROM dbo.Organization
    WHERE name = @Organization;

    IF @OrganizationId IS NULL
        THROW 50001, 'Organization not found.', 1;

    IF EXISTS (SELECT 1 FROM dbo.Logger WHERE organizationId = @OrganizationId AND name = @Name)
        THROW 50002, 'A device with this name already exists in the organization.', 1;

    INSERT INTO dbo.Logger (organizationId, name, model)
    VALUES (@OrganizationId, @Name, @Model);

    SELECT CAST(SCOPE_IDENTITY() AS INT) AS id;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_UpdateState
    @Name  NVARCHAR(256),
    @State SMALLINT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @LoggerId INT;
    DECLARE @Matches  INT;

    SELECT @Matches = COUNT(*), @LoggerId = MIN(id)
    FROM dbo.Logger
    WHERE name = @Name;

    IF @Matches = 0
        THROW 50003, 'Device not found.', 1;

    IF @Matches > 1
        THROW 50004, 'Device name is ambiguous across organizations.', 1;

    INSERT INTO dbo.LoggerStateUpdate (loggerId, state, updatedAt)
    VALUES (@LoggerId, @State, SYSUTCDATETIME());

    SELECT CAST(SCOPE_IDENTITY() AS INT) AS id;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_DeleteDevice
    @Id INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Rows INT;

    BEGIN TRANSACTION;

    DELETE FROM dbo.LoggerGroup WHERE loggerId = @Id;

    DELETE FROM dbo.Logger WHERE id = @Id;
    SET @Rows = @@ROWCOUNT;

    COMMIT TRANSACTION;

    SELECT @Rows AS affectedRows;
END
GO
