using System.IO;
using WinForge.Application.Deployment;
using WinForge.Application.Drivers;
using WinForge.Application.Network;
using WinForge.Core.Network;
using WinForge.Core.Drivers;
using WinForge.Core.Applications;
using WinForge.Core.Contracts;
using WinForge.Core.Deployment;
using WinForge.Core.Text;

namespace WinForge.SetupCenter.Services;

/// <summary>Fila de demonstração com executor simulado. Nada é instalado.</summary>
public static class DemoData
{
    public static PackagesManifest Manifest { get; } = PackagesManifestBuilder.Build(new ApplicationsSettings(null,
    [
        Pkg("vulkan", "Vulkan Runtimes", InstallerKind.Exe) with { Source = PackageSource.Library, WingetId = "KhronosGroup.VulkanRT", Mode = InstallMode.Silent },
        Pkg("chrome", "Google Chrome", InstallerKind.Msi) with { Source = PackageSource.Library, WingetId = "Google.Chrome" },
        Pkg("firefox", "Mozilla Firefox", InstallerKind.Exe),
        Pkg("7zip", "7-Zip", InstallerKind.Exe),
        Pkg("office", "Microsoft Office", InstallerKind.Exe),
        Pkg("winrar", "WinRAR", InstallerKind.Exe),
    ]), Guid.Parse("00000000-0000-0000-0000-00000000DE70"));

    private static InstallerPackage Pkg(string id, string name, InstallerKind kind) =>
        new(id, name, PackageSource.LocalFolder, kind, $@"C:\demo\{id}.{(kind == InstallerKind.Msi ? "msi" : "exe")}", null, 1,
            kind == InstallerKind.Msi ? InstallMode.Silent : InstallMode.Interactive, []);

    /// <summary>Simula durações e resultados: Office pede reinício; WinRAR falha na 1ª tentativa.</summary>
    public sealed class SimulatedExecutor : IPackageExecutor
    {
        private readonly HashSet<string> _failedOnce = [];

        public async Task<PackageExecutionResult> ExecuteAsync(ManifestPackage package, string deploymentRoot, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(package);
            await Task.Delay(TimeSpan.FromSeconds(package.Id == "office" ? 3.5 : 2), cancellationToken).ConfigureAwait(false);
            var code = package.Id switch
            {
                "office" => 3010,
                "winrar" when _failedOnce.Add("winrar") => 1603,
                _ => 0,
            };
            return new PackageExecutionResult(code, TimeSpan.FromSeconds(2), null);
        }
    }

    /// <summary>Para a demonstração o "código 3010" do Office é tratado como reinício.</summary>
    public static PackagesManifest WithRebootCodes() => Manifest with
    {
        Packages = [.. Manifest.Packages.Select(static p => p.Id == "office" ? p with { RebootExitCodes = [3010] } : p)],
    };

    /// <summary>Backup de drivers de exemplo (arquivos falsos) para mostrar o card de restauração.</summary>
    /// <summary>Dois backups, como numa ISO para vários computadores: um deste computador e um de outro modelo.</summary>
    public static async Task CreateDriverBackupAsync(string driversRoot)
    {
        var (manufacturer, model) = WinForge.Windows.Drivers.ComputerModel.Read();
        await CreateOneAsync(Path.Combine(driversRoot, "Drivers-este-computador"), manufacturer ?? "Fabricante Demo", model ?? "Este computador",
            DateTime.UtcNow.AddDays(-3)).ConfigureAwait(false);
        await CreateOneAsync(Path.Combine(driversRoot, "Drivers-Notebook-demo"), "Fabricante Demo", "Notebook de demonstração",
            DateTime.UtcNow.AddDays(-40)).ConfigureAwait(false);
    }

