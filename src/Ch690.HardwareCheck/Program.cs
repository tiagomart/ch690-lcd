using System.Diagnostics;
using Ch690.HardwareCheck;
using Ch690.Protocol;
using Ch690.Simulator;
using Ch690.Usb;

// Authorized checks on the real display. Only "continuo" and "propria" send anything.
const string officialProcess = "DeepCool";
const int officialFrameNumber = 3200;
TimeSpan duration = TimeSpan.FromSeconds(30);

try
{
    switch (args)
    {
        case ["conferir"]:
            using (OpenDisplay())
                Console.WriteLine("Nada foi enviado.");
            return 0;
        case ["previa", string path]:
            File.WriteAllBytes(path, TestCard.Create().Data.Span);
            return 0;
        case ["continuo", string capture]:
            await StreamAsync(OfficialFrame.Load(capture, officialFrameNumber));
            return 0;
        case ["propria"]:
            await StreamAsync(EncodedFrame.Create(TestCard.Create()));
            return 0;
        default:
            Console.Error.WriteLine("Uso: conferir | previa <imagem.jpg> | continuo <captura.pcap> | propria");
            return 2;
    }
}
catch (Exception exception) when (exception is IOException or InvalidDataException or InvalidOperationException
    or ProtocolViolationException)
{
    Console.Error.WriteLine($"Interrompido: {exception.Message}");
    return 1;
}

static WinUsbDisplay OpenDisplay()
{
    if (Process.GetProcessesByName(officialProcess).Length > 0)
        throw new InvalidOperationException("Feche o software da DeepCool antes de continuar.");

    WinUsbDisplay display = WinUsbDisplay.Open();
    Console.WriteLine("Tela conferida: modelo 3633:0030, endpoints 02 e 04.");
    return display;
}

async Task StreamAsync(EncodedFrame frame)
{
    var simulated = new DisplayClient(new VirtualDisplay(TimeProvider.System));
    simulated.Initialize();
    simulated.Show(frame);
    Console.WriteLine($"Quadro aceito pelo simulador ({frame.Packets.Count} pacotes).");

    using WinUsbDisplay display = OpenDisplay();
    using var stop = new CancellationTokenSource(duration);
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true; // The loop stops between frames, never in the middle of one.
        stop.Cancel();
    };

    var client = new DisplayClient(display);
    client.Initialize();
    var streamer = new FrameStreamer(client, TimeProvider.System) { CurrentFrame = frame };
    try
    {
        await streamer.RunAsync(stop.Token);
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine("Envio encerrado sem erros.");
    }
}
