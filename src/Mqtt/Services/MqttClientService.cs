using System.Buffers;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Mqtt.Configuration;
using Mqtt.Contracts;
using Mqtt.Interfaces;
using MQTTnet;
using MQTTnet.Protocol;

namespace Mqtt.Services;

public sealed class MqttClientService : IMqttClientService, IHostedService, IAsyncDisposable
{
    private readonly IMqttClient _client;
    private readonly string _topic = "yukimushi/+/+/#";
    private readonly MqttClientOptions _options;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<MqttClientService> _logger;
    private readonly CancellationTokenSource _shutdown = new();
    private bool _manualDisconnect;

    public MqttClientService(
        IOptions<MqttOptions> options,
        IServiceScopeFactory scopeFactory,
        ILogger<MqttClientService> logger
    )
    {
        var o = options.Value;

        _options = BuildOptions(o);

        _scopeFactory = scopeFactory;
        _logger = logger;
        _client = new MqttClientFactory().CreateMqttClient();

        _client.ApplicationMessageReceivedAsync += OnMessageReceivedAsync;
        _client.ConnectedAsync += OnConnectedAsync;
        _client.DisconnectedAsync += _ => ReconnectLoopAsync();
    }

    public bool IsConnected => _client.IsConnected;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await ConnectAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Initial MQTT connect failed, retrying in background");
            _ = ReconnectLoopAsync();
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) =>
        DisconnectAsync(cancellationToken);

    private async Task OnMessageReceivedAsync(MqttApplicationMessageReceivedEventArgs e)
    {
        var m = e.ApplicationMessage;
        var message = new MqttMessage(
            m.Topic,
            m.Payload.ToArray(),
            (int)m.QualityOfServiceLevel,
            m.Retain,
            DateTimeOffset.UtcNow
        );

        try
        {
            var parts = m.Topic.TrimEnd('/').Split('/');
            if (parts.Length < 3)
            {
                _logger.LogWarning("No handler for topic {Topic}", m.Topic);
                return;
            }

            await using var scope = _scopeFactory.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetKeyedService<IMqttMessageHandler>(parts[2]);

            if (handler is null)
            {
                _logger.LogWarning("No handler for topic {Topic}", m.Topic);
                return;
            }

            await handler.HandleAsync(message, _shutdown.Token);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Handler failed for topic {Topic}", m.Topic);
        }
    }

    private async Task OnConnectedAsync(MqttClientConnectedEventArgs _)
    {
        try
        {
            await _client.SubscribeAsync(_topic, MqttQualityOfServiceLevel.AtLeastOnce);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Subscribe failed for {Topic}", _topic);
        }
    }

    private int _reconnecting;

    private async Task ReconnectLoopAsync()
    {
        if (Interlocked.Exchange(ref _reconnecting, 1) == 1)
            return;

        try
        {
            while (!_manualDisconnect && !_shutdown.IsCancellationRequested && !_client.IsConnected)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), _shutdown.Token);
                    await _client.ConnectAsync(_options, _shutdown.Token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Reconnect failed, retrying");
                }
            }
        }
        finally
        {
            Interlocked.Exchange(ref _reconnecting, 0);
        }
    }

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        _manualDisconnect = false;
        if (_client.IsConnected)
            return;
        await _client.ConnectAsync(_options, cancellationToken);
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        _manualDisconnect = true;
        if (!_client.IsConnected)
            return;
        await _client.DisconnectAsync(cancellationToken: cancellationToken);
    }

    public async Task SubscribeAsync(
        string topic,
        int qualityOfService = 0,
        CancellationToken cancellationToken = default
    )
    {
        if (_client.IsConnected)
            await _client.SubscribeAsync(
                topic,
                (MqttQualityOfServiceLevel)qualityOfService,
                cancellationToken
            );
    }

    public async Task UnsubscribeAsync(string topic, CancellationToken cancellationToken = default)
    {
        if (_client.IsConnected)
            await _client.UnsubscribeAsync(topic, cancellationToken);
    }

    public Task PublishAsync(
        string topic,
        byte[] payload,
        int qualityOfService = 0,
        bool retain = false,
        CancellationToken cancellationToken = default
    )
    {
        var msg = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(payload)
            .WithQualityOfServiceLevel((MqttQualityOfServiceLevel)qualityOfService)
            .WithRetainFlag(retain)
            .Build();

        return _client.PublishAsync(msg, cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        _manualDisconnect = true;
        _shutdown.Cancel();
        if (_client.IsConnected)
            await _client.DisconnectAsync();
        _client.Dispose();
        _shutdown.Dispose();
    }

    private static MqttClientOptions BuildOptions(MqttOptions o)
    {
        var caPath = Resolve(o.CaCertPath, nameof(o.CaCertPath));
        var certPath = Resolve(o.ClientCertPath, nameof(o.ClientCertPath));
        var keyPath = Resolve(o.ClientKeyPath, nameof(o.ClientKeyPath));

        var ca = X509CertificateLoader.LoadCertificateFromFile(caPath);

        using var pem = X509Certificate2.CreateFromPemFile(certPath, keyPath);
        var clientCert = X509CertificateLoader.LoadPkcs12(pem.Export(X509ContentType.Pfx), null);

        return new MqttClientOptionsBuilder()
            .WithTcpServer(o.Host, o.Port)
            .WithClientId(o.ClientId)
            .WithTlsOptions(t =>
                t.UseTls()
                    .WithClientCertificates(new[] { clientCert })
                    .WithCertificateValidationHandler(ctx =>
                    {
                        if (
                            (ctx.SslPolicyErrors & SslPolicyErrors.RemoteCertificateNameMismatch)
                            != 0
                        )
                            return false;

                        using var chain = new X509Chain();
                        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
                        chain.ChainPolicy.CustomTrustStore.Add(ca);
                        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
                        chain.ChainPolicy.ApplicationPolicy.Add(
                            new System.Security.Cryptography.Oid("1.3.6.1.5.5.7.3.1")
                        );
                        return chain.Build(new X509Certificate2(ctx.Certificate));
                    })
            )
            .Build();
    }

    private static string Resolve(string? path, string name)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new InvalidOperationException($"Mqtt:{name} is not set");
        return Path.GetFullPath(path, AppContext.BaseDirectory);
    }
}
