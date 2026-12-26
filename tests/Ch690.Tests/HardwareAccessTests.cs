using System.Reflection;
using Ch690.App;
using Ch690.Audio;
using Ch690.Imaging;
using Ch690.Programs;
using Ch690.Protocol;
using Ch690.SensorReader;
using Ch690.Sensors;
using Ch690.Simulator;
using Ch690.Usb;
using Ch690.Video;
using Xunit;

namespace Ch690.Tests;

/// <summary>Only Ch690.Usb may reach the USB device, and only through the functions listed here.</summary>
public sealed class HardwareAccessTests
{
    private static readonly Assembly[] AssembliesWithoutNativeCode =
    [
        typeof(DisplayPacket).Assembly,
        typeof(JpegFrameEncoder).Assembly,
        typeof(VirtualDisplay).Assembly,
        typeof(Simulator.App.App).Assembly,
        typeof(DisplaySession).Assembly,
        typeof(SensorSnapshot).Assembly,
        typeof(SensorSelector).Assembly,
    ];

    private static readonly Assembly UsbAssembly = typeof(WinUsbDisplay).Assembly;

    [Fact]
    public void OtherProjectsDoNotCallNativeCode() =>
        Assert.Empty(AssembliesWithoutNativeCode.SelectMany(NativeFunctions));

    /// <summary>The generator of these calls adds functions that release memory; none of them opens a device.</summary>
    [Fact]
    public void TheVideoProjectOnlyUsesMediaFunctions() =>
        Assert.Equal(
            [
                "CloseHandle", "D3D11CreateDevice", "FreeLibrary", "MFCreateAttributes", "MFCreateDXGIDeviceManager",
                "MFCreateMediaType", "MFCreateSourceReaderFromURL", "MFStartup", "SysFreeString",
            ],
            NativeFunctions(typeof(VideoPicture).Assembly).Distinct().Order(StringComparer.Ordinal));

    /// <summary>Windows is only listened to, through its own objects; these functions only release what they use.</summary>
    [Fact]
    public void TheAudioProjectCallsNoOtherFunctions() =>
        Assert.Equal(
            ["CloseHandle", "SysFreeString"],
            NativeFunctions(typeof(VolumeMonitor).Assembly).Distinct().Order(StringComparer.Ordinal));

    /// <summary>Enough to know which programs are open, and nothing that could reach into them.</summary>
    [Fact]
    public void TheProgramsProjectOnlyReadsTheForegroundWindow() =>
        Assert.Equal(
            ["GetForegroundWindow", "GetWindowThreadProcessId"],
            NativeFunctions(typeof(OpenPrograms).Assembly).Distinct().Order(StringComparer.Ordinal));

    [Fact]
    public void OnlyTheAllowedNativeFunctionsAreUsed() =>
        Assert.Equal(
            [
                "CM_Get_Device_Interface_ListW", "CM_Get_Device_Interface_List_SizeW", "CreateFileW",
                "WinUsb_Free", "WinUsb_Initialize", "WinUsb_QueryInterfaceSettings", "WinUsb_QueryPipe",
                "WinUsb_SetPipePolicy", "WinUsb_WritePipe",
            ],
            NativeFunctions(UsbAssembly).Distinct().Order(StringComparer.Ordinal));

    [Fact]
    public void NoProjectReferencesAnUnexpectedLibrary()
    {
        string[] allowedPrefixes =
            ["System", "Microsoft.Win32.", "Ch690.", "LibreHardwareMonitorLib", "SkiaSharp",
             "PresentationCore", "PresentationFramework", "WindowsBase"];
        IEnumerable<string> unexpected = AssembliesWithoutNativeCode.Append(UsbAssembly)
            .SelectMany(assembly => assembly.GetReferencedAssemblies())
            .Select(reference => reference.Name!)
            .Where(name => !allowedPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)));

        Assert.Empty(unexpected);
    }

    [Fact]
    public void OnlyTheVirtualAndTheRealDisplayAreTransports()
    {
        IEnumerable<Type> transports = AssembliesWithoutNativeCode.Append(UsbAssembly)
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsClass && type.IsAssignableTo(typeof(IDisplayTransport)));

        Assert.Equal([typeof(VirtualDisplay), typeof(WinUsbDisplay)], transports);
    }

    [Fact]
    public void OnlyTheProgramReferencesTheUsbProject() =>
        Assert.Equal(
            [typeof(DisplaySession).Assembly],
            AssembliesWithoutNativeCode.Where(assembly =>
                assembly.GetReferencedAssemblies().Any(reference => reference.Name == UsbAssembly.GetName().Name)));

    /// <summary>Reads the metadata, which includes the calls the compiler generates inside other methods.</summary>
    private static IEnumerable<string> NativeFunctions(Assembly assembly)
    {
        using var stream = File.OpenRead(assembly.Location);
        using var file = new System.Reflection.PortableExecutable.PEReader(stream);
        var metadata = System.Reflection.Metadata.PEReaderExtensions.GetMetadataReader(file);
        return [.. metadata.MethodDefinitions
            .Select(metadata.GetMethodDefinition)
            .Where(method => method.Attributes.HasFlag(MethodAttributes.PinvokeImpl))
            .Select(method => metadata.GetString(method.GetImport().Name))];
    }
}
