namespace Entities;

public record OrganizationInfo(int Id, string Name, bool IsOwner, DateTime? PlanExpirationDate);

public record LoggerInfo(int Id, string Name, string? Model);

public record GroupInfo(int Id, string Name);

public record DashboardPoint(
    int LoggerId,
    DateTime At,
    decimal? TemperatureC,
    decimal? HumidityPercent,
    decimal? LightLux
);

public record EventPoint(int LoggerId, DateTime At, string Kind, bool State);

public record LocationPoint(int LoggerId, DateTime At, decimal Latitude, decimal Longitude);
