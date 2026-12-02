using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Data;
using Entities;
using Microsoft.Data.SqlClient;

namespace Api.Live;

public class ReadingHub : IReadingNotifier
{
    private const int NOT_A_MEMBER = 50010;

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<ReadingHub> _logger;
    private readonly ConcurrentDictionary<Guid, Subscriber> _subscribers = new();
    private readonly ConcurrentDictionary<string, (LoggerRef? Ref, DateTime Expires)> _cache =
        new();

    public ReadingHub(IServiceScopeFactory scopes, ILogger<ReadingHub> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    private sealed class Subscriber
    {
        private readonly SemaphoreSlim _lock = new(1, 1);

        public Guid Id { get; } = Guid.NewGuid();
        public WebSocket Socket { get; }
        public int OrganizationId { get; }

        public Subscriber(WebSocket socket, int organizationId)
        {
            Socket = socket;
            OrganizationId = organizationId;
        }

        public async Task sendAsync(byte[] data, CancellationToken cancellationToken)
        {
            if (Socket.State != WebSocketState.Open)
            {
                return;
            }

            await _lock.WaitAsync(cancellationToken);
            try
            {
                await Socket.SendAsync(data, WebSocketMessageType.Text, true, cancellationToken);
            }
            catch (Exception)
            {
                // a dead socket is cleaned up by its receive loop
            }
            finally
            {
                _lock.Release();
            }
        }
    }

    public async Task handleSocket(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        if (context.User.Identity?.IsAuthenticated != true)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        if (!int.TryParse(context.Request.Query["organizationId"], out int organizationId))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        string userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        try
        {
            using var scope = _scopes.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<IReadingRepository>();

            await repository.getLoggersAsync(userId, organizationId, context.RequestAborted);
        }
        catch (SqlException ex) when (ex.Number == NOT_A_MEMBER)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        var subscriber = new Subscriber(socket, organizationId);
        _subscribers[subscriber.Id] = subscriber;

        try
        {
            var buffer = new byte[256];
            while (socket.State == WebSocketState.Open)
            {
                var result = await socket.ReceiveAsync(buffer, context.RequestAborted);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    break;
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException) { }
        finally
        {
            _subscribers.TryRemove(subscriber.Id, out _);
            try
            {
                if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                {
                    await socket.CloseAsync(
                        WebSocketCloseStatus.NormalClosure,
                        "bye",
                        CancellationToken.None
                    );
                }
            }
            catch (Exception) { }
        }
    }

    public async Task publishAsync(
        ReadingNotification notification,
        CancellationToken cancellationToken
    )
    {
        if (_subscribers.IsEmpty)
        {
            return;
        }

        var logger = await resolve(notification.Device, cancellationToken);
        if (logger is null)
        {
            return;
        }

        var targets = _subscribers
            .Values.Where(s => s.OrganizationId == logger.OrganizationId)
            .ToList();
        if (targets.Count == 0)
        {
            return;
        }

        byte[] payload = Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(
                new
                {
                    loggerId = logger.Id,
                    groupIds = logger.GroupIds,
                    kind = notification.Kind,
                    type = notification.Type,
                    at = new DateTimeOffset(
                        DateTime.SpecifyKind(notification.At, DateTimeKind.Utc)
                    ).ToUnixTimeMilliseconds(),
                }
            )
        );

        foreach (var target in targets)
        {
            await target.sendAsync(payload, cancellationToken);
        }
    }

    private async Task<LoggerRef?> resolve(string device, CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(device, out var cached) && cached.Expires > DateTime.UtcNow)
        {
            return cached.Ref;
        }

        try
        {
            using var scope = _scopes.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<IReadingRepository>();
            var logger = await repository.resolveLoggerAsync(device, cancellationToken);

            _cache[device] = (logger, DateTime.UtcNow.AddSeconds(logger is null ? 10 : 60));
            return logger;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Could not resolve device {Device} for live updates", device);
            return null;
        }
    }
}
