using Entities;

namespace Data;

public interface IReadingRepository
{
    Task<int> createGeospatialAsync(GeospatialReading reading, CancellationToken cancellationToken);
    Task<int> createFloatAsync(FloatReading reading, CancellationToken cancellationToken);
    Task<int> createBooleanAsync(BooleanReading reading, CancellationToken cancellationToken);
    Task<List<OrganizationInfo>> getOrganizationsAsync(
        string userId,
        CancellationToken cancellationToken
    );
    Task<List<LoggerInfo>> getLoggersAsync(
        string userId,
        int organizationId,
        CancellationToken cancellationToken
    );
    Task<List<GroupInfo>> getGroupsAsync(
        string userId,
        int organizationId,
        CancellationToken cancellationToken
    );
    Task<List<DashboardPoint>> getDashboardAsync(
        string userId,
        int organizationId,
        DateTime from,
        DateTime to,
        int? loggerId,
        int? groupId,
        int bucketSeconds,
        CancellationToken cancellationToken
    );
    Task<List<EventPoint>> getEventsAsync(
        string userId,
        int organizationId,
        DateTime from,
        DateTime to,
        int? loggerId,
        int? groupId,
        CancellationToken cancellationToken
    );
    Task<List<LocationPoint>> getLocationsAsync(
        string userId,
        int organizationId,
        DateTime from,
        DateTime to,
        int? loggerId,
        int? groupId,
        int bucketSeconds,
        CancellationToken cancellationToken
    );

    Task<List<DeviceTile>> getDeviceTilesAsync(
        string userId,
        int organizationId,
        CancellationToken cancellationToken
    );
    Task<DeviceDetails?> getDeviceDetailsAsync(
        string userId,
        int organizationId,
        int loggerId,
        CancellationToken cancellationToken
    );
    Task updateDeviceSettingsAsync(
        string userId,
        int organizationId,
        int loggerId,
        DeviceSettings settings,
        CancellationToken cancellationToken
    );
    Task<List<PendingAlert>> evaluateAlertsAsync(CancellationToken cancellationToken);
    Task markAlertEmailedAsync(int alertId, CancellationToken cancellationToken);

    Task<SeriesResult> getSeriesAsync(
        string userId,
        int organizationId,
        string kind,
        DateTime from,
        DateTime to,
        int? loggerId,
        int? groupId,
        int bucketSeconds,
        CancellationToken cancellationToken
    );
    Task<List<string>> getKindsAsync(
        string userId,
        int organizationId,
        CancellationToken cancellationToken
    );
    Task<List<GroupWithDevices>> getGroupsWithDevicesAsync(
        string userId,
        int organizationId,
        CancellationToken cancellationToken
    );
    Task<GroupInfo> createGroupAsync(
        string userId,
        int organizationId,
        string name,
        CancellationToken cancellationToken
    );
    Task deleteGroupAsync(
        string userId,
        int organizationId,
        int groupId,
        CancellationToken cancellationToken
    );
    Task addLoggerToGroupAsync(
        string userId,
        int organizationId,
        int groupId,
        int loggerId,
        CancellationToken cancellationToken
    );
    Task removeLoggerFromGroupAsync(
        string userId,
        int organizationId,
        int groupId,
        int loggerId,
        CancellationToken cancellationToken
    );
    Task updateThresholdsAsync(
        string userId,
        int organizationId,
        int loggerId,
        List<ThresholdInfo> thresholds,
        CancellationToken cancellationToken
    );
    Task<LoggerRef?> resolveLoggerAsync(string name, CancellationToken cancellationToken);

    Task saveDeviceSettingsAsync(
        string userId,
        int organizationId,
        int loggerId,
        DeviceSave save,
        CancellationToken cancellationToken
    );
    Task<int> addDeviceAsync(
        string userId,
        int organizationId,
        string name,
        string? model,
        CancellationToken cancellationToken
    );
}
