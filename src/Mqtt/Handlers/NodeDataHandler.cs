using System.Buffers.Binary;
using Data;
using Entities;
using Google.Protobuf;
using Mqtt.Contracts;
using Mqtt.Interfaces;

namespace Mqtt.Handlers;

public sealed class NodeDataHandler : IMqttMessageHandler
{
    private readonly IReadingRepository _repository;

    public NodeDataHandler(IReadingRepository repository) => _repository = repository;

    public async Task HandleAsync(MqttMessage message, CancellationToken ct)
    {
        var device = message.Topic.TrimEnd('/').Split('/')[3];

        ulong timestamp = 0;
        string name = "";
        uint datatype = 0;
        float floatValue = 0;
        bool boolValue = false;
        ByteString bytesValue = ByteString.Empty;

        // outer message: 1 = timestamp, 2 = metric, 3 = seq
        var input = new CodedInputStream(message.Payload);
        uint tag;
        while ((tag = input.ReadTag()) != 0)
        {
            switch (WireFormat.GetTagFieldNumber(tag))
            {
                case 1:
                    timestamp = input.ReadUInt64();
                    break;
                case 2:
                    // metric: 1 = name, 4 = datatype, 12 = float, 14 = bool, 16 = bytes
                    var metric = new CodedInputStream(input.ReadBytes().ToByteArray());
                    uint mt;
                    while ((mt = metric.ReadTag()) != 0)
                    {
                        switch (WireFormat.GetTagFieldNumber(mt))
                        {
                            case 1:
                                name = metric.ReadString();
                                break;
                            case 4:
                                datatype = metric.ReadUInt32();
                                break;
                            case 12:
                                floatValue = metric.ReadFloat();
                                break;
                            case 14:
                                boolValue = metric.ReadBool();
                                break;
                            case 16:
                                bytesValue = metric.ReadBytes();
                                break;
                            default:
                                metric.SkipLastField();
                                break;
                        }
                    }
                    break;
                default:
                    input.SkipLastField(); // seq and anything unknown
                    break;
            }
        }

        Reading reading;

        switch (datatype)
        {
            case 9:
                if (!float.IsFinite(floatValue))
                    return;
                
                reading = new FloatReading
                {
                    device = device,
                    kind = name,
                    value = floatValue,
                };
                break;
            case 11:
                reading = new BooleanReading
                {
                    device = device,
                    kind = name,
                    state = boolValue,
                };
                break;
            case 17:
                var bytes = bytesValue.Span;
                reading = new GeospatialReading
                {
                    device = device,
                    kind = name,
                    latitude = BinaryPrimitives.ReadDoubleLittleEndian(bytes[..8]),
                    longitude = BinaryPrimitives.ReadDoubleLittleEndian(bytes[8..16]),
                };
                break;
            default:
                return;
        }

        reading.timeStamp = DateTimeOffset.FromUnixTimeMilliseconds((long)timestamp).UtcDateTime;

        switch (reading)
        {
            case FloatReading r:
                await _repository.createFloatAsync(r, ct);
                break;
            case BooleanReading r:
                await _repository.createBooleanAsync(r, ct);
                break;
            case GeospatialReading r:
                await _repository.createGeospatialAsync(r, ct);
                break;
        }
    }
}