    private static async Task CreateOneAsync(string driversRoot, string manufacturer, string model, DateTime createdUtc)
    {
        var inventory = new DriverInventory(manufacturer, model, "26300", "64 bits",
        [
            new DriverInfo("oem12.inf", "Intel", "NET", "12.19.2.45", "2024-01-10", ["Intel(R) Ethernet"]),
            new DriverInfo("oem20.inf", "Realtek", "MEDIA", "6.0.9", "2024-05-02", ["Realtek Audio"]),
            new DriverInfo("oem31.inf", "AMD", "SYSTEM", "5.12.0.44", null, ["AMD SMBus"]),
        ]);
        foreach (var driver in inventory.Drivers)
        {
            var dir = Path.Combine(driversRoot, DriverBackupFiles.FolderName(driver.PublishedName));
            Directory.CreateDirectory(dir);
            await File.WriteAllTextAsync(Path.Combine(dir, "driver.inf"), $"; demonstração\n%Device% = Install, {DemoHardwareId(driver.PublishedName)}").ConfigureAwait(false);
            await File.WriteAllTextAsync(Path.Combine(dir, "driver.sys"), "demo").ConfigureAwait(false);
        }

        await DriverBackupFiles.WriteManifestAsync(driversRoot, inventory, [.. inventory.Drivers.Select(static d => d.PublishedName)],
            createdUtc, CancellationToken.None).ConfigureAwait(false);
    }

    private static string DemoHardwareId(string publishedName) => publishedName switch
    {
        "oem12.inf" => @"PCI\VEN_8086&DEV_15B8",
        "oem20.inf" => @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0897",
        _ => @"PCI\VEN_1022&DEV_790B",
    };

    /// <summary>Dispositivos de demonstração: um coberto pelo backup, um não.</summary>
    public static IReadOnlyList<ProblemDevice> ProblemDevices { get; } =
    [
        new("Controlador Ethernet", "Net", 28, [@"PCI\VEN_8086&DEV_15B8&SUBSYS_86721043", @"PCI\VEN_8086&DEV_15B8"]),
        new("Dispositivo desconhecido", "", 28, [@"ACPI\VEN_ASUS&DEV_2001"]),
        new("Leitor de cartões", "SDHost", 10, [@"PCI\VEN_10EC&DEV_5227"]),
    ];

