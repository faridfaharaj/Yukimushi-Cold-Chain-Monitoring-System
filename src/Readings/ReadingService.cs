using Data;
using Entities;

namespace Readings;

public class ReadingService : IReadingService
{
    private readonly IReadingRepository _repository;

    public ReadingService(IReadingRepository repository)
    {
        _repository = repository;
    }

    public async Task<int> createGeospatialAsync(
        GeospatialReading reading,
        CancellationToken cancellationToken
    )
    {
        return await _repository.createGeospatialAsync(reading, cancellationToken);
    }

    public async Task<int> getRangeAsync(
        GeospatialReading reading,
        CancellationToken cancellationToken
    )
    {
        return await _repository.createGeospatialAsync(reading, cancellationToken);
    }

    public async Task<int> createFloatAsync(
        FloatReading reading,
        CancellationToken cancellationToken
    )
    {
        if (float.IsNaN(reading.value) || float.IsInfinity(reading.value))
        {
            return 0;
        }
        return await _repository.createFloatAsync(reading, cancellationToken);
    }

    public async Task<int> createBooleanAsync(
        BooleanReading reading,
        CancellationToken cancellationToken
    )
    {
        return await _repository.createBooleanAsync(reading, cancellationToken);
    }

    public Task<List<OrganizationInfo>> getOrganizationsAsync(
        string userId,
        CancellationToken cancellationToken
    ) => _repository.getOrganizationsAsync(userId, cancellationToken);

    public Task<List<LoggerInfo>> getLoggersAsync(
        string userId,
        int organizationId,
        CancellationToken cancellationToken
    ) => _repository.getLoggersAsync(userId, organizationId, cancellationToken);

    public Task<List<GroupInfo>> getGroupsAsync(
        string userId,
        int organizationId,
        CancellationToken cancellationToken
    ) => _repository.getGroupsAsync(userId, organizationId, cancellationToken);

    public Task<List<DashboardPoint>> getDashboardAsync(
        string userId,
        int organizationId,
        DateTime from,
        DateTime to,
        int? loggerId,
        int? groupId,
        int bucketSeconds,
        CancellationToken cancellationToken
    ) =>
        _repository.getDashboardAsync(
            userId,
            organizationId,
            from,
            to,
            loggerId,
            groupId,
            bucketSeconds,
            cancellationToken
        );

    public Task<List<EventPoint>> getEventsAsync(
        string userId,
        int organizationId,
        DateTime from,
        DateTime to,
        int? loggerId,
        int? groupId,
        CancellationToken cancellationToken
    ) =>
        _repository.getEventsAsync(
            userId,
            organizationId,
            from,
            to,
            loggerId,
            groupId,
            cancellationToken
        );

    public Task<List<LocationPoint>> getLocationsAsync(
        string userId,
        int organizationId,
        DateTime from,
        DateTime to,
        int? loggerId,
        int? groupId,
        int bucketSeconds,
        CancellationToken cancellationToken
    ) =>
        _repository.getLocationsAsync(
            userId,
            organizationId,
            from,
            to,
            loggerId,
            groupId,
            bucketSeconds,
            cancellationToken
        );

    public Task<List<DeviceTile>> getDeviceTilesAsync(
        string userId,
        int organizationId,
        CancellationToken cancellationToken
    ) => _repository.getDeviceTilesAsync(userId, organizationId, cancellationToken);

    public Task<DeviceDetails?> getDeviceDetailsAsync(
        string userId,
        int organizationId,
        int loggerId,
        CancellationToken cancellationToken
    ) => _repository.getDeviceDetailsAsync(userId, organizationId, loggerId, cancellationToken);

    public Task updateDeviceSettingsAsync(
        string userId,
        int organizationId,
        int loggerId,
        DeviceSettings settings,
        CancellationToken cancellationToken
    ) =>
        _repository.updateDeviceSettingsAsync(
            userId,
            organizationId,
            loggerId,
            settings,
            cancellationToken
        );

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
        _repository.getSeriesAsync(
            userId,
            organizationId,
            kind,
            from,
            to,
            loggerId,
            groupId,
            bucketSeconds,
            cancellationToken
        );

    public Task<List<string>> getKindsAsync(
        string userId,
        int organizationId,
        CancellationToken cancellationToken
    ) => _repository.getKindsAsync(userId, organizationId, cancellationToken);

    public Task<List<GroupWithDevices>> getGroupsWithDevicesAsync(
        string userId,
        int organizationId,
        CancellationToken cancellationToken
    ) => _repository.getGroupsWithDevicesAsync(userId, organizationId, cancellationToken);

    public Task saveDeviceSettingsAsync(
        string userId,
        int organizationId,
        int loggerId,
        DeviceSave save,
        CancellationToken cancellationToken
    ) =>
        _repository.saveDeviceSettingsAsync(
            userId,
            organizationId,
            loggerId,
            save,
            cancellationToken
        );

    public Task<int> addDeviceAsync(
        string userId,
        int organizationId,
        string name,
        string? model,
        CancellationToken cancellationToken
    ) => _repository.addDeviceAsync(userId, organizationId, name, model, cancellationToken);
}
