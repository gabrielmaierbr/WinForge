using System.Globalization;
using System.IO;

namespace WinForge.SetupCenter.Services;

/// <summary>
/// Uma linha por abertura em <c>%ProgramData%\WinForge\Logs\SetupCenter.log</c>: mostra se a tarefa de logon
/// (ou o atalho) chegou a abrir o programa. Nunca impede a abertura.
/// </summary>
public static class StartupLog
{
    public static string FilePath { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "WinForge", "Logs", "SetupCenter.log");

    public static void Write(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var line = string.Create(CultureInfo.InvariantCulture,
                $"{DateTimeOffset.Now:o} {message} (usuario {Environment.UserName}, versao {typeof(StartupLog).Assembly.GetName().Version}){Environment.NewLine}");
            File.AppendAllText(FilePath, line);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