    /// <summary>Lista esperada de demonstração (como a que a ISO traria).</summary>
    public static ExpectedSettingsManifest ExpectedSettings { get; } = new(ExpectedSettingsManifest.CurrentSchemaVersion,
    [
        new("explorer.extensions", ExpectedHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", "dWord", "0"),
        new("taskbar.left", ExpectedHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAl", "dWord", "0"),
        new("privacy.diagnosticData", ExpectedHive.Machine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", "dWord", "0"),
        new("start.hideRecommended", ExpectedHive.Machine, @"SOFTWARE\Policies\Microsoft\Windows\Explorer", "HideRecommendedSection", "dWord", "1"),
        new("start.hideRecommended", ExpectedHive.Machine, @"SOFTWARE\Microsoft\PolicyManager\current\device\Start", "HideRecommendedSection", "dWord", "1"),
        new("update.noAutoRestart", ExpectedHive.Machine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers", "dWord", "1"),
        new("update.noAutoRestart", ExpectedHive.Machine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "AUOptions", "dWord", "4"),
    ]);

    /// <summary>Registro simulado: tudo confere, exceto um valor de cada ajuste de "Recomendados" e "reinício".</summary>
    public sealed class SimulatedRegistry : WinForge.Application.Verification.IRegistryReader
    {
        public object? Read(ExpectedHive hive, string key, string name) => name switch
        {
            "HideRecommendedSection" when key.Contains("PolicyManager", StringComparison.Ordinal) => null,
            "AUOptions" => 3,
            "AllowTelemetry" or "HideFileExt" or "TaskbarAl" => 0,
            _ => 1,
        };
    }

    /// <summary>Ponto de restauração simulado: nada é criado neste computador.</summary>
    public sealed class SimulatedRestorePoints : WinForge.Windows.Recovery.IRestorePoints
    {
        public async Task<RestorePointResult> CreateAsync(string description, CancellationToken cancellationToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(1.5), cancellationToken).ConfigureAwait(false);
            return new RestorePointResult(RestorePointOutcome.Created, null);
        }

        public async Task<RestorePointResult> EnableProtectionAsync(CancellationToken cancellationToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
            return new RestorePointResult(RestorePointOutcome.Created, null);
        }
    }

    /// <summary>Restauração simulada: nenhum driver é instalado neste computador.</summary>
    public sealed class SimulatedDriverInstaller : IDriverInstaller
    {
        private int _calls;

        public async Task<(int ExitCode, string Output)> AddAsync(string packageFolder, CancellationToken cancellationToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(1.2), cancellationToken).ConfigureAwait(false);
            return (_calls++ switch { 0 => 0, 1 => 3010, _ => 259 }, "simulado");
        }
    }

    /// <summary>Lê a rede de verdade (somente leitura), mas não altera o DNS deste computador.</summary>
    public sealed class SimulatedNetwork(INetworkConfigurator reader) : INetworkConfigurator
    {
        public Task<IReadOnlyList<NetworkAdapterInfo>> ReadAsync(CancellationToken cancellationToken) => reader.ReadAsync(cancellationToken);

        public Task SetDnsAsync(int interfaceIndex, IReadOnlyList<string>? servers, CancellationToken cancellationToken) =>
            Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);

        public Task SetIpv4Async(int interfaceIndex, Ipv4Static? config, CancellationToken cancellationToken) =>
            Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
    }

    /// <summary>Lê energia, RDP e proxy de verdade (somente leitura); as alterações são simuladas.</summary>
    public sealed class SimulatedSystem(ISystemSettings reader) : ISystemSettings
    {
        public Task<PowerState> ReadPowerAsync(CancellationToken cancellationToken) => reader.ReadPowerAsync(cancellationToken);

        public async Task<SystemChangeResult> SetPowerAsync(WinForge.Core.Security.PowerPlan plan, int monitorAc, int monitorDc, int sleepAc, int sleepDc, CancellationToken cancellationToken)
        {
            await Task.Delay(800, cancellationToken).ConfigureAwait(false);
            return new SystemChangeResult(true, 0, "Simulado: energia configurada.");
        }

        public RdpState ReadRdp() => reader.ReadRdp();

        public async Task<SystemChangeResult> SetRdpAsync(bool enable, CancellationToken cancellationToken)
        {
            await Task.Delay(800, cancellationToken).ConfigureAwait(false);
            return new SystemChangeResult(true, 0, enable ? "Simulado: Área de Trabalho Remota ativada." : "Simulado: Área de Trabalho Remota desativada.");
        }

        public ProxyState ReadProxy() => reader.ReadProxy();

        public Task<SysMainState> ReadSysMainAsync(CancellationToken cancellationToken) => reader.ReadSysMainAsync(cancellationToken);

        public async Task<SystemChangeResult> SetSysMainAsync(bool enable, CancellationToken cancellationToken)
        {
            await Task.Delay(800, cancellationToken).ConfigureAwait(false);
            return new SystemChangeResult(true, 0, enable ? "Simulado: SysMain ligado." : "Simulado: SysMain desligado.");
        }

        public async Task<SystemChangeResult> SetProxyAsync(string? server, string? bypass, bool alsoSystem, CancellationToken cancellationToken)
        {
            await Task.Delay(800, cancellationToken).ConfigureAwait(false);
            return new SystemChangeResult(true, 0, server is null ? "Simulado: proxy desligado." : $"Simulado: proxy {server}.");
        }

        public async Task<SystemChangeResult> RenameComputerAsync(string newName, string? account, string? password, CancellationToken cancellationToken)
        {
            await Task.Delay(800, cancellationToken).ConfigureAwait(false);
            return new SystemChangeResult(true, 0, $"Simulado: o nome passaria a {newName}. Reinicie para concluir.");
        }
    }

    /// <summary>Ingresso simulado: senha "erro" falha, qualquer outra "funciona". Nada é alterado.</summary>
    public sealed class SimulatedDomainJoiner : IDomainJoiner
    {
        public async Task<DomainJoinResult> JoinAsync(string domain, string account, string password, bool withNewName, CancellationToken cancellationToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(1.5), cancellationToken).ConfigureAwait(false);
            return password == "erro"
                ? new DomainJoinResult(false, 1326, "Usuário ou senha incorretos.")
                : new DomainJoinResult(true, 0, $"Simulado: {account} ingressaria este computador em {domain}. Reinicie para concluir.");
        }
    }
    /// <summary>Lê os usuários de verdade; criar, alterar e excluir são simulados.</summary>
    public sealed class SimulatedUsers(WinForge.Windows.Accounts.ILocalUsers reader) : WinForge.Windows.Accounts.ILocalUsers
    {
        public Task<IReadOnlyList<WinForge.Core.Accounts.LocalUserInfo>> ReadAsync(CancellationToken cancellationToken) => reader.ReadAsync(cancellationToken);

