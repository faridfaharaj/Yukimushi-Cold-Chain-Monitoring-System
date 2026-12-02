namespace Entities;

public record ReadingNotification(string Device, string Kind, string Type, DateTime At);

public interface IReadingNotifier
{
    Task publishAsync(ReadingNotification notification, CancellationToken cancellationToken);
}
