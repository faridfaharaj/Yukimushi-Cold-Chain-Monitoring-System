USE Yukimushi;
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetReadingsByDateRange
    @From   DATETIME2,
    @To     DATETIME2,
    @Device NVARCHAR(40) = NULL,
    @Group  NVARCHAR(40) = NULL
    @kind  NVARCHAR(40) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        r.id AS Id,
        d.mac AS Device,
        k.name AS Kind,
        r.recorded_at AS TimeStamp,
        fr.value AS Value,
        br.value AS State,
        gr.longitude AS Longitude,
        gr.latitude AS Latitude
    FROM dbo.reading r
    INNER JOIN dbo.device d                ON d.id = r.device_id
    INNER JOIN dbo.device_group g          ON g.id = d.group_id
    INNER JOIN dbo.kind k                  ON k.id = r.kind_id
    LEFT JOIN dbo.float_reading fr         ON fr.reading_id = r.id
    LEFT JOIN dbo.boolean_reading br       ON br.reading_id = r.id
    LEFT JOIN dbo.geoespatial_reading gr   ON gr.reading_id = r.id
    WHERE r.recorded_at >= @From
      AND r.recorded_at <= @To
      AND (@Device IS NULL OR d.mac = @Device OR d.nombre = @Device)
      AND (@Group  IS NULL OR g.nombre = @Group)
      AND (@Kind  IS NULL OR g.nombre = @Group)
    GROUP BY k.name ORDER BY r.recorded_at;
END


CREATE OR ALTER PROCEDURE dbo.usp_RegisterDevice
    @Mac   NVARCHAR(12),
    @Model     NVARCHAR(256),
AS
BEGIN
    SET NOCOUNT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        INSERT INTO dbo.device (Mac, Model)
        VALUES (@Mac, @Model);

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;

        THROW;
    END CATCH;
END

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
END;
GO
