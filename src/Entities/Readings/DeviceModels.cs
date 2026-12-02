namespace Entities;

public record AlertInfo(int Id, string Kind, string Message, DateTime StartedAt, DateTime? ResolvedAt);

public record GroupMembership(int Id, string Name, bool IsMember);

public record ThresholdInfo(string Kind, decimal? Min, decimal? Max);

public record DeviceSettings(List<int> GroupIds, List<ThresholdInfo> Thresholds);
public record ThresholdSettings(List<ThresholdInfo> Thresholds);
public record CreateGroupRequest(string Name);

public record NewGroup(string Name, bool Join);

public record DeviceSave(
    List<int> GroupIds,
    List<NewGroup> NewGroups,
    List<int> DeleteGroupIds,
    List<ThresholdInfo> Thresholds
);

public record AddDeviceRequest(string Name, string? Model);

public record SeriesResult(int BucketSeconds, List<double[]> Points);

public record GroupWithDevices(int Id, string Name, List<int> LoggerIds);

public record LoggerRef(int Id, int OrganizationId, List<int> GroupIds);

public class DeviceTile
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Model { get; set; }
    public bool IsOnline { get; set; }
    public DateTime? LastAliveAt { get; set; }
    public decimal? LastTemperatureC { get; set; }
    public DateTime? LastTemperatureAt { get; set; }
    public List<AlertInfo> Alerts { get; set; } = new();
}

public class DeviceDetails
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Model { get; set; }
    public bool IsOnline { get; set; }
    public DateTime? LastAliveAt { get; set; }
    public decimal? LastTemperatureC { get; set; }
    public DateTime? LastTemperatureAt { get; set; }
    public decimal? LastHumidityPercent { get; set; }
    public DateTime? LastHumidityAt { get; set; }
    public decimal? LastLightLux { get; set; }
    public DateTime? LastLightAt { get; set; }
    public List<GroupMembership> Groups { get; set; } = new();
    public List<ThresholdInfo> Thresholds { get; set; } = new();
    public List<AlertInfo> Alerts { get; set; } = new();
}

public record PendingAlert(
    int AlertId,
    int OrganizationId,
    string Organization,
    string Logger,
    string Kind,
    string Message,
    DateTime StartedAt,
    List<string> Recipients
);
