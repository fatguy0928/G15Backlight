using G15Backlight.Protocol;
using HidSharp;

namespace G15Backlight.Devices;

internal enum HidReportTransportKind
{
    Feature,
    OutputInputControl
}

internal static class HidReportTransportSelector
{
    public static HidReportTransportKind Select(HidEndpoint endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        if (endpoint.MaxFeatureReportLength == HidFeatureReportCodec.FeatureReportLength)
        {
            return HidReportTransportKind.Feature;
        }

        if (endpoint.MaxFeatureReportLength == 0 &&
            endpoint.MaxInputReportLength == HidFeatureReportCodec.FeatureReportLength &&
            endpoint.MaxOutputReportLength == HidFeatureReportCodec.FeatureReportLength)
        {
            return HidReportTransportKind.OutputInputControl;
        }

        throw new ArgumentException("The endpoint report layout is not supported.", nameof(endpoint));
    }
}

internal interface IHidReportTransport : IDisposable
{
    void Send(byte[] report);

    void Receive(byte[] report);
}

internal sealed class HidReportSession : IHidSession
{
    private readonly IHidReportTransport _transport;
    private readonly Action _waitBetweenSendAndReceive;

    public HidReportSession(
        IHidReportTransport transport,
        HidResponsePolicy responsePolicy)
        : this(
            transport,
            responsePolicy,
            static () => Thread.Sleep(TimeSpan.FromMilliseconds(60)))
    {
    }

    internal HidReportSession(
        IHidReportTransport transport,
        Action waitBetweenSendAndReceive)
        : this(transport, HidResponsePolicy.FeatureNonEcho, waitBetweenSendAndReceive)
    {
    }

    internal HidReportSession(
        IHidReportTransport transport,
        HidResponsePolicy responsePolicy,
        Action waitBetweenSendAndReceive)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _waitBetweenSendAndReceive = waitBetweenSendAndReceive ??
            throw new ArgumentNullException(nameof(waitBetweenSendAndReceive));
        ResponsePolicy = responsePolicy;
    }

    public HidResponsePolicy ResponsePolicy { get; }

    public byte[] Exchange(byte[] protocolPayload)
    {
        var request = HidFeatureReportCodec.Wrap(protocolPayload);
        try
        {
            _transport.Send(request);
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new BacklightDeviceException(
                DeviceErrorKind.AccessDenied,
                "当前用户无权向键盘灯控制器发送命令。",
                exception);
        }
        catch (IOException exception)
        {
            throw new BacklightDeviceException(
                DeviceErrorKind.SendFailed,
                "向键盘灯控制器发送命令失败。",
                exception);
        }

        _waitBetweenSendAndReceive();

        var response = new byte[HidFeatureReportCodec.FeatureReportLength];
        response[0] = 0x00;
        try
        {
            _transport.Receive(response);
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new BacklightDeviceException(
                DeviceErrorKind.AccessDenied,
                "命令可能已经发送，但当前用户无权读取键盘灯控制器响应。",
                exception);
        }
        catch (IOException exception)
        {
            throw new BacklightDeviceException(
                DeviceErrorKind.ReceiveFailed,
                "命令可能已经发送，但读取键盘灯控制器响应失败。请勿连续重试。",
                exception);
        }

        try
        {
            return HidFeatureReportCodec.Unwrap(response);
        }
        catch (ArgumentException exception)
        {
            throw new BacklightDeviceException(
                DeviceErrorKind.InvalidResponse,
                "键盘灯控制器返回了无效响应。",
                exception);
        }
    }

    public void Dispose() => _transport.Dispose();
}

internal sealed class HidSharpFeatureReportTransport : IHidReportTransport
{
    private readonly HidStream _stream;

    public HidSharpFeatureReportTransport(HidStream stream)
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
    }

    public void Send(byte[] report) => _stream.SetFeature(report);

    public void Receive(byte[] report) => _stream.GetFeature(report);

    public void Dispose() => _stream.Dispose();
}
