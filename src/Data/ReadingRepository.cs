using System.Data;
using System.Text.Json;
using Entities;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace Data;

public class ReadingRepository : IReadingRepository
{
    private const string CREATE_FLOAT_PROCEDURE = "dbo.usp_CreateFloatReading";
    private const string CREATE_GEOSPATIAL_PROCEDURE = "dbo.usp_CreateGeospatialReading";
    private const string CREATE_BOOLEAN_PROCEDURE = "dbo.usp_CreateBooleanReading";
    private const string GET_ORGANIZATIONS_PROCEDURE = "dbo.usp_GetUserOrganizations";
    private const string GET_LOGGERS_PROCEDURE = "dbo.usp_GetOrganizationLoggers";
    private const string GET_GROUPS_PROCEDURE = "dbo.usp_GetOrganizationGroups";
    private const string GET_DASHBOARD_PROCEDURE = "dbo.usp_GetReadingsForDashboard";

    private const string GET_EVENTS_PROCEDURE = "dbo.usp_GetEventsForDashboard";
    private const string GET_LOCATIONS_PROCEDURE = "dbo.usp_GetLocationsForDashboard";

    private const string GET_TILES_PROCEDURE = "dbo.usp_GetDeviceTiles";
    private const string GET_DETAILS_PROCEDURE = "dbo.usp_GetDeviceDetails";
    private const string UPDATE_SETTINGS_PROCEDURE = "dbo.usp_UpdateDeviceSettings";
    private const string EVALUATE_ALERTS_PROCEDURE = "dbo.usp_EvaluateAlerts";
    private const string MARK_EMAILED_PROCEDURE = "dbo.usp_MarkAlertEmailed";

    private const string GET_SERIES_PROCEDURE = "dbo.usp_GetSeries";
    private const string GET_KINDS_PROCEDURE = "dbo.usp_GetReadingKinds";
    private const string GET_GROUP_DEVICES_PROCEDURE = "dbo.usp_GetGroupsWithDevices";
    private const string CREATE_GROUP_PROCEDURE = "dbo.usp_CreateGroup";
    private const string DELETE_GROUP_PROCEDURE = "dbo.usp_DeleteGroup";
    private const string ADD_TO_GROUP_PROCEDURE = "dbo.usp_AddLoggerToGroup";
    private const string REMOVE_FROM_GROUP_PROCEDURE = "dbo.usp_RemoveLoggerFromGroup";
    private const string UPDATE_THRESHOLDS_PROCEDURE = "dbo.usp_UpdateDeviceThresholds";
    private const string RESOLVE_LOGGER_PROCEDURE = "dbo.usp_ResolveLogger";

    private const string SAVE_DEVICE_PROCEDURE = "dbo.usp_SaveDeviceSettings";
    private const string ADD_DEVICE_PROCEDURE = "dbo.usp_AddDevice";

    private readonly DbConnectionFactory _connectionFactory;
    private readonly ILogger<ReadingRepository> _logger;

