using Microsoft.Win32;

namespace WinForge.Deployment.Iso;

/// <summary>
/// Encontra o oscdimg.exe: primeiro a cópia portátil em <c>Ferramentas\</c> ao lado do Studio
/// (posta pelo build.bat), depois o ADK instalado (registro KitsRoot10).
/// </summary>
public static class OscdimgLocator
{
    private const string RelativePath = @"Assessment and Deployment Kit\Deployment Tools\amd64\Oscdimg\oscdimg.exe";

    public static string? Find(string? manualPath = null)
    {
        if (!string.IsNullOrWhiteSpace(manualPath))
        {
            return File.Exists(manualPath) ? Path.GetFullPath(manualPath) : null;
        }

        foreach (var portable in PortableCandidates())
        {
            if (File.Exists(portable))
            {
                return portable;
            }
        }

        var root = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows Kits\Installed Roots", "KitsRoot10", null) as string
            ?? Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows Kits\Installed Roots", "KitsRoot10", null) as string;
        if (!string.IsNullOrWhiteSpace(root))
        {
            var path = Path.Combine(root, RelativePath);
            if (File.Exists(path))
            {
                return path;
            }
        }

        var fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Windows Kits", "10", RelativePath);
        return File.Exists(fallback) ? fallback : null;
    }

    /// <summary>Pasta do executável (vale para o .exe único) + <c>Tools\oscdimg.exe</c> (e a pasta antiga Ferramentas).</summary>
    public static IEnumerable<string> PortableCandidates()
    {
        var baseDir = AppContext.BaseDirectory;
        yield return Path.Combine(baseDir, "Tools", "oscdimg.exe");
        yield return Path.Combine(baseDir, "Ferramentas", "oscdimg.exe");
        yield return Path.Combine(baseDir, "oscdimg.exe");
    }
}
