USE Yukimushi;
GO

-- ===== Devices =====
CREATE OR ALTER PROCEDURE dbo.usp_AddDevice
    @UserId         NVARCHAR(450),
    @OrganizationId INT,
    @Name           NVARCHAR(256),
    @Model          NVARCHAR(256) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    SET @Name = LTRIM(RTRIM(@Name));
    SET @Model = NULLIF(LTRIM(RTRIM(ISNULL(@Model, ''))), '');

    IF @Name = '' THROW 50011, 'The device name is required.', 1;

    IF EXISTS (SELECT 1 FROM dbo.Logger WHERE name = @Name)
        THROW 50015, 'A device with this name already exists. Names must be unique because devices are identified by name over MQTT.', 1;

    INSERT INTO dbo.Logger (organizationId, name, model)
    VALUES (@OrganizationId, @Name, @Model);

    SELECT CAST(SCOPE_IDENTITY() AS INT) AS id;
END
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

    IF @Matches = 0 THROW 50003, 'Device not found.', 1;
    IF @Matches > 1 THROW 50004, 'Device name is ambiguous across organizations.', 1;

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

CREATE OR ALTER PROCEDURE dbo.usp_ResolveLogger
    @Name NVARCHAR(256)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP 1 id, organizationId
    FROM dbo.Logger
    WHERE name = @Name
    ORDER BY id;

    SELECT lg.loggerId, lg.groupId
    FROM dbo.LoggerGroup lg
    INNER JOIN dbo.Logger l ON l.id = lg.loggerId
    WHERE l.name = @Name;
END
GO

