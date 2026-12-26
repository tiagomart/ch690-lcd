using System.IO;
using Ch690.Usb;

namespace Ch690.App;

internal static class Messages
{
    public const string DisplayInUse =
        "A tela está em uso por outro programa. Feche-o e clique em Reconectar.";

    public const string OfficialSoftwareOpen =
        "O software da DeepCool está aberto e não pode usar a tela junto com este programa. Feche-o também na bandeja, ao lado do relógio. A tela volta sozinha uns 15 segundos depois.";

    public static string Describe(DisplaySession session) => session.Status switch
    {
        DisplayStatus.OfficialSoftwareOpen => "Esperando o software da DeepCool ser fechado…",
        DisplayStatus.WaitingForLogo => "Esperando 15 segundos, para não enviar nada durante a logo da tela…",
        DisplayStatus.WaitingForDisplay => "Procurando a tela…",
        DisplayStatus.Showing => "Exibindo na tela",
        DisplayStatus.Failed when session.Error is DisplayInUseException => DisplayInUse,
        DisplayStatus.Failed => $"O envio foi interrompido por segurança. Detalhe: {session.Error?.Message}",
        _ => "Envio parado",
    };

    public static string Describe(SensorClient sensors) => sensors.Status switch
    {
        SensorStatus.Starting => "Iniciando os sensores…",
        SensorStatus.Unavailable => "O serviço dos sensores não respondeu. Instale o programa de novo para repará-lo.",
        SensorStatus.Reading when sensors.Latest is { HasDriver: false } =>
            "Instale o PawnIO (pawnio.eu) para ver temperatura, frequência e consumo da CPU.",
        _ => "",
    };

    public static string DescribeFileError(Exception exception) => exception switch
    {
        InvalidDataException => "O Windows não conseguiu abrir este arquivo. Tente uma imagem, um GIF ou um vídeo MP4.",
        FileNotFoundException or DirectoryNotFoundException => "O arquivo de uma imagem não foi encontrado. Escolha outra.",
        _ => $"Não foi possível usar um arquivo. Detalhe: {exception.Message}",
    };
}