    public ReadingRepository(
        DbConnectionFactory connectionFactory,
        ILogger<ReadingRepository> logger
    )
    {
        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    public async Task<int> createGeospatialAsync(
        GeospatialReading reading,
        CancellationToken cancellationToken
    )
    {
        _logger.LogDebug(
            "Creating geospatial reading: Device={Device}, Kind={Kind}, TakenAt={TakenAt}, Lat={Latitude}, Lon={Longitude}",
            reading.device,
            reading.kind,
            reading.timeStamp,
            reading.latitude,
            reading.longitude
        );

        await using var connection = _connectionFactory.createConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(CREATE_GEOSPATIAL_PROCEDURE, connection)
        {
            CommandType = CommandType.StoredProcedure,
        };

        command.Parameters.Add(
            new SqlParameter("@Device", SqlDbType.NVarChar) { Value = reading.device }
        );
        command.Parameters.Add(
            new SqlParameter("@TakenAt", SqlDbType.DateTime2) { Value = reading.timeStamp }
        );
        command.Parameters.Add(
            new SqlParameter("@Kind", SqlDbType.NVarChar) { Value = reading.kind }
        );
        command.Parameters.Add(
            new SqlParameter("@Longitude", SqlDbType.Decimal)
            {
                Precision = 9,
                Scale = 6,
                Value = (decimal)reading.longitude,
            }
        );
        command.Parameters.Add(
            new SqlParameter("@Latitude", SqlDbType.Decimal)
            {
                Precision = 9,
                Scale = 6,
                Value = (decimal)reading.latitude,
            }
        );

        var result = await command.ExecuteScalarAsync(cancellationToken);
        int id = Convert.ToInt32(result);

        _logger.LogInformation(
            "Created geospatial reading: Id={ReadingId}, Device={Device}, Kind={Kind}, TakenAt={TakenAt:o}, Latitude={Latitude}, Longitude={Longitude}",
            id,
            reading.device,
            reading.kind,
            reading.timeStamp,
            reading.latitude,
            reading.longitude
        );

        return id;
    }

    public async Task<int> createFloatAsync(
        FloatReading reading,
        CancellationToken cancellationToken
    )
    {
        _logger.LogDebug(
            "Creating float reading: Device={Device}, Kind={Kind}, TakenAt={TakenAt}, Value={Value}",
            reading.device,
            reading.kind,
            reading.timeStamp,
            reading.value
        );

        await using var connection = _connectionFactory.createConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(CREATE_FLOAT_PROCEDURE, connection)
        {
            CommandType = CommandType.StoredProcedure,
        };

        command.Parameters.Add(
            new SqlParameter("@Device", SqlDbType.NVarChar) { Value = reading.device }
        );
        command.Parameters.Add(
            new SqlParameter("@TakenAt", SqlDbType.DateTime2) { Value = reading.timeStamp }
        );
        command.Parameters.Add(
            new SqlParameter("@Kind", SqlDbType.NVarChar) { Value = reading.kind }
        );
        command.Parameters.Add(
            new SqlParameter("@Value", SqlDbType.Decimal)
            {
                Precision = 18,
                Scale = 4,
                Value = (decimal)reading.value,
            }
        );

        var result = await command.ExecuteScalarAsync(cancellationToken);
        int id = Convert.ToInt32(result);

        _logger.LogInformation(
            "Created float reading: Id={ReadingId}, Device={Device}, Kind={Kind}, TakenAt={TakenAt:o}, Value={Value}",
            id,
            reading.device,
            reading.kind,
            reading.timeStamp,
            reading.value
        );

        return id;
    }

    public async Task<int> createBooleanAsync(
        BooleanReading reading,
        CancellationToken cancellationToken
    )
    {
        _logger.LogDebug(
            "Creating boolean reading: Device={Device}, Kind={Kind}, TakenAt={TakenAt}, State={State}",
            reading.device,
            reading.kind,
            reading.timeStamp,
            reading.state
        );

        await using var connection = _connectionFactory.createConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(CREATE_BOOLEAN_PROCEDURE, connection)
        {
            CommandType = CommandType.StoredProcedure,
        };

        command.Parameters.Add(
            new SqlParameter("@Device", SqlDbType.NVarChar) { Value = reading.device }
        );
        command.Parameters.Add(
            new SqlParameter("@TakenAt", SqlDbType.DateTime2) { Value = reading.timeStamp }
        );
        command.Parameters.Add(
            new SqlParameter("@Kind", SqlDbType.NVarChar) { Value = reading.kind }
        );
        command.Parameters.Add(new SqlParameter("@State", SqlDbType.Bit) { Value = reading.state });

        var result = await command.ExecuteScalarAsync(cancellationToken);
        int id = Convert.ToInt32(result);

        _logger.LogInformation(
            "Created boolean reading: Id={ReadingId}, Device={Device}, Kind={Kind}, TakenAt={TakenAt:o}, State={State}",
            id,
            reading.device,
            reading.kind,
            reading.timeStamp,
            reading.state
        );

        return id;
    }

    public async Task<List<OrganizationInfo>> getOrganizationsAsync(
        string userId,
        CancellationToken cancellationToken
    )
    {
        await using var connection = _connectionFactory.createConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(GET_ORGANIZATIONS_PROCEDURE, connection)
        {
            CommandType = CommandType.StoredProcedure,
        };
        command.Parameters.Add(
            new SqlParameter("@UserId", SqlDbType.NVarChar, 450) { Value = userId }
        );

        var list = new List<OrganizationInfo>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            list.Add(
                new OrganizationInfo(
                    reader.GetInt32(0),
                    reader.GetString(1),
                    reader.GetBoolean(2),
                    reader.IsDBNull(3)
                        ? null
                        : DateTime.SpecifyKind(reader.GetDateTime(3), DateTimeKind.Utc)
                )
            );
        }

        return list;
    }