-- ===== Settings / thresholds =====
CREATE OR ALTER PROCEDURE dbo.usp_SaveDeviceSettings
    @UserId           NVARCHAR(450),
    @OrganizationId   INT,
    @LoggerId         INT,
    @GroupsJson       NVARCHAR(MAX),
    @NewGroupsJson    NVARCHAR(MAX),
    @DeleteGroupsJson NVARCHAR(MAX),
    @ThresholdsJson   NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    IF NOT EXISTS (SELECT 1 FROM dbo.Logger WHERE id = @LoggerId AND organizationId = @OrganizationId)
        THROW 50012, 'Device not found.', 1;

    DECLARE @Thresholds TABLE (
        kind     NVARCHAR(32)  NOT NULL PRIMARY KEY,
        minValue DECIMAL(10,2) NULL,
        maxValue DECIMAL(10,2) NULL
    );

    INSERT INTO @Thresholds (kind, minValue, maxValue)
    SELECT LOWER(kind), minValue, maxValue
    FROM OPENJSON(@ThresholdsJson)
    WITH (kind NVARCHAR(32) '$.kind', minValue DECIMAL(10,2) '$.min', maxValue DECIMAL(10,2) '$.max');

    IF EXISTS (SELECT 1 FROM @Thresholds WHERE kind NOT IN ('temperature', 'humidity', 'light'))
        THROW 50011, 'Unknown reading type.', 1;

    IF EXISTS (SELECT 1 FROM @Thresholds WHERE minValue IS NOT NULL AND maxValue IS NOT NULL AND minValue > maxValue)
        THROW 50011, 'A minimum cannot be greater than its maximum.', 1;

    IF EXISTS (
        SELECT 1 FROM OPENJSON(@NewGroupsJson) WITH (name NVARCHAR(MAX) '$.name')
        WHERE LEN(LTRIM(RTRIM(name))) > 256)
        THROW 50011, 'A group name is too long.', 1;

    DECLARE @NewGroups TABLE (
        name   NVARCHAR(256) NOT NULL PRIMARY KEY,
        joinIt BIT           NOT NULL
    );

    INSERT INTO @NewGroups (name, joinIt)
    SELECT CAST(LTRIM(RTRIM(name)) AS NVARCHAR(256)), MAX(CAST(joinIt AS INT))
    FROM OPENJSON(@NewGroupsJson) WITH (name NVARCHAR(MAX) '$.name', joinIt BIT '$.join')
    WHERE LTRIM(RTRIM(ISNULL(name, ''))) <> ''
    GROUP BY CAST(LTRIM(RTRIM(name)) AS NVARCHAR(256));

    BEGIN TRANSACTION;

    DELETE g
    FROM dbo.OrganizationGroup g
    WHERE g.organizationId = @OrganizationId
      AND g.id IN (SELECT CAST(value AS INT) FROM OPENJSON(@DeleteGroupsJson));

    INSERT INTO dbo.OrganizationGroup (name, organizationId)
    SELECT n.name, @OrganizationId
    FROM @NewGroups n
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.OrganizationGroup g
        WHERE g.organizationId = @OrganizationId AND g.name = n.name);

    DELETE FROM dbo.LoggerThreshold WHERE loggerId = @LoggerId;

    INSERT INTO dbo.LoggerThreshold (loggerId, kind, minValue, maxValue)
    SELECT @LoggerId, kind, minValue, maxValue
    FROM @Thresholds
    WHERE minValue IS NOT NULL OR maxValue IS NOT NULL;

    DELETE FROM dbo.LoggerGroup WHERE loggerId = @LoggerId;

    INSERT INTO dbo.LoggerGroup (groupId, loggerId)
    SELECT DISTINCT g.id, @LoggerId
    FROM dbo.OrganizationGroup g
    WHERE g.organizationId = @OrganizationId
      AND (
            g.id IN (SELECT CAST(value AS INT) FROM OPENJSON(@GroupsJson))
         OR g.name IN (SELECT name FROM @NewGroups WHERE joinIt = 1)
      );

    COMMIT TRANSACTION;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_UpdateDeviceThresholds
    @UserId         NVARCHAR(450),
    @OrganizationId INT,
    @LoggerId       INT,
    @ThresholdsJson NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    IF NOT EXISTS (SELECT 1 FROM dbo.Logger WHERE id = @LoggerId AND organizationId = @OrganizationId)
        THROW 50012, 'Device not found.', 1;

    DECLARE @Thresholds TABLE (
        kind     NVARCHAR(32)  NOT NULL PRIMARY KEY,
        minValue DECIMAL(10,2) NULL,
        maxValue DECIMAL(10,2) NULL
    );

    INSERT INTO @Thresholds (kind, minValue, maxValue)
    SELECT LOWER(kind), minValue, maxValue
    FROM OPENJSON(@ThresholdsJson)
    WITH (kind NVARCHAR(32) '$.kind', minValue DECIMAL(10,2) '$.min', maxValue DECIMAL(10,2) '$.max');

    IF EXISTS (SELECT 1 FROM @Thresholds WHERE kind NOT IN ('temperature', 'humidity', 'light'))
        THROW 50011, 'Unknown reading type.', 1;

    IF EXISTS (SELECT 1 FROM @Thresholds WHERE minValue IS NOT NULL AND maxValue IS NOT NULL AND minValue > maxValue)
        THROW 50011, 'A minimum cannot be greater than its maximum.', 1;

    BEGIN TRANSACTION;

    DELETE FROM dbo.LoggerThreshold WHERE loggerId = @LoggerId;

    INSERT INTO dbo.LoggerThreshold (loggerId, kind, minValue, maxValue)
    SELECT @LoggerId, kind, minValue, maxValue
    FROM @Thresholds
    WHERE minValue IS NOT NULL OR maxValue IS NOT NULL;

    COMMIT TRANSACTION;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_UpdateDeviceSettings
    @UserId         NVARCHAR(450),
    @OrganizationId INT,
    @LoggerId       INT,
    @GroupsJson     NVARCHAR(MAX),
    @ThresholdsJson NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    IF NOT EXISTS (SELECT 1 FROM dbo.Logger WHERE id = @LoggerId AND organizationId = @OrganizationId)
        THROW 50012, 'Device not found.', 1;

    DECLARE @Thresholds TABLE (
        kind     NVARCHAR(32)  NOT NULL PRIMARY KEY,
        minValue DECIMAL(10,2) NULL,
        maxValue DECIMAL(10,2) NULL
    );

    INSERT INTO @Thresholds (kind, minValue, maxValue)
    SELECT LOWER(kind), minValue, maxValue
    FROM OPENJSON(@ThresholdsJson)
    WITH (kind NVARCHAR(32) '$.kind', minValue DECIMAL(10,2) '$.min', maxValue DECIMAL(10,2) '$.max');

    IF EXISTS (SELECT 1 FROM @Thresholds WHERE kind NOT IN ('temperature', 'humidity', 'light'))
        THROW 50011, 'Unknown reading type.', 1;

    IF EXISTS (SELECT 1 FROM @Thresholds WHERE minValue IS NOT NULL AND maxValue IS NOT NULL AND minValue > maxValue)
        THROW 50011, 'A minimum cannot be greater than its maximum.', 1;

    BEGIN TRANSACTION;

    DELETE FROM dbo.LoggerThreshold WHERE loggerId = @LoggerId;

    INSERT INTO dbo.LoggerThreshold (loggerId, kind, minValue, maxValue)
    SELECT @LoggerId, kind, minValue, maxValue
    FROM @Thresholds
    WHERE minValue IS NOT NULL OR maxValue IS NOT NULL;

    DELETE FROM dbo.LoggerGroup WHERE loggerId = @LoggerId;

    INSERT INTO dbo.LoggerGroup (groupId, loggerId)
    SELECT DISTINCT g.id, @LoggerId
    FROM OPENJSON(@GroupsJson) j
    INNER JOIN dbo.OrganizationGroup g
        ON g.id = CAST(j.value AS INT) AND g.organizationId = @OrganizationId;

    COMMIT TRANSACTION;
