using WinForge.Core.Network;

namespace WinForge.Core.UserData;

/// <summary>Como a impressora chega ao computador.</summary>
public enum PrinterLink
{
    /// <summary>Porta TCP/IP com o endereço da impressora: é recriada igual.</summary>
    Network,

    /// <summary>Compartilhada por outro computador (<c>\\servidor\impressora</c>): reconectada; o driver vem do servidor.</summary>
    Shared,

    /// <summary>USB, WSD ou outra porta local: só o driver é instalado; o Windows cria a impressora ao ligar o cabo.</summary>
    Local,
}

/// <summary>
/// Impressora salva no backup. <see cref="Address"/>: endereço (Network), caminho <c>\\servidor\impressora</c> (Shared)
/// ou nome da porta, só informativo (Local). <see cref="InfFile"/>: nome do .inf do pacote copiado para a pasta do item;
/// nulo quando o driver já vem com o Windows ou vem do servidor.
/// </summary>
public sealed record PrinterBackup(string Name, string Driver, PrinterLink Link, string Address, bool IsDefault, string? InfFile);

/// <summary>Impressora como o Windows informa (Get-Printer, Get-PrinterPort e Get-PrinterDriver).</summary>
public sealed record PrinterFound(string Name, string Driver, string Port, string? PortHost, bool IsConnection, bool IsDefault, string? InfPath);

public static class PrinterBackupRules
{
    private static readonly string[] VirtualPorts = ["PORTPROMPT:", "NUL:", "FILE:", "SHRFAX:", "XPSPORT:"];

    private static readonly string[] VirtualDrivers =
    [
        "Microsoft Print To PDF", "Microsoft XPS Document Writer", "Microsoft Software Printer Driver",
        "Send to Microsoft OneNote", "Microsoft Shared Fax Driver", "Remote Desktop Easy Print",
    ];

    /// <summary>Impressoras que só existem no software (PDF, XPS, OneNote, fax): o Windows novo já tem.</summary>
    public static bool IsVirtual(PrinterFound printer)
    {
        ArgumentNullException.ThrowIfNull(printer);
        return VirtualPorts.Any(p => string.Equals(printer.Port.Trim(), p, StringComparison.OrdinalIgnoreCase))
            || (printer.Port.StartsWith("TS", StringComparison.OrdinalIgnoreCase) && printer.Name.Contains("(redirect", StringComparison.OrdinalIgnoreCase))
            || VirtualDrivers.Any(d => printer.Driver.StartsWith(d, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Pasta do pacote no Driver Store, quando o driver é de terceiros. Drivers do próprio Windows
    /// (<c>ntprint.inf</c>, <c>prnms*.inf</c>) não precisam ser copiados.
    /// </summary>
    public static string? ThirdPartyPackageFolder(string? infPath)
    {
        if (string.IsNullOrWhiteSpace(infPath) || !infPath.EndsWith(".inf", StringComparison.OrdinalIgnoreCase)
            || !infPath.Contains(@"\DriverStore\FileRepository\", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var file = Path.GetFileName(infPath);
        return file.StartsWith("ntprint", StringComparison.OrdinalIgnoreCase) || file.StartsWith("prnms", StringComparison.OrdinalIgnoreCase)
            ? null
            : Path.GetDirectoryName(infPath);
    }

    /// <summary>Item do backup para a impressora, ou nulo para as virtuais.</summary>
    public static UserDataSource? ToSource(PrinterFound printer)
    {
        ArgumentNullException.ThrowIfNull(printer);
        // Compartilhada tem o nome no formato \\servidor\impressora.
        var nameProblem = printer.IsConnection ? ShareInput.ValidateUnc(printer.Name, "impressora") : ShareInput.ValidatePrinterName(printer.Name);
        if (IsVirtual(printer) || nameProblem is not null || string.IsNullOrWhiteSpace(printer.Driver))
        {
            return null;
        }

        PrinterLink link;
        string address;
        if (printer.IsConnection)
        {
            link = PrinterLink.Shared;
            address = printer.Name.Trim();
        }
        else if (printer.PortHost is { Length: > 0 } host && ShareInput.ValidatePrinterAddress(host) is null)
        {
            link = PrinterLink.Network;
            address = host.Trim();
        }
        else
        {
            link = PrinterLink.Local;
            address = printer.Port.Trim();
        }

        // Compartilhada: o driver vem do servidor ao reconectar.
        var package = link == PrinterLink.Shared ? null : ThirdPartyPackageFolder(printer.InfPath);
        var backup = new PrinterBackup(printer.Name.Trim(), printer.Driver.Trim(), link, address, printer.IsDefault, package is null ? null : Path.GetFileName(printer.InfPath));
        var where = link switch
        {
            PrinterLink.Network => $"rede {address}",
            PrinterLink.Shared => "compartilhada",
            _ => "USB ou local",
        };
        return new UserDataSource("printer." + UserDataCatalog.FolderName(backup.Name), UserDataKind.Printer, $"Impressora — {backup.Name} — {where}",
            package ?? string.Empty, Printer: backup);
    }

    /// <summary>Confere uma impressora lida de um backup (o arquivo pode ter sido editado). Nulo quando está tudo certo.</summary>
    public static string? Validate(PrinterBackup? printer)
    {
        if (printer is null)
        {
            return "Dados da impressora ausentes no backup";
        }

        var nameProblem = printer.Link == PrinterLink.Shared ? ShareInput.ValidateUnc(printer.Name, "impressora") : ShareInput.ValidatePrinterName(printer.Name);
        if (nameProblem is { } name)
        {
            return name;
        }

        if (string.IsNullOrWhiteSpace(printer.Driver) || printer.Driver.Length > 200)
        {
            return "Driver da impressora inválido";
        }

        if (printer.InfFile is not null && (printer.InfFile != Path.GetFileName(printer.InfFile) || !printer.InfFile.EndsWith(".inf", StringComparison.OrdinalIgnoreCase)
            || printer.InfFile.Contains("..", StringComparison.Ordinal)))
        {
            return "Arquivo do driver inválido";
        }

        return printer.Link switch
        {
            PrinterLink.Network => ShareInput.ValidatePrinterAddress(printer.Address),
            PrinterLink.Shared => ShareInput.ValidateUnc(printer.Address, "impressora"),
            PrinterLink.Local => null,
            _ => "Tipo de impressora desconhecido",
        };
    }
}