        public Task<SystemChangeResult> CreateAsync(string name, string? fullName, string password, bool administrator, CancellationToken cancellationToken) =>
            Done($"Simulado: usuário {name} criado{(administrator ? " como administrador" : string.Empty)}.", cancellationToken);

        public Task<SystemChangeResult> SetAdministratorAsync(string name, bool administrator, CancellationToken cancellationToken) =>
            Done(administrator ? $"Simulado: {name} seria administrador." : $"Simulado: {name} deixaria de ser administrador.", cancellationToken);

        public Task<SystemChangeResult> DeleteAsync(string name, CancellationToken cancellationToken) =>
            Done($"Simulado: {name} seria excluído.", cancellationToken);
    }

    /// <summary>Lê as unidades de verdade; conectar e remover são simulados.</summary>
    public sealed class SimulatedDrives(WinForge.Windows.Network.INetworkDrives reader) : WinForge.Windows.Network.INetworkDrives
    {
        public IReadOnlyList<NetworkDriveInfo> Read() => reader.Read();

        public Task<SystemChangeResult> MapAsync(string letter, string path, bool reconnect, string? user, string? password, CancellationToken cancellationToken) =>
            Done($"Simulado: {letter} conectaria a {path}.", cancellationToken);

        public Task<SystemChangeResult> RemoveAsync(string letter, CancellationToken cancellationToken) =>
            Done($"Simulado: {letter} seria removida.", cancellationToken);
    }

    /// <summary>Lê as impressoras de verdade; adicionar, padrão, teste e remover são simulados.</summary>
    public sealed class SimulatedPrinters(WinForge.Windows.Network.IPrinters reader) : WinForge.Windows.Network.IPrinters
    {
        public Task<WinForge.Windows.Network.PrinterState> ReadAsync(CancellationToken cancellationToken) => reader.ReadAsync(cancellationToken);

        public Task<SystemChangeResult> AddIpAsync(string name, string address, string driver, CancellationToken cancellationToken) =>
            Done($"Simulado: {name} ({address}) seria adicionada com o driver {driver}.", cancellationToken);

        public Task<SystemChangeResult> AddSharedAsync(string connection, CancellationToken cancellationToken) =>
            Done($"Simulado: {connection} seria conectada.", cancellationToken);

        public Task<SystemChangeResult> SetDefaultAsync(string name, CancellationToken cancellationToken) =>
            Done($"Simulado: {name} seria a padrão.", cancellationToken);

        public Task<SystemChangeResult> PrintTestPageAsync(string name, CancellationToken cancellationToken) =>
            Done($"Simulado: página de teste para {name}.", cancellationToken);

        public Task<SystemChangeResult> RemoveAsync(string name, CancellationToken cancellationToken) =>
            Done($"Simulado: {name} seria removida.", cancellationToken);
    }

    private static async Task<SystemChangeResult> Done(string message, CancellationToken cancellationToken)
    {
        await Task.Delay(600, cancellationToken).ConfigureAwait(false);
        return new SystemChangeResult(true, 0, message);
    }

