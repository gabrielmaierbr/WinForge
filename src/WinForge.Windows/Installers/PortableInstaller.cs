using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace WinForge.Windows.Installers;

/// <summary>
/// Programa portátil (ex.: Gaming Services Repair Tool): copia a pasta do pacote para
/// <c>%ProgramFiles%\WinForge Tools\&lt;nome&gt;</c> e cria o atalho na Área de Trabalho pública (fácil de achar e de apagar;
/// o Menu Iniciar fica como o usuário preferir). Nada é executado.
/// </summary>
public static partial class PortableInstaller
{
    public const string ToolsFolder = "WinForge Tools";

    /// <summary>Nome exibido sem a versão do pacote ("Gaming Services Repair Tool 1.2" → "Gaming Services Repair Tool").</summary>
    public static string DisplayName(string packageName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageName);
        var name = TrailingVersion().Replace(packageName.Trim(), string.Empty).Trim();
        var invalid = Path.GetInvalidFileNameChars();
        name = new string([.. name.Select(c => invalid.Contains(c) ? '-' : c)]).Trim(' ', '.');
        return name.Length == 0 ? "Programa" : name;
    }

    public static int Install(string mainFile, string packageName, string programFiles, string shortcutFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mainFile);
        var name = DisplayName(packageName);
        var source = Path.GetDirectoryName(Path.GetFullPath(mainFile))!;
        var target = Path.Combine(programFiles, ToolsFolder, name);
        Directory.CreateDirectory(target);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var destination = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination, overwrite: true);
            File.SetAttributes(destination, FileAttributes.Normal);
        }

        var exe = Path.Combine(target, Path.GetFileName(mainFile));
        Directory.CreateDirectory(shortcutFolder);
        CreateShortcut(Path.Combine(shortcutFolder, name + ".lnk"), exe, target);
        return 0;
    }

    /// <summary>Atalho .lnk pelo WScript.Shell (COM do próprio Windows).</summary>
    private static void CreateShortcut(string lnkPath, string targetPath, string workingDirectory)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("WScript.Shell indisponível para criar o atalho.");
        var shell = Activator.CreateInstance(shellType)!;
        object? link = null;
        try
        {
            link = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, [lnkPath], CultureInfo.InvariantCulture)!;
            var linkType = link.GetType();
            linkType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, [targetPath], CultureInfo.InvariantCulture);
            linkType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, [workingDirectory], CultureInfo.InvariantCulture);
            linkType.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null, CultureInfo.InvariantCulture);
        }
        finally
        {
            if (link is not null)
            {
                Marshal.FinalReleaseComObject(link);
            }

            Marshal.FinalReleaseComObject(shell);
        }
    }

    [GeneratedRegex(@"\s+v?\d+(?:[.\-]\d+)*\S*$", RegexOptions.CultureInvariant)]
    private static partial Regex TrailingVersion();
}