END
GO

-- ===== Groups =====
CREATE OR ALTER PROCEDURE dbo.usp_GetGroupsWithDevices
    @UserId         NVARCHAR(450),
    @OrganizationId INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    SELECT id, name
    FROM dbo.OrganizationGroup
    WHERE organizationId = @OrganizationId
    ORDER BY name;

    SELECT lg.groupId, lg.loggerId
    FROM dbo.LoggerGroup lg
    INNER JOIN dbo.OrganizationGroup g ON g.id = lg.groupId
    WHERE g.organizationId = @OrganizationId;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_CreateGroup
    @UserId         NVARCHAR(450),
    @OrganizationId INT,
    @Name           NVARCHAR(256)
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    SET @Name = LTRIM(RTRIM(@Name));
    IF @Name = '' THROW 50011, 'The group name is required.', 1;

    IF EXISTS (SELECT 1 FROM dbo.OrganizationGroup WHERE organizationId = @OrganizationId AND name = @Name)
        THROW 50014, 'A group with this name already exists.', 1;

    INSERT INTO dbo.OrganizationGroup (name, organizationId) VALUES (@Name, @OrganizationId);

    SELECT CAST(SCOPE_IDENTITY() AS INT) AS id, @Name AS name;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_DeleteGroup
    @UserId         NVARCHAR(450),
    @OrganizationId INT,
    @GroupId        INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationGroup WHERE id = @GroupId AND organizationId = @OrganizationId)
        THROW 50013, 'Group not found.', 1;

    DELETE FROM dbo.OrganizationGroup WHERE id = @GroupId;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_AddLoggerToGroup
    @UserId         NVARCHAR(450),
    @OrganizationId INT,
    @GroupId        INT,
    @LoggerId       INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationGroup WHERE id = @GroupId AND organizationId = @OrganizationId)
        THROW 50013, 'Group not found.', 1;

    IF NOT EXISTS (SELECT 1 FROM dbo.Logger WHERE id = @LoggerId AND organizationId = @OrganizationId)
        THROW 50012, 'Device not found.', 1;

    IF NOT EXISTS (SELECT 1 FROM dbo.LoggerGroup WHERE groupId = @GroupId AND loggerId = @LoggerId)
        INSERT INTO dbo.LoggerGroup (groupId, loggerId) VALUES (@GroupId, @LoggerId);
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_RemoveLoggerFromGroup
    @UserId         NVARCHAR(450),
    @OrganizationId INT,
    @GroupId        INT,
    @LoggerId       INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationGroup WHERE id = @GroupId AND organizationId = @OrganizationId)
        THROW 50013, 'Group not found.', 1;

    DELETE FROM dbo.LoggerGroup WHERE groupId = @GroupId AND loggerId = @LoggerId;
