namespace Data;

public interface ILoggerRepository
{
    Task<int> registerDevice(
        String organization,
        String name,
        String model,
        CancellationToken cancellationToken
    );

    Task<int> updateDeviceState(
        String organization,
        String name,
        int state,
        CancellationToken cancellationToken
    );

    Task<bool> deleteAsync(int id, CancellationToken cancellationToken);
}
