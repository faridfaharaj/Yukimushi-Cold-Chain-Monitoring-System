USE Yukimushi;
GO

CREATE OR ALTER PROCEDURE dbo.usp_CreateFloatReading
    @Device  NVARCHAR(256),
    @TakenAt DATETIME2(7),
    @Kind    NVARCHAR(64),
    @Value   DECIMAL(18,4)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @LoggerId INT, @Matches INT;

    SELECT @Matches = COUNT(*), @LoggerId = MIN(id)
    FROM dbo.Logger
    WHERE name = @Device;

    IF @Matches = 0 THROW 50003, 'Device not found.', 1;
    IF @Matches > 1 THROW 50004, 'Device name is ambiguous across organizations.', 1;

    IF LOWER(@Kind) = 'temperature'
        INSERT INTO dbo.LoggerReading (loggerId, recordedAt, temperatureC)
        VALUES (@LoggerId, @TakenAt, @Value);
    ELSE IF LOWER(@Kind) = 'humidity'
        INSERT INTO dbo.LoggerReading (loggerId, recordedAt, humidityPercent)
        VALUES (@LoggerId, @TakenAt, @Value);
    ELSE IF LOWER(@Kind) = 'light'
        INSERT INTO dbo.LoggerReading (loggerId, recordedAt, lightLux)
        VALUES (@LoggerId, @TakenAt, @Value);
    ELSE
        THROW 50002, 'Unknown reading kind', 1;

    SELECT CAST(SCOPE_IDENTITY() AS BIGINT) AS id;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_CreateGeospatialReading
    @Device    NVARCHAR(256),
    @TakenAt   DATETIME2(7),
    @Kind      NVARCHAR(64),
    @Longitude DECIMAL(9,6),
    @Latitude  DECIMAL(9,6)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @LoggerId INT, @Matches INT;

    SELECT @Matches = COUNT(*), @LoggerId = MIN(id)
    FROM dbo.Logger
    WHERE name = @Device;

    IF @Matches = 0 THROW 50003, 'Device not found.', 1;
    IF @Matches > 1 THROW 50004, 'Device name is ambiguous across organizations.', 1;

    INSERT INTO dbo.LoggerLocationUpdate (loggerId, recordedAt, latitude, longitude)
    VALUES (@LoggerId, @TakenAt, @Latitude, @Longitude);

    SELECT CAST(SCOPE_IDENTITY() AS BIGINT) AS id;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_CreateBooleanReading
    @Device  NVARCHAR(256),
    @TakenAt DATETIME2(7),
    @Kind    NVARCHAR(64),
    @State   BIT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @LoggerId INT, @Matches INT;

    SELECT @Matches = COUNT(*), @LoggerId = MIN(id)
    FROM dbo.Logger
    WHERE name = @Device;

    IF @Matches = 0 THROW 50003, 'Device not found.', 1;
    IF @Matches > 1 THROW 50004, 'Device name is ambiguous across organizations.', 1;

    INSERT INTO dbo.LoggerEvent (loggerId, event)
    VALUES (@LoggerId, CASE WHEN @State = 1 THEN 1 ELSE 0 END);

    SELECT CAST(SCOPE_IDENTITY() AS INT) AS id;
END
GO