END
GO

-- ===== Organization lookups =====
CREATE OR ALTER PROCEDURE dbo.usp_GetUserOrganizations
    @UserId NVARCHAR(450)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT o.id, o.name, m.isOwner, o.planExpirationDate
    FROM dbo.OrganizationMember m
    INNER JOIN dbo.Organization o ON o.id = m.organizationId
    WHERE m.userId = @UserId
    ORDER BY o.name;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetOrganizationLoggers
    @UserId NVARCHAR(450),
    @OrganizationId INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    SELECT id, name, model
    FROM dbo.Logger
    WHERE organizationId = @OrganizationId
    ORDER BY name;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetOrganizationGroups
    @UserId NVARCHAR(450),
    @OrganizationId INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    SELECT id, name
    FROM dbo.OrganizationGroup
    WHERE organizationId = @OrganizationId
    ORDER BY name;
END
GO

-- ===== Dashboard / series =====
CREATE OR ALTER PROCEDURE dbo.usp_GetSeries
    @UserId         NVARCHAR(450),
    @OrganizationId INT,
    @Kind           NVARCHAR(64),
    @From           DATETIME2(7),
    @To             DATETIME2(7),
    @LoggerId       INT = NULL,
    @GroupId        INT = NULL,
    @BucketSeconds  INT = 1
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    IF @BucketSeconds < 1 SET @BucketSeconds = 1;
    DECLARE @K NVARCHAR(64) = LOWER(@Kind);

    IF @K IN ('temperature', 'humidity', 'light')
    BEGIN
        SELECT b.bucket AS t, AVG(CAST(x.val AS FLOAT)) AS v
        FROM dbo.LoggerReading r
        INNER JOIN dbo.Logger l ON l.id = r.loggerId
        CROSS APPLY (SELECT CASE @K WHEN 'temperature' THEN r.temperatureC
                                    WHEN 'humidity'    THEN r.humidityPercent
                                    ELSE r.lightLux END AS val) x
        CROSS APPLY (SELECT DATEADD(SECOND,
                        (DATEDIFF(SECOND, '2000-01-01', r.recordedAt) / @BucketSeconds) * @BucketSeconds,
                        CAST('2000-01-01' AS DATETIME2(7))) AS bucket) b
        WHERE l.organizationId = @OrganizationId
          AND r.recordedAt >= @From AND r.recordedAt <= @To
          AND x.val IS NOT NULL
          AND (@LoggerId IS NULL OR r.loggerId = @LoggerId)
          AND (@GroupId IS NULL OR EXISTS (
                SELECT 1 FROM dbo.LoggerGroup lg
                WHERE lg.loggerId = r.loggerId AND lg.groupId = @GroupId))
        GROUP BY b.bucket
        ORDER BY b.bucket;
    END
    ELSE
    BEGIN
        SELECT b.bucket AS t, AVG(CAST(e.state AS FLOAT)) AS v
        FROM dbo.LoggerEvent e
        INNER JOIN dbo.Logger l ON l.id = e.loggerId
        CROSS APPLY (SELECT DATEADD(SECOND,
                        (DATEDIFF(SECOND, '2000-01-01', e.recordedAt) / @BucketSeconds) * @BucketSeconds,
                        CAST('2000-01-01' AS DATETIME2(7))) AS bucket) b
        WHERE l.organizationId = @OrganizationId
          AND e.kind = @Kind
          AND e.recordedAt >= @From AND e.recordedAt <= @To
          AND (@LoggerId IS NULL OR e.loggerId = @LoggerId)
          AND (@GroupId IS NULL OR EXISTS (
                SELECT 1 FROM dbo.LoggerGroup lg
                WHERE lg.loggerId = e.loggerId AND lg.groupId = @GroupId))
        GROUP BY b.bucket
        ORDER BY b.bucket;
    END
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetReadingKinds
    @UserId         NVARCHAR(450),
    @OrganizationId INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    SELECT DISTINCT e.kind
    FROM dbo.LoggerEvent e
    INNER JOIN dbo.Logger l ON l.id = e.loggerId
    WHERE l.organizationId = @OrganizationId AND e.kind <> 'unknown'
    ORDER BY e.kind;
