namespace G15Backlight.Devices;

public enum HidResponsePolicy
{
    FeatureNonEcho,
    OutputInputAcknowledgement
}

public interface IHidSession : IDisposable
{
    HidResponsePolicy ResponsePolicy { get; }

    byte[] Exchange(byte[] protocolPayload);

    byte[] ExchangeStartupProfile(byte[] protocolPayload) =>
        throw new NotSupportedException("Startup profile writes require explicit transport support.");
}

public interface IHidGateway
{
    IReadOnlyList<HidEndpoint> Enumerate(int vendorId, int productId);

    IHidSession Open(HidEndpoint endpoint);
}
