using System.Diagnostics;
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
    private readonly Action<TimeSpan> _waitBetweenSendAndReceive;

    public HidReportSession(
        IHidReportTransport transport,
        HidResponsePolicy responsePolicy)
        : this(
            transport,
            responsePolicy,
            static delay => Thread.Sleep(delay))
    {
    }

    internal HidReportSession(
        IHidReportTransport transport,
        Action waitBetweenSendAndReceive)
        : this(transport, HidResponsePolicy.FeatureNonEcho, _ => waitBetweenSendAndReceive())
    {
    }

    internal HidReportSession(
        IHidReportTransport transport,
        HidResponsePolicy responsePolicy,
        Action<TimeSpan> waitBetweenSendAndReceive)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _waitBetweenSendAndReceive = waitBetweenSendAndReceive ??
            throw new ArgumentNullException(nameof(waitBetweenSendAndReceive));
        ResponsePolicy = responsePolicy;
    }

    public HidResponsePolicy ResponsePolicy { get; }

    public byte[] Exchange(byte[] protocolPayload) => ExchangeCore(protocolPayload, false);

    public byte[] ExchangeStartupProfile(byte[] protocolPayload) => ExchangeCore(protocolPayload, true);

    private byte[] ExchangeCore(byte[] protocolPayload, bool allowStartupProfile)
    {
        var request = HidFeatureReportCodec.Wrap(protocolPayload, allowStartupProfile);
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

        var completionTimer = Stopwatch.StartNew();
        var isFinishPlay = protocolPayload[1] == 0x21 && protocolPayload[3] is 2 or 3;
        var isOutputInputRuntimeControl =
            ResponsePolicy == HidResponsePolicy.OutputInputAcknowledgement &&
            protocolPayload[1] == 0x21;
        _waitBetweenSendAndReceive(isFinishPlay || isOutputInputRuntimeControl
            ? TimeSpan.FromSeconds(1)
            : TimeSpan.FromMilliseconds(60));

        for (var echoReads = 0; ; echoReads++)
        {
            var response = ReceiveResponse();
            if (ResponsePolicy != HidResponsePolicy.OutputInputAcknowledgement ||
                isOutputInputRuntimeControl ||
                !response.SequenceEqual(protocolPayload))
            {
                return response;
            }

            // Data commands echo while pending; runtime controls can keep echoing
            // after completion and use the fixed delay above instead.
            // Poll without resending, which could overwrite the pending buffer.
            var remaining = TimeSpan.FromSeconds(3) - completionTimer.Elapsed;
            if (remaining <= TimeSpan.Zero || echoReads >= 30)
            {
                throw new BacklightDeviceException(
                    DeviceErrorKind.ReceiveFailed,
                    "命令已发送，但控制器未在等待时间内确认完成；已停止后续操作，请勿连续重试。");
            }

            _waitBetweenSendAndReceive(remaining < TimeSpan.FromMilliseconds(100)
                ? remaining : TimeSpan.FromMilliseconds(100));
        }
    }

    private byte[] ReceiveResponse()
    {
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
