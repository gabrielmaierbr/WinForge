using Microsoft.Win32;
using WinForge.Application.Network;
using WinForge.Core.Shell;
using WinForge.Core.Text;

namespace WinForge.Windows.Shell;

public interface IShellDefaults
{
    IReadOnlyList<StartShortcut> FindShortcuts();

    IReadOnlyList<RegisteredApp> RegisteredApps();

    /// <summary>Grava os arquivos e as políticas. Listas vazias não mexem na política correspondente.</summary>
    IReadOnlyList<SystemChangeResult> Apply(IReadOnlyList<string> taskbar, IReadOnlyList<string> start, IReadOnlyList<DefaultAppChoice> defaults);
}

/// <summary>
/// Fixados e padrões por política do Windows (o mesmo caminho das empresas): LayoutModification.xml para a barra
/// de tarefas, ConfigureStartPins para o Iniciar e DefaultAssociationsConfiguration para os padrões. Tudo vale
/// no próximo logon. Experimental até ser conferido em VM.
/// </summary>
public sealed class ShellDefaultsService : IShellDefaults
{
    private static readonly string[] SkippedFolders = ["Startup", "Inicializar", "Administrative Tools", "Ferramentas Administrativas", "Accessibility", "Acessibilidade", "System Tools", "Ferramentas do Sistema", "Maintenance"];

    public static IReadOnlyList<string> StartMenuRoots { get; } =
    [
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs"),
    ];

    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "WinForge", "Shell");

    public IReadOnlyList<StartShortcut> FindShortcuts()
    {
        var found = new Dictionary<string, StartShortcut>(StringComparer.CurrentCultureIgnoreCase);
        foreach (var root in StartMenuRoots.Where(Directory.Exists))
        {
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(root, "*.lnk", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 3 });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in files)
            {
                var relative = Path.GetRelativePath(root, file);
                var name = Path.GetFileNameWithoutExtension(file);
                if (SkippedFolders.Any(f => relative.StartsWith(f + "\\", StringComparison.OrdinalIgnoreCase))
                    || ShellDefaultsRules.IsNoise(name) || !ShellDefaultsRules.IsPinnable(file, StartMenuRoots))
                {
                    continue;
                }

                found.TryAdd(name, new StartShortcut(name, file));
            }
        }

        return [.. found.Values.OrderBy(static s => s.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    public IReadOnlyList<RegisteredApp> RegisteredApps()
    {
        var apps = new List<RegisteredApp>();
        using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var registered = hklm.OpenSubKey(@"SOFTWARE\RegisteredApplications");
        if (registered is null)
        {
            return apps;
        }

        foreach (var valueName in registered.GetValueNames())
        {
            if (registered.GetValue(valueName) is not string capabilities || capabilities.Length > 300)
            {
                continue;
            }

            using var cap = hklm.OpenSubKey(capabilities);
            if (cap is null)
            {
                continue;
            }

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var sub in new[] { "FileAssociations", "URLAssociations" })
            {
                using var key = cap.OpenSubKey(sub);
                foreach (var id in key?.GetValueNames() ?? [])
                {
                    if (key!.GetValue(id) is string progId && progId.Length is > 0 and < 200)
                    {
                        map[id] = progId;
                    }
                }
            }

            var name = cap.GetValue("ApplicationName") as string;
            name = name is null || name.StartsWith('@') ? valueName : name;
            if (map.Count > 0)
            {
                apps.Add(new RegisteredApp(name, map));
            }
        }

        return apps;
    }

    public IReadOnlyList<SystemChangeResult> Apply(IReadOnlyList<string> taskbar, IReadOnlyList<string> start, IReadOnlyList<DefaultAppChoice> defaults)
    {
        ArgumentNullException.ThrowIfNull(taskbar);
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(defaults);
        var results = new List<SystemChangeResult>();
        Directory.CreateDirectory(Folder);
        using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);

        if (taskbar.Count > 0)
        {
            results.Add(Step("Barra de tarefas", () =>
            {
                var file = Path.Combine(Folder, "TaskbarLayout.xml");
                File.WriteAllText(file, ShellDefaultsRules.BuildTaskbarLayout(taskbar));
                using var key = hklm.CreateSubKey(@"SOFTWARE\Policies\Microsoft\Windows\Explorer");
                key.SetValue("StartLayoutFile", file, RegistryValueKind.ExpandString);
                key.SetValue("LockedStartLayout", 0, RegistryValueKind.DWord);
                return Plural.Count(taskbar.Count, "atalho fixado", "atalhos fixados") + " na barra de tarefas no próximo logon";
            }));
        }

        if (start.Count > 0)
        {
            results.Add(Step("Iniciar", () =>
            {
                using var key = hklm.CreateSubKey(@"SOFTWARE\Microsoft\PolicyManager\current\device\Start");
                key.SetValue("ConfigureStartPins", ShellDefaultsRules.BuildStartPins(start), RegistryValueKind.String);
                key.SetValue("ConfigureStartPins_ProviderSet", 1, RegistryValueKind.DWord);
                return Plural.Count(start.Count, "atalho fixado", "atalhos fixados") + " no Iniciar no próximo logon";
            }));
        }

        if (defaults.Count > 0)
        {
            results.Add(Step("Aplicativos padrão", () =>
            {
                var file = Path.Combine(Folder, "DefaultAssociations.xml");
                File.WriteAllText(file, ShellDefaultsRules.BuildDefaultAssociations(defaults));
                using var key = hklm.CreateSubKey(@"SOFTWARE\Policies\Microsoft\Windows\System");
                key.SetValue("DefaultAssociationsConfiguration", file, RegistryValueKind.String);
                return "Padrões gravados: " + string.Join(", ", defaults.Select(static d => $"{d.Category.Label} = {d.App.Name}")) + ". Valem no próximo logon";
            }));
        }

        return results;
    }

    private static SystemChangeResult Step(string label, Func<string> action)
    {
        try
        {
            return new SystemChangeResult(true, 0, action());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return new SystemChangeResult(false, ex.HResult, $"{label}: {ex.Message}");
        }
    }
}
