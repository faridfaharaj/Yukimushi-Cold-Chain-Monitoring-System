using System.Data;
using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace Data;

public class LoggerRepository : ILoggerRepository
{
    private const string REGISTER_DEVICE_PROCEDURE = "dbo.usp_RegisterDevice";
    private const string UPDATE_DEVICE_STATE_PROCEDURE = "dbo.usp_UpdateState";
    private const string DELETE_DEVICE_PROCEDURE = "dbo.usp_DeleteDevice";

    private readonly DbConnectionFactory _connectionFactory;
    private readonly ILogger<LoggerRepository> _logger;

    public LoggerRepository(DbConnectionFactory connectionFactory, ILogger<LoggerRepository> logger)
    {
        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    public async Task<int> registerDevice(
        String organization,
        String name,
        String model,
        CancellationToken cancellationToken
    )
    {
        _logger.LogDebug(
            "Registering new device: Organization={organization}, Name={name}",
            organization,
            name
        );

        await using var connection = _connectionFactory.createConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(REGISTER_DEVICE_PROCEDURE, connection)
        {
            CommandType = CommandType.StoredProcedure,
        };

        command.Parameters.Add(
            new SqlParameter("@Organization", SqlDbType.NVarChar, 256) { Value = organization }
        );
        command.Parameters.Add(new SqlParameter("@Name", SqlDbType.NVarChar, 256) { Value = name });
        command.Parameters.Add(
            new SqlParameter("@Model", SqlDbType.NVarChar, 256)
            {
                Value = (object?)model ?? DBNull.Value,
            }
        );

        var result = await command.ExecuteScalarAsync(cancellationToken);
        int id = Convert.ToInt32(result);

        _logger.LogInformation(
            "Registered device: Id={id}, Organization={organization}, Name={name}, Model={model}",
            id,
            organization,
            name,
            model
        );

        return id;
    }

    public async Task<int> updateDeviceState(
        String organization,
        String name,
        int state,
        CancellationToken cancellationToken
    )
    {
        _logger.LogDebug(
            "Updating state of device: Organization={organization}, Name={name} to: {state}",
            organization,
            name,
            state
        );

        await using var connection = _connectionFactory.createConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(UPDATE_DEVICE_STATE_PROCEDURE, connection)
        {
            CommandType = CommandType.StoredProcedure,
        };

        command.Parameters.Add(
            new SqlParameter("@Organization", SqlDbType.NVarChar, 256) { Value = organization }
        );
        command.Parameters.Add(new SqlParameter("@Name", SqlDbType.NVarChar, 256) { Value = name });
        command.Parameters.Add(
            new SqlParameter("@State", SqlDbType.SmallInt) { Value = (short)state }
        );

        var result = await command.ExecuteScalarAsync(cancellationToken);
        int id = Convert.ToInt32(result);

        _logger.LogInformation(
            "Updated state of device {name} in {organization} to {state}: UpdateId={id}",
            name,
            organization,
            state,
            id
        );

        return id;
    }

    public async Task<bool> deleteAsync(int id, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Deleting device {Id}", id);
        var stopwatch = Stopwatch.StartNew();

        try
        {
            await using var connection = _connectionFactory.createConnection();
            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(DELETE_DEVICE_PROCEDURE, connection)
            {
                CommandType = CommandType.StoredProcedure,
            };

            command.Parameters.Add(new SqlParameter("@Id", SqlDbType.Int) { Value = id });

            var result = await command.ExecuteScalarAsync(cancellationToken);
            bool deleted = Convert.ToInt32(result) > 0;

            if (deleted)
            {
                _logger.LogInformation(
                    "Deleted device {DeviceId} in {ElapsedMs} ms",
                    id,
                    stopwatch.ElapsedMilliseconds
                );
            }
            else
            {
                _logger.LogWarning(
                    "Delete of device {DeviceId} affected 0 rows (not found) after {ElapsedMs} ms",
                    id,
                    stopwatch.ElapsedMilliseconds
                );
            }

            return deleted;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Delete of device {DeviceId} was cancelled", id);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to delete device {DeviceId} after {ElapsedMs} ms",
                id,
                stopwatch.ElapsedMilliseconds
            );
            throw;
        }
    }
}
