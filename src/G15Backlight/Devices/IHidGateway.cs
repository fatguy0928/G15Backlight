namespace G15Backlight.Devices;

public enum HidResponsePolicy
{
    FeatureNonEcho,
    OutputInputEchoOrMatchingCommand
}

public interface IHidSession : IDisposable
{
    HidResponsePolicy ResponsePolicy { get; }

    byte[] Exchange(byte[] protocolPayload);
}

public interface IHidGateway
{
    IReadOnlyList<HidEndpoint> Enumerate(int vendorId, int productId);

    IHidSession Open(HidEndpoint endpoint);
}