    /// <summary>Backup de dados fictício (modo demonstração): nada é lido nem copiado.</summary>
    public static WinForge.Core.UserData.UserDataManifest UserDataBackup { get; } = new(
        WinForge.Core.UserData.UserDataManifest.CurrentSchemaVersion, new DateTime(2026, 12, 4, 18, 30, 0, DateTimeKind.Utc), "PC-ANTIGO", "Cliente",
        [
            new("folder.desktop", WinForge.Core.UserData.UserDataKind.Folder, "Área de Trabalho", "folder.desktop", 640_000_000, 212, 0),
            new("folder.documents", WinForge.Core.UserData.UserDataKind.Folder, "Documentos", "folder.documents", 3_400_000_000, 4_812, 2),
            new("folder.pictures", WinForge.Core.UserData.UserDataKind.Folder, "Imagens", "folder.pictures", 12_800_000_000, 9_340, 0),
            new("folder.downloads", WinForge.Core.UserData.UserDataKind.Folder, "Downloads", "folder.downloads", 5_100_000_000, 388, 0),
            new("bookmarks.chrome.Default", WinForge.Core.UserData.UserDataKind.Bookmarks, "Favoritos — Google Chrome", "bookmarks.chrome.Default", 180_000, 2, 0, "chrome", "Default"),
            new("bookmarks.firefox.x", WinForge.Core.UserData.UserDataKind.Bookmarks, "Favoritos — Mozilla Firefox", "bookmarks.firefox.x", 5_200_000, 3, 0, "firefox", "x"),
            new("outlook.pst", WinForge.Core.UserData.UserDataKind.OutlookData, "Arquivos de dados do Outlook (.pst)", "outlook.pst", 2_300_000_000, 1, 0),
            new("printer.HP_LaserJet_Escritório", WinForge.Core.UserData.UserDataKind.Printer, "Impressora — HP LaserJet Escritório — rede 192.168.0.50",
                "printer.HP_LaserJet_Escritório", 48_000_000, 214, 0,
                Printer: new("HP LaserJet Escritório", "HP Universal Printing PCL 6", WinForge.Core.UserData.PrinterLink.Network, "192.168.0.50", true, "hpcu270u.inf")),
            new("printer.Epson_L3250", WinForge.Core.UserData.UserDataKind.Printer, "Impressora — Epson L3250 — USB ou local",
                "printer.Epson_L3250", 31_000_000, 96, 0,
                Printer: new("Epson L3250", "EPSON L3250 Series", WinForge.Core.UserData.PrinterLink.Local, "USB001", false, "e_jf1ere.inf")),
        ]);

    public static async Task<IReadOnlyList<WinForge.Application.UserData.UserDataRestoreResult>> SimulateUserDataRestoreAsync(
        WinForge.Core.UserData.UserDataManifest manifest, IReadOnlyCollection<string> ids, IProgress<WinForge.Application.UserData.UserDataProgress> progress)
    {
        var chosen = manifest.Items.Where(i => ids.Contains(i.Id)).ToList();
        var total = chosen.Sum(static i => i.Bytes);
        long done = 0;
        var results = new List<WinForge.Application.UserData.UserDataRestoreResult>();
        foreach (var item in chosen)
        {
            for (var step = 1; step <= 5; step++)
            {
                await Task.Delay(120).ConfigureAwait(true);
                progress.Report(new(item.Label, done + (item.Bytes * step / 5), total));
            }

            done += item.Bytes;
            results.Add(item.Id switch
            {
                "bookmarks.firefox.x" => new(item.Id, item.Label, "warn", "Abra o Mozilla Firefox uma vez e restaure de novo para ir direto ao navegador; o arquivo para importar está em Área de Trabalho\\Favoritos restaurados"),
                _ when item.Kind == WinForge.Core.UserData.UserDataKind.Bookmarks => new(item.Id, item.Label, "ok", "Favoritos colocados no Google Chrome"),
                _ when item.Printer?.Link == WinForge.Core.UserData.PrinterLink.Local => new(item.Id, item.Label, "ok", "Driver instalado; ligue a impressora e o Windows a adiciona com este driver"),
                _ when item.Kind == WinForge.Core.UserData.UserDataKind.Printer => new(item.Id, item.Label, "ok", "Impressora adicionada; definida como padrão"),
                _ => new(item.Id, item.Label, "ok", $"{item.Files} arquivos restaurados"),
            });
        }

        return results;
    }

    /// <summary>Atalhos e programas de exemplo; aplicar não grava nada.</summary>
    public sealed class SimulatedShellDefaults : WinForge.Windows.Shell.IShellDefaults
    {
        private const string Programs = @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\";

        private static readonly string[] Names = ["7-Zip File Manager", "Adobe Acrobat", "AnyDesk", "Firefox", "Google Chrome", "LibreOffice Writer", "Microsoft Edge", "VLC media player"];

