using System.ComponentModel;
using System.Runtime.InteropServices;
using Ch690.Protocol;
using Microsoft.Win32.SafeHandles;

namespace Ch690.Usb;

/// <summary>
/// The real CH690 screen. Opening it sends nothing: the model and the endpoints are checked using information
/// Windows already has. WinUSB allows a single program at a time, so opening fails while the official one uses it.
/// </summary>
public sealed class WinUsbDisplay : IDisplayTransport, IDisposable
{
    private const int AccessDenied = 5;
    private const string HardwareId = "usb#vid_3633&pid_0030#";
    private static readonly Guid InterfaceClass = new("1D4B2365-4749-48EA-B38A-7C6FDDDD7E26");

    /// <summary>Same timeouts as the official software.</summary>
    private static readonly TimeSpan ImageTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(1);

    private readonly SafeFileHandle _device;
    private readonly WinUsbHandle _handle;

    private WinUsbDisplay(SafeFileHandle device, WinUsbHandle handle)
    {
        _device = device;
        _handle = handle;
    }

    /// <summary>Asks Windows whether the screen is connected, without opening it.</summary>
    public static bool IsConnected() => FindDevicePaths().Length > 0;

    /// <exception cref="DisplayInUseException">Another program is using the screen.</exception>
    /// <exception cref="IOException">The screen is missing or different from the documented model.</exception>
    public static WinUsbDisplay Open()
    {
        SafeFileHandle device = NativeMethods.CreateFile(
            FindDevicePath(), NativeMethods.GenericRead | NativeMethods.GenericWrite, shareMode: 0, 0,
            NativeMethods.OpenExisting, NativeMethods.FileFlagOverlapped, 0);
        if (device.IsInvalid)
        {
            IOException error = Marshal.GetLastPInvokeError() == AccessDenied
                ? new DisplayInUseException()
                : LastError("Could not open the display");
            device.Dispose();
            throw error;
        }

        if (!NativeMethods.Initialize(device, out WinUsbHandle handle))
        {
            IOException error = LastError("Could not start WinUSB");
            handle.Dispose();
            device.Dispose();
            throw error;
        }

        var display = new WinUsbDisplay(device, handle);
        try
        {
            display.VerifyEndpoints();
            display.SetTimeout(DisplayEndpoint.Image, ImageTimeout);
            display.SetTimeout(DisplayEndpoint.Command, CommandTimeout);
            return display;
        }
        catch
        {
            display.Dispose();
            throw;
        }
    }

    public void Send(DisplayPacket packet)
    {
        ReadOnlySpan<byte> data = packet.Data.Span;
        if (!NativeMethods.WritePipe(_handle, (byte)packet.Endpoint, data, (uint)data.Length, out uint transferred, 0))
            throw LastError($"Sending to endpoint 0x{(byte)packet.Endpoint:X2} failed");
        if (transferred != data.Length)
            throw new IOException($"The display accepted only {transferred} of {data.Length} bytes.");
    }

    public void Dispose()
    {
        _handle.Dispose();
        _device.Dispose();
    }

    private static string FindDevicePath()
    {
        string[] paths = FindDevicePaths();
        if (paths is not [string path])
            throw new IOException($"Expected exactly one display, found {paths.Length}.");
        if (!path.Contains(HardwareId, StringComparison.OrdinalIgnoreCase))
            throw new IOException($"Unexpected device: {path}");
        return path;
    }

    private static string[] FindDevicePaths()
    {
        ThrowIfFailed(NativeMethods.GetDeviceInterfaceListSize(out uint length, InterfaceClass, null, 0));
        var buffer = new char[length];
        ThrowIfFailed(NativeMethods.GetDeviceInterfaceList(InterfaceClass, null, buffer, length, 0));

        return new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);

        static void ThrowIfFailed(int result)
        {
            if (result != 0)
                throw new IOException($"Could not list the USB devices (code {result}).");
        }
    }

    /// <summary>The first bulk OUT endpoint must be the image one and the second the command one, and no others.</summary>
    private void VerifyEndpoints()
    {
        if (!NativeMethods.QueryInterfaceSettings(_handle, 0, out NativeMethods.InterfaceDescriptor descriptor))
            throw LastError("Could not read the display interface");

        var outputs = new List<byte>();
        for (byte index = 0; index < descriptor.EndpointCount; index++)
        {
            if (!NativeMethods.QueryPipe(_handle, 0, index, out NativeMethods.PipeInformation pipe))
                throw LastError("Could not read the display endpoints");

            bool isInput = (pipe.Id & 0x80) != 0;
            if (isInput)
                continue;
            if (pipe.Type != NativeMethods.PipeType.Bulk)
                throw new IOException($"Endpoint 0x{pipe.Id:X2} is {pipe.Type}, expected {NativeMethods.PipeType.Bulk}.");
            outputs.Add(pipe.Id);
        }

        if (outputs is not [(byte)DisplayEndpoint.Image, (byte)DisplayEndpoint.Command])
            throw new IOException($"Unexpected output endpoints: {Convert.ToHexString([.. outputs])}.");
    }

    private void SetTimeout(DisplayEndpoint endpoint, TimeSpan timeout)
    {
        uint milliseconds = (uint)timeout.TotalMilliseconds;
        if (!NativeMethods.SetPipePolicy(
            _handle, (byte)endpoint, NativeMethods.PipeTransferTimeout, sizeof(uint), milliseconds))
            throw LastError("Could not set the transfer timeout");
    }

    private static IOException LastError(string message)
    {
        var error = new Win32Exception(Marshal.GetLastPInvokeError());
        return new IOException($"{message}: {error.Message} (code {error.NativeErrorCode})", error);
    }
}
