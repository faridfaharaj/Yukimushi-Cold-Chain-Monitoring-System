using Mqtt.Contracts;

public interface ITopicHandler
{
    Task HandleAsync(MqttMessage message, CancellationToken ct);

}