    public async Task<List<LoggerInfo>> getLoggersAsync(
        string userId,
        int organizationId,
        CancellationToken cancellationToken
    )
    {
        await using var connection = _connectionFactory.createConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(GET_LOGGERS_PROCEDURE, connection)
        {
            CommandType = CommandType.StoredProcedure,
        };
        command.Parameters.Add(
            new SqlParameter("@UserId", SqlDbType.NVarChar, 450) { Value = userId }
        );
        command.Parameters.Add(
            new SqlParameter("@OrganizationId", SqlDbType.Int) { Value = organizationId }
        );

        var list = new List<LoggerInfo>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            list.Add(
                new LoggerInfo(
                    reader.GetInt32(0),
                    reader.GetString(1),
                    reader.IsDBNull(2) ? null : reader.GetString(2)
                )
            );
        }

        return list;
    }

    public async Task<List<GroupInfo>> getGroupsAsync(
        string userId,
        int organizationId,
        CancellationToken cancellationToken
    )
    {
        await using var connection = _connectionFactory.createConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(GET_GROUPS_PROCEDURE, connection)
        {
            CommandType = CommandType.StoredProcedure,
        };
        command.Parameters.Add(
            new SqlParameter("@UserId", SqlDbType.NVarChar, 450) { Value = userId }
        );
        command.Parameters.Add(
            new SqlParameter("@OrganizationId", SqlDbType.Int) { Value = organizationId }
        );

        var list = new List<GroupInfo>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            list.Add(new GroupInfo(reader.GetInt32(0), reader.GetString(1)));
        }

        return list;
    }

    public async Task<List<DashboardPoint>> getDashboardAsync(
        string userId,
        int organizationId,
        DateTime from,
        DateTime to,
        int? loggerId,
        int? groupId,
        int bucketSeconds,
        CancellationToken cancellationToken
    )
    {
        _logger.LogInformation(
            "Dashboard query: Org={OrganizationId}, From={From}, To={To}, Logger={LoggerId}, Group={GroupId}, Bucket={Bucket}s",
            organizationId,
            from,
            to,
            loggerId,
            groupId,
            bucketSeconds
        );

        await using var connection = _connectionFactory.createConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(GET_DASHBOARD_PROCEDURE, connection)
        {
            CommandType = CommandType.StoredProcedure,
        };

        command.Parameters.Add(
            new SqlParameter("@UserId", SqlDbType.NVarChar, 450) { Value = userId }
        );
        command.Parameters.Add(
            new SqlParameter("@OrganizationId", SqlDbType.Int) { Value = organizationId }
        );
        command.Parameters.Add(new SqlParameter("@From", SqlDbType.DateTime2) { Value = from });
        command.Parameters.Add(new SqlParameter("@To", SqlDbType.DateTime2) { Value = to });
        command.Parameters.Add(
            new SqlParameter("@LoggerId", SqlDbType.Int)
            {
                Value = (object?)loggerId ?? DBNull.Value,
            }
        );
        command.Parameters.Add(
            new SqlParameter("@GroupId", SqlDbType.Int) { Value = (object?)groupId ?? DBNull.Value }
        );
        command.Parameters.Add(
            new SqlParameter("@BucketSeconds", SqlDbType.Int) { Value = bucketSeconds }
        );

        var points = new List<DashboardPoint>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            points.Add(
                new DashboardPoint(
                    reader.GetInt32(0),
                    DateTime.SpecifyKind(reader.GetDateTime(1), DateTimeKind.Utc),
                    reader.IsDBNull(2) ? null : reader.GetDecimal(2),
                    reader.IsDBNull(3) ? null : reader.GetDecimal(3),
                    reader.IsDBNull(4) ? null : reader.GetDecimal(4)
                )
            );
        }

        _logger.LogInformation("Dashboard query returned {Count} points", points.Count);
        return points;
    }

    public async Task<List<EventPoint>> getEventsAsync(
        string userId,
        int organizationId,
        DateTime from,
        DateTime to,
        int? loggerId,
        int? groupId,
        CancellationToken cancellationToken
    )
    {
        await using var connection = _connectionFactory.createConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(GET_EVENTS_PROCEDURE, connection)
        {
            CommandType = CommandType.StoredProcedure,
        };

        command.Parameters.Add(
            new SqlParameter("@UserId", SqlDbType.NVarChar, 450) { Value = userId }
        );
        command.Parameters.Add(
            new SqlParameter("@OrganizationId", SqlDbType.Int) { Value = organizationId }
        );
        command.Parameters.Add(new SqlParameter("@From", SqlDbType.DateTime2) { Value = from });
        command.Parameters.Add(new SqlParameter("@To", SqlDbType.DateTime2) { Value = to });
        command.Parameters.Add(
            new SqlParameter("@LoggerId", SqlDbType.Int)
            {
                Value = (object?)loggerId ?? DBNull.Value,
            }
        );
        command.Parameters.Add(
            new SqlParameter("@GroupId", SqlDbType.Int) { Value = (object?)groupId ?? DBNull.Value }
        );

        var list = new List<EventPoint>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            list.Add(
                new EventPoint(
                    reader.GetInt32(0),
                    DateTime.SpecifyKind(reader.GetDateTime(1), DateTimeKind.Utc),
                    reader.GetString(2),
                    reader.GetBoolean(3)
                )
            );
        }

        return list;
    }

    public async Task<List<LocationPoint>> getLocationsAsync(
        string userId,
        int organizationId,
        DateTime from,
        DateTime to,
        int? loggerId,
        int? groupId,
        int bucketSeconds,
        CancellationToken cancellationToken
    )
    {
        await using var connection = _connectionFactory.createConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(GET_LOCATIONS_PROCEDURE, connection)
        {
            CommandType = CommandType.StoredProcedure,
        };

        command.Parameters.Add(
            new SqlParameter("@UserId", SqlDbType.NVarChar, 450) { Value = userId }
        );
        command.Parameters.Add(
            new SqlParameter("@OrganizationId", SqlDbType.Int) { Value = organizationId }
        );
        command.Parameters.Add(new SqlParameter("@From", SqlDbType.DateTime2) { Value = from });
        command.Parameters.Add(new SqlParameter("@To", SqlDbType.DateTime2) { Value = to });
        command.Parameters.Add(
            new SqlParameter("@LoggerId", SqlDbType.Int)
            {
                Value = (object?)loggerId ?? DBNull.Value,
            }
        );
        command.Parameters.Add(
            new SqlParameter("@GroupId", SqlDbType.Int) { Value = (object?)groupId ?? DBNull.Value }
        );
        command.Parameters.Add(
            new SqlParameter("@BucketSeconds", SqlDbType.Int) { Value = bucketSeconds }
        );

        var list = new List<LocationPoint>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            list.Add(
                new LocationPoint(
                    reader.GetInt32(0),
                    DateTime.SpecifyKind(reader.GetDateTime(1), DateTimeKind.Utc),
                    reader.GetDecimal(2),
                    reader.GetDecimal(3)
                )
            );
        }

        return list;
    }

    private Reading mapReading(SqlDataReader reader)
    {
        Reading reading;
        string type;

        if (hasValue(reader, "Value"))
        {
            type = "float";
            reading = mapFloatReading(reader);
        }
        else if (hasValue(reader, "State"))
        {
            type = "boolean";
            reading = mapBooleanReading(reader);
        }
        else if (hasValue(reader, "Longitude"))
        {
            type = "geospatial";
            reading = mapGeospatialReading(reader);
        }
        else
        {
            type = "trigger";
            reading = mapTriggerReading(reader);
        }

        reading.device = reader.GetString(reader.GetOrdinal("Device"));

        _logger.LogTrace("Mapped row as {ReadingType} reading {ReadingId}", type, reading.id);
        return reading;
    }

    private static bool hasValue(SqlDataReader reader, string column)
    {
        return !reader.IsDBNull(reader.GetOrdinal(column));
    }

    private static Reading mapBooleanReading(SqlDataReader reader)
    {
        return new BooleanReading
        {
            id = reader.GetInt32(reader.GetOrdinal("Id")),
            device = reader.GetString(reader.GetOrdinal("Device")),
            kind = reader.GetString(reader.GetOrdinal("Kind")),
            timeStamp = reader.GetDateTime(reader.GetOrdinal("TimeStamp")),
            state = reader.GetBoolean(reader.GetOrdinal("State")),
        };
    }

    private static Reading mapTriggerReading(SqlDataReader reader)
    {
        return new TriggerReading
        {
            id = reader.GetInt32(reader.GetOrdinal("Id")),
            device = reader.GetString(reader.GetOrdinal("Device")),
            kind = reader.GetString(reader.GetOrdinal("Kind")),
            timeStamp = reader.GetDateTime(reader.GetOrdinal("TimeStamp")),
        };
    }

    private static Reading mapFloatReading(SqlDataReader reader)
    {
        return new FloatReading
        {
            id = reader.GetInt32(reader.GetOrdinal("Id")),
            device = reader.GetString(reader.GetOrdinal("Device")),
            kind = reader.GetString(reader.GetOrdinal("Kind")),
            timeStamp = reader.GetDateTime(reader.GetOrdinal("TimeStamp")),
            value = reader.GetFloat(reader.GetOrdinal("Value")),
        };
    }

    private static Reading mapGeospatialReading(SqlDataReader reader)
    {
        return new GeospatialReading
        {
            id = reader.GetInt32(reader.GetOrdinal("Id")),
            device = reader.GetString(reader.GetOrdinal("Device")),
            kind = reader.GetString(reader.GetOrdinal("Kind")),
            timeStamp = reader.GetDateTime(reader.GetOrdinal("TimeStamp")),
            longitude = reader.GetDouble(reader.GetOrdinal("Longitude")),
            latitude = reader.GetFloat(reader.GetOrdinal("Latitude")),
        };
    }

    private static DateTime utc(SqlDataReader reader, int i) =>
        DateTime.SpecifyKind(reader.GetDateTime(i), DateTimeKind.Utc);

    private static DateTime? utcOrNull(SqlDataReader reader, int i) =>
        reader.IsDBNull(i) ? null : utc(reader, i);

    private static decimal? decOrNull(SqlDataReader reader, int i) =>
        reader.IsDBNull(i) ? null : reader.GetDecimal(i);

    private static void addMembership(SqlCommand command, string userId, int organizationId)
    {
        command.Parameters.Add(
            new SqlParameter("@UserId", SqlDbType.NVarChar, 450) { Value = userId }
        );
        command.Parameters.Add(
            new SqlParameter("@OrganizationId", SqlDbType.Int) { Value = organizationId }
        );
    }

    public async Task<List<DeviceTile>> getDeviceTilesAsync(
        string userId,
        int organizationId,
        CancellationToken cancellationToken
    )
    {
        await using var connection = _connectionFactory.createConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(GET_TILES_PROCEDURE, connection)
        {
            CommandType = CommandType.StoredProcedure,
        };
        addMembership(command, userId, organizationId);

        var tiles = new List<DeviceTile>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            tiles.Add(
                new DeviceTile
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    Model = reader.IsDBNull(2) ? null : reader.GetString(2),
                    IsOnline = reader.GetBoolean(3),
                    LastAliveAt = utcOrNull(reader, 4),
                    LastTemperatureC = decOrNull(reader, 5),
                    LastTemperatureAt = utcOrNull(reader, 6),
                }
            );
        }

        await reader.NextResultAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            int loggerId = reader.GetInt32(0);
            var tile = tiles.Find(t => t.Id == loggerId);
            tile?.Alerts.Add(
                new AlertInfo(
                    reader.GetInt32(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    utc(reader, 4),
                    null
                )
            );
        }

        return tiles;
    }

    public async Task<DeviceDetails?> getDeviceDetailsAsync(
        string userId,
        int organizationId,
        int loggerId,
        CancellationToken cancellationToken
    )
    {
        await using var connection = _connectionFactory.createConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(GET_DETAILS_PROCEDURE, connection)
        {
            CommandType = CommandType.StoredProcedure,
        };
        addMembership(command, userId, organizationId);
        command.Parameters.Add(new SqlParameter("@LoggerId", SqlDbType.Int) { Value = loggerId });

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var details = new DeviceDetails
        {
            Id = reader.GetInt32(0),
            Name = reader.GetString(1),
            Model = reader.IsDBNull(2) ? null : reader.GetString(2),
            IsOnline = reader.GetBoolean(3),
            LastAliveAt = utcOrNull(reader, 4),
            LastTemperatureC = decOrNull(reader, 5),
            LastTemperatureAt = utcOrNull(reader, 6),
            LastHumidityPercent = decOrNull(reader, 7),
            LastHumidityAt = utcOrNull(reader, 8),
            LastLightLux = decOrNull(reader, 9),
            LastLightAt = utcOrNull(reader, 10),
        };

        await reader.NextResultAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            details.Groups.Add(
                new GroupMembership(reader.GetInt32(0), reader.GetString(1), reader.GetBoolean(2))
            );
        }

        await reader.NextResultAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            details.Thresholds.Add(
                new ThresholdInfo(reader.GetString(0), decOrNull(reader, 1), decOrNull(reader, 2))
            );
        }

        await reader.NextResultAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            details.Alerts.Add(
                new AlertInfo(
                    reader.GetInt32(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    utc(reader, 3),
                    utcOrNull(reader, 4)
                )
            );
        }

        return details;
    }

    public async Task updateDeviceSettingsAsync(
        string userId,
        int organizationId,
        int loggerId,
        DeviceSettings settings,
        CancellationToken cancellationToken
    )
    {
        string groupsJson = JsonSerializer.Serialize(settings.GroupIds ?? new List<int>());
        string thresholdsJson = JsonSerializer.Serialize(
            (settings.Thresholds ?? new List<ThresholdInfo>()).Select(t => new
            {
                kind = t.Kind,
                min = t.Min,
                max = t.Max,
            })
        );

        await using var connection = _connectionFactory.createConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(UPDATE_SETTINGS_PROCEDURE, connection)
        {
            CommandType = CommandType.StoredProcedure,
        };
        addMembership(command, userId, organizationId);
        command.Parameters.Add(new SqlParameter("@LoggerId", SqlDbType.Int) { Value = loggerId });
        command.Parameters.Add(
            new SqlParameter("@GroupsJson", SqlDbType.NVarChar, -1) { Value = groupsJson }
        );
        command.Parameters.Add(
            new SqlParameter("@ThresholdsJson", SqlDbType.NVarChar, -1) { Value = thresholdsJson }
        );

        await command.ExecuteNonQueryAsync(cancellationToken);
        _logger.LogInformation(
            "Updated settings of device {LoggerId} in organization {OrganizationId}",
            loggerId,
            organizationId
        );
    }

    public async Task<List<PendingAlert>> evaluateAlertsAsync(CancellationToken cancellationToken)
    {
        await using var connection = _connectionFactory.createConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(EVALUATE_ALERTS_PROCEDURE, connection)
        {
            CommandType = CommandType.StoredProcedure,
        };

        var alerts = new List<PendingAlert>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            alerts.Add(
                new PendingAlert(
                    reader.GetInt32(0),
                    reader.GetInt32(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetString(5),
                    utc(reader, 6),
                    new List<string>()
                )
            );
        }

        await reader.NextResultAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            int organizationId = reader.GetInt32(0);
            string email = reader.GetString(1);
            foreach (var alert in alerts.Where(a => a.OrganizationId == organizationId))
            {
                alert.Recipients.Add(email);
            }
        }

        return alerts;
    }

    public async Task markAlertEmailedAsync(int alertId, CancellationToken cancellationToken)
    {
        await using var connection = _connectionFactory.createConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(MARK_EMAILED_PROCEDURE, connection)
        {
            CommandType = CommandType.StoredProcedure,
        };
        command.Parameters.Add(new SqlParameter("@AlertId", SqlDbType.Int) { Value = alertId });

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<T> run<T>(
        string procedure,
        Action<SqlParameterCollection> bind,
        Func<SqlDataReader, CancellationToken, Task<T>> read,
        CancellationToken cancellationToken
    )
    {
        await using var connection = _connectionFactory.createConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(procedure, connection)
        {
            CommandType = CommandType.StoredProcedure,
        };
        bind(command.Parameters);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await read(reader, cancellationToken);
    }

    private static async Task<int> nothing(
        SqlDataReader reader,
        CancellationToken cancellationToken
    )
    {
        while (await reader.NextResultAsync(cancellationToken)) { }
        return 0;
    }

    private static void member(SqlParameterCollection p, string userId, int organizationId)
    {
        p.Add(new SqlParameter("@UserId", SqlDbType.NVarChar, 450) { Value = userId });
        p.Add(new SqlParameter("@OrganizationId", SqlDbType.Int) { Value = organizationId });
    }

    public Task<SeriesResult> getSeriesAsync(
        string userId,
        int organizationId,
        string kind,
        DateTime from,
        DateTime to,
        int? loggerId,
        int? groupId,
        int bucketSeconds,
        CancellationToken cancellationToken
    ) =>
        run(
            GET_SERIES_PROCEDURE,
            p =>
            {
                member(p, userId, organizationId);
                p.Add(new SqlParameter("@Kind", SqlDbType.NVarChar, 64) { Value = kind });
                p.Add(new SqlParameter("@From", SqlDbType.DateTime2) { Value = from });
                p.Add(new SqlParameter("@To", SqlDbType.DateTime2) { Value = to });
                p.Add(
                    new SqlParameter("@LoggerId", SqlDbType.Int)
                    {
                        Value = (object?)loggerId ?? DBNull.Value,
                    }
                );
                p.Add(
                    new SqlParameter("@GroupId", SqlDbType.Int)
                    {
                        Value = (object?)groupId ?? DBNull.Value,
                    }
                );
                p.Add(new SqlParameter("@BucketSeconds", SqlDbType.Int) { Value = bucketSeconds });
            },
            async (reader, token) =>
            {
                var points = new List<double[]>();
                while (await reader.ReadAsync(token))
                {
                    long ms = new DateTimeOffset(
                        DateTime.SpecifyKind(reader.GetDateTime(0), DateTimeKind.Utc)
                    ).ToUnixTimeMilliseconds();
                    points.Add(new double[] { ms, reader.GetDouble(1) });
                }
                return new SeriesResult(bucketSeconds, points);
            },
            cancellationToken
        );

    public Task<List<string>> getKindsAsync(
        string userId,
        int organizationId,
        CancellationToken cancellationToken
    ) =>
        run(
            GET_KINDS_PROCEDURE,
            p => member(p, userId, organizationId),
            async (reader, token) =>
            {
                var list = new List<string>();
                while (await reader.ReadAsync(token))
                {
                    list.Add(reader.GetString(0));
                }
                return list;
            },
            cancellationToken
        );

    public Task<List<GroupWithDevices>> getGroupsWithDevicesAsync(
        string userId,
        int organizationId,
        CancellationToken cancellationToken
    ) =>
        run(
            GET_GROUP_DEVICES_PROCEDURE,
            p => member(p, userId, organizationId),
            async (reader, token) =>
            {
                var groups = new List<GroupWithDevices>();
                while (await reader.ReadAsync(token))
                {
                    groups.Add(
                        new GroupWithDevices(
                            reader.GetInt32(0),
                            reader.GetString(1),
                            new List<int>()
                        )
                    );
                }

                await reader.NextResultAsync(token);
                while (await reader.ReadAsync(token))
                {
                    int groupId = reader.GetInt32(0);
                    groups.Find(g => g.Id == groupId)?.LoggerIds.Add(reader.GetInt32(1));
                }
                return groups;
            },
            cancellationToken
        );

    public Task<GroupInfo> createGroupAsync(
        string userId,
        int organizationId,
        string name,
        CancellationToken cancellationToken
    ) =>
        run(
            CREATE_GROUP_PROCEDURE,
            p =>
            {
                member(p, userId, organizationId);
                p.Add(new SqlParameter("@Name", SqlDbType.NVarChar, 256) { Value = name });
            },
            async (reader, token) =>
            {
                await reader.ReadAsync(token);
                return new GroupInfo(reader.GetInt32(0), reader.GetString(1));
            },
            cancellationToken
        );

    public Task deleteGroupAsync(
        string userId,
        int organizationId,
        int groupId,
        CancellationToken cancellationToken
    ) =>
        run(
            DELETE_GROUP_PROCEDURE,
            p =>
            {
                member(p, userId, organizationId);
                p.Add(new SqlParameter("@GroupId", SqlDbType.Int) { Value = groupId });
            },
            nothing,
            cancellationToken
        );

    public Task addLoggerToGroupAsync(
        string userId,
        int organizationId,
        int groupId,
        int loggerId,
        CancellationToken cancellationToken
    ) =>
        run(
            ADD_TO_GROUP_PROCEDURE,
            p =>
            {
                member(p, userId, organizationId);
                p.Add(new SqlParameter("@GroupId", SqlDbType.Int) { Value = groupId });
                p.Add(new SqlParameter("@LoggerId", SqlDbType.Int) { Value = loggerId });
            },
            nothing,
            cancellationToken
        );

    public Task removeLoggerFromGroupAsync(
        string userId,
        int organizationId,
        int groupId,
        int loggerId,
        CancellationToken cancellationToken
    ) =>
        run(
            REMOVE_FROM_GROUP_PROCEDURE,
            p =>
            {
                member(p, userId, organizationId);
                p.Add(new SqlParameter("@GroupId", SqlDbType.Int) { Value = groupId });
                p.Add(new SqlParameter("@LoggerId", SqlDbType.Int) { Value = loggerId });
            },
            nothing,
            cancellationToken
        );

    public Task updateThresholdsAsync(
        string userId,
        int organizationId,
        int loggerId,
        List<ThresholdInfo> thresholds,
        CancellationToken cancellationToken
    )
    {
        string json = JsonSerializer.Serialize(
            (thresholds ?? new List<ThresholdInfo>()).Select(t => new
            {
                kind = t.Kind,
                min = t.Min,
                max = t.Max,
            })
        );

        return run(
            UPDATE_THRESHOLDS_PROCEDURE,
            p =>
            {
                member(p, userId, organizationId);
                p.Add(new SqlParameter("@LoggerId", SqlDbType.Int) { Value = loggerId });
                p.Add(new SqlParameter("@ThresholdsJson", SqlDbType.NVarChar, -1) { Value = json });
            },
            nothing,
            cancellationToken
        );
    }

    public Task<LoggerRef?> resolveLoggerAsync(string name, CancellationToken cancellationToken) =>
        run<LoggerRef?>(
            RESOLVE_LOGGER_PROCEDURE,
            p => p.Add(new SqlParameter("@Name", SqlDbType.NVarChar, 256) { Value = name }),
            async (reader, token) =>
            {
                if (!await reader.ReadAsync(token))
                {
                    return null;
                }

                var logger = new LoggerRef(reader.GetInt32(0), reader.GetInt32(1), new List<int>());

                await reader.NextResultAsync(token);
                while (await reader.ReadAsync(token))
                {
                    if (reader.GetInt32(0) == logger.Id)
                    {
                        logger.GroupIds.Add(reader.GetInt32(1));
                    }
                }
                return logger;
            },
            cancellationToken
        );

    public Task saveDeviceSettingsAsync(
        string userId,
        int organizationId,
        int loggerId,
        DeviceSave save,
        CancellationToken cancellationToken
    )
    {
        string groups = JsonSerializer.Serialize(save.GroupIds ?? new List<int>());
        string created = JsonSerializer.Serialize(
            (save.NewGroups ?? new List<NewGroup>()).Select(g => new
            {
                name = g.Name,
                join = g.Join,
            })
        );
        string deleted = JsonSerializer.Serialize(save.DeleteGroupIds ?? new List<int>());
        string thresholds = JsonSerializer.Serialize(
            (save.Thresholds ?? new List<ThresholdInfo>()).Select(t => new
            {
                kind = t.Kind,
                min = t.Min,
                max = t.Max,
            })
        );

        return run(
            SAVE_DEVICE_PROCEDURE,
            p =>
            {
                member(p, userId, organizationId);
                p.Add(new SqlParameter("@LoggerId", SqlDbType.Int) { Value = loggerId });
                p.Add(new SqlParameter("@GroupsJson", SqlDbType.NVarChar, -1) { Value = groups });
                p.Add(
                    new SqlParameter("@NewGroupsJson", SqlDbType.NVarChar, -1) { Value = created }
                );
                p.Add(
                    new SqlParameter("@DeleteGroupsJson", SqlDbType.NVarChar, -1)
                    {
                        Value = deleted,
                    }
                );
                p.Add(
                    new SqlParameter("@ThresholdsJson", SqlDbType.NVarChar, -1)
                    {
                        Value = thresholds,
                    }
                );
            },
            nothing,
            cancellationToken
        );
    }

    public Task<int> addDeviceAsync(
        string userId,
        int organizationId,
        string name,
        string? model,
        CancellationToken cancellationToken
    ) =>
        run(
            ADD_DEVICE_PROCEDURE,
            p =>
            {
                member(p, userId, organizationId);
                p.Add(new SqlParameter("@Name", SqlDbType.NVarChar, 256) { Value = name });
                p.Add(
                    new SqlParameter("@Model", SqlDbType.NVarChar, 256)
                    {
                        Value = (object?)model ?? DBNull.Value,
                    }
                );
            },
            async (reader, token) =>
            {
                await reader.ReadAsync(token);
                return reader.GetInt32(0);
            },
            cancellationToken
        );
}