END
GO

-- @BucketSeconds = 0 returns raw rows, > 0 returns averages per time bucket
CREATE OR ALTER PROCEDURE dbo.usp_GetReadingsForDashboard
    @UserId         NVARCHAR(450),
    @OrganizationId INT,
    @From           DATETIME2(7),
    @To             DATETIME2(7),
    @LoggerId       INT = NULL,
    @GroupId        INT = NULL,
    @BucketSeconds  INT = 0
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    IF @BucketSeconds <= 0
    BEGIN
        SELECT r.loggerId, r.recordedAt, r.temperatureC, r.humidityPercent, r.lightLux
        FROM dbo.LoggerReading r
        INNER JOIN dbo.Logger l ON l.id = r.loggerId
        WHERE l.organizationId = @OrganizationId
          AND r.recordedAt >= @From AND r.recordedAt <= @To
          AND (@LoggerId IS NULL OR r.loggerId = @LoggerId)
          AND (@GroupId IS NULL OR EXISTS (
                SELECT 1 FROM dbo.LoggerGroup lg
                WHERE lg.loggerId = r.loggerId AND lg.groupId = @GroupId))
        ORDER BY r.recordedAt;
    END
    ELSE
    BEGIN
        SELECT r.loggerId,
               b.bucket AS recordedAt,
               AVG(r.temperatureC)    AS temperatureC,
               AVG(r.humidityPercent) AS humidityPercent,
               AVG(r.lightLux)        AS lightLux
        FROM dbo.LoggerReading r
        INNER JOIN dbo.Logger l ON l.id = r.loggerId
        CROSS APPLY (SELECT DATEADD(SECOND,
                        (DATEDIFF(SECOND, '2000-01-01', r.recordedAt) / @BucketSeconds) * @BucketSeconds,
                        CAST('2000-01-01' AS DATETIME2(7))) AS bucket) b
        WHERE l.organizationId = @OrganizationId
          AND r.recordedAt >= @From AND r.recordedAt <= @To
          AND (@LoggerId IS NULL OR r.loggerId = @LoggerId)
          AND (@GroupId IS NULL OR EXISTS (
                SELECT 1 FROM dbo.LoggerGroup lg
                WHERE lg.loggerId = r.loggerId AND lg.groupId = @GroupId))
        GROUP BY r.loggerId, b.bucket
        ORDER BY b.bucket;
    END
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetEventsForDashboard
    @UserId         NVARCHAR(450),
    @OrganizationId INT,
    @From           DATETIME2(7),
    @To             DATETIME2(7),
    @LoggerId       INT = NULL,
    @GroupId        INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    SELECT e.loggerId, e.recordedAt, e.kind, e.state
    FROM dbo.LoggerEvent e
    INNER JOIN dbo.Logger l ON l.id = e.loggerId
    WHERE l.organizationId = @OrganizationId
      AND e.recordedAt >= @From AND e.recordedAt <= @To
      AND (@LoggerId IS NULL OR e.loggerId = @LoggerId)
      AND (@GroupId IS NULL OR EXISTS (
            SELECT 1 FROM dbo.LoggerGroup lg
            WHERE lg.loggerId = e.loggerId AND lg.groupId = @GroupId))
    ORDER BY e.recordedAt;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetLocationsForDashboard
    @UserId         NVARCHAR(450),
    @OrganizationId INT,
    @From           DATETIME2(7),
    @To             DATETIME2(7),
    @LoggerId       INT = NULL,
    @GroupId        INT = NULL,
    @BucketSeconds  INT = 0
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    IF @BucketSeconds <= 0
    BEGIN
        SELECT u.loggerId, u.recordedAt, u.latitude, u.longitude
        FROM dbo.LoggerLocationUpdate u
        INNER JOIN dbo.Logger l ON l.id = u.loggerId
        WHERE l.organizationId = @OrganizationId
          AND u.recordedAt >= @From AND u.recordedAt <= @To
          AND (@LoggerId IS NULL OR u.loggerId = @LoggerId)
          AND (@GroupId IS NULL OR EXISTS (
                SELECT 1 FROM dbo.LoggerGroup lg
                WHERE lg.loggerId = u.loggerId AND lg.groupId = @GroupId))
        ORDER BY u.recordedAt;
    END
    ELSE
    BEGIN
        WITH x AS (
            SELECT u.loggerId, u.recordedAt, u.latitude, u.longitude,
                   ROW_NUMBER() OVER (
                       PARTITION BY u.loggerId, DATEDIFF(SECOND, '2000-01-01', u.recordedAt) / @BucketSeconds
                       ORDER BY u.recordedAt DESC) AS rn
            FROM dbo.LoggerLocationUpdate u
            INNER JOIN dbo.Logger l ON l.id = u.loggerId
            WHERE l.organizationId = @OrganizationId
              AND u.recordedAt >= @From AND u.recordedAt <= @To
              AND (@LoggerId IS NULL OR u.loggerId = @LoggerId)
              AND (@GroupId IS NULL OR EXISTS (
                    SELECT 1 FROM dbo.LoggerGroup lg
                    WHERE lg.loggerId = u.loggerId AND lg.groupId = @GroupId))
        )
        SELECT loggerId, recordedAt, latitude, longitude
        FROM x
        WHERE rn = 1
        ORDER BY recordedAt;
    END
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetDeviceTiles
    @UserId         NVARCHAR(450),
    @OrganizationId INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    DECLARE @Now DATETIME2(7) = SYSUTCDATETIME();

    SELECT l.id, l.name, l.model,
           CAST(CASE WHEN a.lastAlive >= DATEADD(MINUTE, -5, @Now) THEN 1 ELSE 0 END AS BIT) AS isOnline,
           a.lastAlive,
           t.temperatureC,
           t.recordedAt AS temperatureAt
    FROM dbo.Logger l
    OUTER APPLY (
        SELECT MAX(e.recordedAt) AS lastAlive
        FROM dbo.LoggerEvent e
        WHERE e.loggerId = l.id AND e.kind = 'Alive'
    ) a
    OUTER APPLY (
        SELECT TOP 1 r.temperatureC, r.recordedAt
        FROM dbo.LoggerReading r
        WHERE r.loggerId = l.id AND r.temperatureC IS NOT NULL
        ORDER BY r.recordedAt DESC
    ) t
    WHERE l.organizationId = @OrganizationId
    ORDER BY l.name;

    SELECT al.loggerId, al.id, al.kind, al.message, al.startedAt
    FROM dbo.LoggerAlert al
    INNER JOIN dbo.Logger l ON l.id = al.loggerId
    WHERE l.organizationId = @OrganizationId AND al.resolvedAt IS NULL
    ORDER BY al.startedAt;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetDeviceDetails
    @UserId         NVARCHAR(450),
    @OrganizationId INT,
    @LoggerId       INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.OrganizationMember WHERE userId = @UserId AND organizationId = @OrganizationId)
        THROW 50010, 'Not a member of this organization.', 1;

    IF NOT EXISTS (SELECT 1 FROM dbo.Logger WHERE id = @LoggerId AND organizationId = @OrganizationId)
        THROW 50012, 'Device not found.', 1;

    DECLARE @Now DATETIME2(7) = SYSUTCDATETIME();

    SELECT l.id, l.name, l.model,
           CAST(CASE WHEN a.lastAlive >= DATEADD(MINUTE, -5, @Now) THEN 1 ELSE 0 END AS BIT) AS isOnline,
           a.lastAlive,
           t.temperatureC,    t.recordedAt AS temperatureAt,
           h.humidityPercent, h.recordedAt AS humidityAt,
           x.lightLux,        x.recordedAt AS lightAt
    FROM dbo.Logger l
    OUTER APPLY (
        SELECT MAX(e.recordedAt) AS lastAlive
        FROM dbo.LoggerEvent e
        WHERE e.loggerId = l.id AND e.kind = 'Alive'
    ) a
    OUTER APPLY (
        SELECT TOP 1 r.temperatureC, r.recordedAt
        FROM dbo.LoggerReading r
        WHERE r.loggerId = l.id AND r.temperatureC IS NOT NULL
        ORDER BY r.recordedAt DESC
    ) t
    OUTER APPLY (
        SELECT TOP 1 r.humidityPercent, r.recordedAt
        FROM dbo.LoggerReading r
        WHERE r.loggerId = l.id AND r.humidityPercent IS NOT NULL
        ORDER BY r.recordedAt DESC
    ) h
    OUTER APPLY (
        SELECT TOP 1 r.lightLux, r.recordedAt
        FROM dbo.LoggerReading r
        WHERE r.loggerId = l.id AND r.lightLux IS NOT NULL
        ORDER BY r.recordedAt DESC
    ) x
    WHERE l.id = @LoggerId;

    SELECT g.id, g.name,
           CAST(CASE WHEN lg.id IS NULL THEN 0 ELSE 1 END AS BIT) AS isMember
    FROM dbo.OrganizationGroup g
    LEFT JOIN dbo.LoggerGroup lg ON lg.groupId = g.id AND lg.loggerId = @LoggerId
    WHERE g.organizationId = @OrganizationId
    ORDER BY g.name;

    SELECT kind, minValue, maxValue
    FROM dbo.LoggerThreshold
    WHERE loggerId = @LoggerId;

    SELECT TOP 20 id, kind, message, startedAt, resolvedAt
    FROM dbo.LoggerAlert
    WHERE loggerId = @LoggerId
    ORDER BY startedAt DESC;