        public IReadOnlyList<WinForge.Core.Shell.StartShortcut> FindShortcuts() =>
        [
            .. Names.Select(static n => new WinForge.Core.Shell.StartShortcut(n, Programs + n + ".lnk")),
        ];

        public IReadOnlyList<WinForge.Core.Shell.RegisteredApp> RegisteredApps() =>
        [
            new("Google Chrome", new Dictionary<string, string> { ["https"] = "ChromeHTML", ["http"] = "ChromeHTML", [".html"] = "ChromeHTML", [".pdf"] = "ChromeHTML" }),
            new("Firefox", new Dictionary<string, string> { ["https"] = "FirefoxURL", ["http"] = "FirefoxURL", [".htm"] = "FirefoxHTML", [".pdf"] = "FirefoxPDF" }),
            new("Microsoft Edge", new Dictionary<string, string> { ["https"] = "MSEdgeHTM", ["http"] = "MSEdgeHTM", [".pdf"] = "MSEdgePDF" }),
            new("Adobe Acrobat", new Dictionary<string, string> { [".pdf"] = "Acrobat.Document.DC" }),
            new("VLC media player", new Dictionary<string, string> { [".mp3"] = "VLC.mp3", [".mp4"] = "VLC.mp4", [".mkv"] = "VLC.mkv" }),
            new("Fotos", new Dictionary<string, string> { [".jpg"] = "AppX43hnxtbyyps62jhe9sqpdzxn1790zetc", [".png"] = "AppXzgwnfqj7wvz6m6cvsmk9tbd5vh9t1ras" }),
        ];

        public IReadOnlyList<WinForge.Application.Network.SystemChangeResult> Apply(IReadOnlyList<string> taskbar, IReadOnlyList<string> start,
            IReadOnlyList<WinForge.Core.Shell.DefaultAppChoice> defaults) =>
            [new(true, 0, $"Simulado: {taskbar.Count} na barra, {start.Count} no Iniciar, {Plural.Count(defaults.Count, "padrão", "padrões")}")];
    }

    /// <summary>Windows Update simulado: duas rodadas, a primeira pede reinício.</summary>
    public sealed class SimulatedWindowsUpdate : WinForge.Windows.Network.IWindowsUpdate
    {
        private int _round;

        public Task<WinForge.Windows.Network.UpdateScan> ScanAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new WinForge.Windows.Network.UpdateScan(
            [
                new("Atualização cumulativa para Windows 11 (KB5050001)", "KB5050001", false, 650_000_000),
                new("Atualização de inteligência de segurança para o Microsoft Defender", null, false, 80_000_000),
            ], false, DateTime.UtcNow.AddDays(-12)));

        public async Task<WinForge.Windows.Network.UpdateInstallResult> InstallAsync(CancellationToken cancellationToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(2.5), cancellationToken).ConfigureAwait(false);
            return _round++ switch
            {
                0 => new(3, ["Atualização cumulativa para Windows 11 (KB5050001)", "Atualização de inteligência de segurança para o Microsoft Defender", "Atualização do .NET (KB5050002)"], [], true),
                1 => new(1, ["Atualização de driver: Intel Corporation - Display"], [], false),
                _ => new(0, [], [], false),
            };
        }
    }

    /// <summary>Hardware de exemplo: SSD bom, HD com desgaste e bateria gasta.</summary>
    public sealed class SimulatedHardwareHealth : WinForge.Windows.Diagnostics.IHardwareHealthReader
    {
        public async Task<WinForge.Core.Diagnostics.HardwareHealthSnapshot> ReadAsync(CancellationToken cancellationToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
            return new(
            [
                new("Samsung SSD 980 500GB", "SSD", "NVMe", 500_107_862_016, "Healthy", 3, 38, 0, 2140),
                new("ST1000LM035-1RK172", "HDD", "SATA", 1_000_204_886_016, "Healthy", null, 41, 12, 18_350),
            ],
            [new("Bateria", 41_440, 29_100, 412)],
            [
                new("DIMM A", 8L * 1024 * 1024 * 1024, 3200, "Kingston", "KF432S20IB/8"),
                new("DIMM B", 8L * 1024 * 1024 * 1024, 3200, "Kingston", "KF432S20IB/8"),
            ], 2);
        }
    }
}
