namespace G15Backlight.Devices;

public interface IHidSession : IDisposable
{
    bool ExpectsEchoResponse { get; }

    byte[] Exchange(byte[] protocolPayload);
}

public interface IHidGateway
{
    IReadOnlyList<HidEndpoint> Enumerate(int vendorId, int productId);

    IHidSession Open(HidEndpoint endpoint);
}