END
GO

-- ===== Alerts =====
CREATE OR ALTER PROCEDURE dbo.usp_EvaluateAlerts
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Now DATETIME2(7) = SYSUTCDATETIME();

    CREATE TABLE #Problems (
        loggerId INT           NOT NULL,
        kind     NVARCHAR(32)  NOT NULL,
        value    DECIMAL(10,2) NULL,
        message  NVARCHAR(512) NOT NULL,
        PRIMARY KEY (loggerId, kind)
    );

    INSERT INTO #Problems (loggerId, kind, value, message)
    SELECT l.id, t.kind, v.value,
           CONCAT(UPPER(LEFT(t.kind, 1)), SUBSTRING(t.kind, 2, 31), ' is ', CAST(v.value AS NVARCHAR(32)),
                  CASE WHEN t.maxValue IS NOT NULL AND v.value > t.maxValue
                       THEN CONCAT(', above the maximum of ', CAST(t.maxValue AS NVARCHAR(32)))
                       ELSE CONCAT(', below the minimum of ', CAST(t.minValue AS NVARCHAR(32)))
                  END)
    FROM dbo.Logger l
    INNER JOIN dbo.LoggerThreshold t ON t.loggerId = l.id
    CROSS APPLY (
        SELECT TOP 1 CASE t.kind WHEN 'temperature' THEN r.temperatureC
                                 WHEN 'humidity'    THEN r.humidityPercent
                                 ELSE r.lightLux END AS value
        FROM dbo.LoggerReading r
        WHERE r.loggerId = l.id
          AND CASE t.kind WHEN 'temperature' THEN r.temperatureC
                          WHEN 'humidity'    THEN r.humidityPercent
                          ELSE r.lightLux END IS NOT NULL
        ORDER BY r.recordedAt DESC
    ) v
    WHERE (t.minValue IS NOT NULL AND v.value < t.minValue)
       OR (t.maxValue IS NOT NULL AND v.value > t.maxValue);

    INSERT INTO #Problems (loggerId, kind, value, message)
    SELECT l.id, 'offline', NULL,
           CONCAT('No "Alive" signal since ', CONVERT(NVARCHAR(19), a.lastAlive, 120), ' UTC')
    FROM dbo.Logger l
    CROSS APPLY (
        SELECT MAX(e.recordedAt) AS lastAlive
        FROM dbo.LoggerEvent e
        WHERE e.loggerId = l.id AND e.kind = 'Alive'
    ) a
    WHERE a.lastAlive IS NOT NULL AND a.lastAlive < DATEADD(MINUTE, -5, @Now);

    BEGIN TRANSACTION;

    UPDATE al
    SET message = p.message, value = p.value
    FROM dbo.LoggerAlert al
    INNER JOIN #Problems p ON p.loggerId = al.loggerId AND p.kind = al.kind
    WHERE al.resolvedAt IS NULL;

    UPDATE al
    SET resolvedAt = @Now
    FROM dbo.LoggerAlert al
    WHERE al.resolvedAt IS NULL
      AND NOT EXISTS (SELECT 1 FROM #Problems p WHERE p.loggerId = al.loggerId AND p.kind = al.kind);

    INSERT INTO dbo.LoggerAlert (loggerId, kind, message, value, startedAt)
    SELECT p.loggerId, p.kind, p.message, p.value, @Now
    FROM #Problems p
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.LoggerAlert al
        WHERE al.loggerId = p.loggerId AND al.kind = p.kind AND al.resolvedAt IS NULL
    );

    COMMIT TRANSACTION;

    SELECT al.id AS alertId, o.id AS organizationId, o.name AS organization,
           l.name AS logger, al.kind, al.message, al.startedAt
    FROM dbo.LoggerAlert al
    INNER JOIN dbo.Logger l       ON l.id = al.loggerId
    INNER JOIN dbo.Organization o ON o.id = l.organizationId
    WHERE al.resolvedAt IS NULL AND al.emailedAt IS NULL
    ORDER BY al.startedAt;

    SELECT DISTINCT o.id AS organizationId, u.Email
    FROM dbo.LoggerAlert al
    INNER JOIN dbo.Logger l             ON l.id = al.loggerId
    INNER JOIN dbo.Organization o       ON o.id = l.organizationId
    INNER JOIN dbo.OrganizationMember m ON m.organizationId = o.id
    INNER JOIN dbo.AspNetUsers u        ON u.Id = m.userId
    WHERE al.resolvedAt IS NULL AND al.emailedAt IS NULL
      AND u.Email IS NOT NULL AND u.Email <> '';
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_MarkAlertEmailed
    @AlertId INT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.LoggerAlert SET emailedAt = SYSUTCDATETIME() WHERE id = @AlertId;
END
GO

-- ===== MQTT ingest =====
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

    INSERT INTO dbo.LoggerEvent (loggerId, kind, recordedAt, state)
    VALUES (@LoggerId, @Kind, @TakenAt, @State);

    SELECT CAST(SCOPE_IDENTITY() AS INT) AS id;
END
GO
