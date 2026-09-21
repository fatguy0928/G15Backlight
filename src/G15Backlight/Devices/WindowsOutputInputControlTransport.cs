using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace G15Backlight.Devices;

internal sealed class WindowsOutputInputControlTransport : IHidReportTransport
{
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint ShareRead = 0x00000001;
    private const uint ShareWrite = 0x00000002;
    private const uint OpenExisting = 3;

    private readonly SafeFileHandle _handle;

    private WindowsOutputInputControlTransport(SafeFileHandle handle)
    {
        _handle = handle;
    }

    public static WindowsOutputInputControlTransport Open(string devicePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(devicePath);
        var handle = CreateFile(
            devicePath,
            GenericRead | GenericWrite,
            ShareRead | ShareWrite,
            IntPtr.Zero,
            OpenExisting,
            0,
            IntPtr.Zero);
        if (!handle.IsInvalid)
        {
            return new WindowsOutputInputControlTransport(handle);
        }

        var error = Marshal.GetLastWin32Error();
        handle.Dispose();
        var innerException = new Win32Exception(error);
        if (error == 5)
        {
            throw new UnauthorizedAccessException(
                "Access to the HID controller was denied.",
                innerException);
        }

        throw new IOException("Opening the HID controller failed.", innerException);
    }

    public void Send(byte[] report)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (HidDSetOutputReport(_handle, report, report.Length))
        {
            return;
        }

        var error = Marshal.GetLastWin32Error();
        throw new IOException("SetOutputReport failed.", new Win32Exception(error));
    }

    public void Receive(byte[] report)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (HidDGetInputReport(_handle, report, report.Length))
        {
            return;
        }

        var error = Marshal.GetLastWin32Error();
        throw new IOException("GetInputReport failed.", new Win32Exception(error));
    }

    public void Dispose() => _handle.Dispose();

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        IntPtr securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile);

    [DllImport("hid.dll", EntryPoint = "HidD_SetOutputReport", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool HidDSetOutputReport(
        SafeFileHandle handle,
        byte[] reportBuffer,
        int reportBufferLength);

    [DllImport("hid.dll", EntryPoint = "HidD_GetInputReport", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool HidDGetInputReport(
        SafeFileHandle handle,
        byte[] reportBuffer,
        int reportBufferLength);
}
