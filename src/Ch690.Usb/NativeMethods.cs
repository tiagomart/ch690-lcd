using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Ch690.Usb;

/// <summary>
/// The complete list of native functions this project may call. WinUsb_WritePipe is the only one that sends data;
/// control transfers, pipe resets and descriptor requests are left out on purpose.
/// </summary>
internal static partial class NativeMethods
{
    public const uint GenericRead = 0x80000000;
    public const uint GenericWrite = 0x40000000;
    public const uint OpenExisting = 3;
    public const uint FileFlagOverlapped = 0x40000000;
    public const uint PipeTransferTimeout = 3;

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_Interface_List_SizeW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int GetDeviceInterfaceListSize(out uint length, in Guid interfaceClass, string? deviceId, uint flags);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_Interface_ListW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int GetDeviceInterfaceList(
        in Guid interfaceClass, string? deviceId, [Out] char[] buffer, uint length, uint flags);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    public static partial SafeFileHandle CreateFile(
        string path, uint access, uint shareMode, nint securityAttributes, uint disposition, uint flags, nint template);

    [LibraryImport("winusb.dll", EntryPoint = "WinUsb_Initialize", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool Initialize(SafeFileHandle device, out WinUsbHandle handle);

    [LibraryImport("winusb.dll", EntryPoint = "WinUsb_Free")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool Free(nint handle);

    [LibraryImport("winusb.dll", EntryPoint = "WinUsb_QueryInterfaceSettings", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool QueryInterfaceSettings(
        WinUsbHandle handle, byte alternateSetting, out InterfaceDescriptor descriptor);

    [LibraryImport("winusb.dll", EntryPoint = "WinUsb_QueryPipe", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool QueryPipe(
        WinUsbHandle handle, byte alternateSetting, byte pipeIndex, out PipeInformation information);

    [LibraryImport("winusb.dll", EntryPoint = "WinUsb_SetPipePolicy", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetPipePolicy(
        WinUsbHandle handle, byte pipeId, uint policyType, uint valueLength, in uint value);

    [LibraryImport("winusb.dll", EntryPoint = "WinUsb_WritePipe", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool WritePipe(
        WinUsbHandle handle, byte pipeId, ReadOnlySpan<byte> buffer, uint length, out uint transferred, nint overlapped);

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct InterfaceDescriptor
    {
        public byte Length;
        public byte DescriptorType;
        public byte InterfaceNumber;
        public byte AlternateSetting;
        public byte EndpointCount;
        public byte InterfaceClass;
        public byte InterfaceSubClass;
        public byte InterfaceProtocol;
        public byte InterfaceString;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PipeInformation
    {
        public PipeType Type;
        public byte Id;
        public ushort MaximumPacketSize;
        public byte Interval;
    }

    public enum PipeType
    {
        Control,
        Isochronous,
        Bulk,
        Interrupt,
    }
}

internal sealed class WinUsbHandle() : SafeHandleZeroOrMinusOneIsInvalid(ownsHandle: true)
{
    protected override bool ReleaseHandle() => NativeMethods.Free(handle);
}
