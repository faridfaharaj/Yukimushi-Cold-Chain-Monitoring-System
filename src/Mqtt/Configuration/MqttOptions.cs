namespace Mqtt.Configuration;

public class MqttOptions
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1883;
    public string ClientId { get; set; } = "yukimushi-ccms-app";

    public string? Username { get; set; }
    public string? Password { get; set; }

    public string? CaCertPath { get; set; } = "certs/ca.crt";
    public string? ClientCertPath { get; set; } = "certs/dotnet.crt";
    public string? ClientKeyPath { get; set; } = "certs/dotnet.key";

    public bool UseTls { get; set; }

    public string? TopicReadings { get; set; } = "yukimushi/+/+/+/+";
}
