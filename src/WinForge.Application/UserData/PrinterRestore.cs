using WinForge.Application.Network;
using WinForge.Core.UserData;

namespace WinForge.Application.UserData;

/// <summary>Impressoras do Windows usadas na restauração (cmdlets no Setup Center; falsas nos testes).</summary>
public interface IPrinterRestorer
{
    Task<IReadOnlyList<string>> PrinterNamesAsync(CancellationToken cancellationToken);

    /// <summary>Põe o pacote no Driver Store (quando há .inf) e registra o driver de impressão pelo nome.</summary>
    Task<SystemChangeResult> AddDriverAsync(string driver, string? infPath, CancellationToken cancellationToken);

    Task<SystemChangeResult> AddIpAsync(string name, string address, string driver, CancellationToken cancellationToken);

    Task<SystemChangeResult> AddSharedAsync(string connection, CancellationToken cancellationToken);

    Task<SystemChangeResult> SetDefaultAsync(string name, CancellationToken cancellationToken);
}

/// <summary>
/// Restaura uma impressora do backup: driver, fila e porta, e a padrão. Impressora com o mesmo nome não é tocada.
/// USB e WSD: só o driver; o Windows cria a impressora quando ela é ligada.
/// </summary>
internal static class PrinterRestore
{
    public static async Task<UserDataRestoreResult> RestoreAsync(UserDataItem item, string source, IPrinterRestorer? printers, CancellationToken cancellationToken)
    {
        var printer = item.Printer;
        if (PrinterBackupRules.Validate(printer) is { } problem)
        {
            return new(item.Id, item.Label, "error", problem);
        }

        if (printers is null)
        {
            return new(item.Id, item.Label, "error", "Restauração de impressoras indisponível aqui");
        }

        var existing = await printers.PrinterNamesAsync(cancellationToken).ConfigureAwait(false);
        if (existing.Contains(printer!.Name, StringComparer.OrdinalIgnoreCase))
        {
            return new(item.Id, item.Label, "warn", "Já existe uma impressora com este nome; nada foi alterado");
        }

        SystemChangeResult result;
        if (printer.Link == PrinterLink.Shared)
        {
            result = await printers.AddSharedAsync(printer.Address, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            string? inf = null;
            if (printer.InfFile is not null)
            {
                inf = Path.GetFullPath(Path.Combine(source, printer.InfFile));
                if (!UserDataFiles.IsInside(inf, source) || !File.Exists(inf))
                {
                    return new(item.Id, item.Label, "error", "O driver não está no backup");
                }
            }

            var driver = await printers.AddDriverAsync(printer.Driver, inf, cancellationToken).ConfigureAwait(false);
            if (!driver.Succeeded)
            {
                return new(item.Id, item.Label, "error", $"Driver não instalado: {driver.Message}");
            }

            if (printer.Link == PrinterLink.Local)
            {
                return new(item.Id, item.Label, "ok", "Driver instalado; ligue a impressora e o Windows a adiciona com este driver");
            }

            result = await printers.AddIpAsync(printer.Name, printer.Address, printer.Driver, cancellationToken).ConfigureAwait(false);
        }

        if (!result.Succeeded)
        {
            return new(item.Id, item.Label, "error", result.Message);
        }

        if (printer.IsDefault)
        {
            var name = printer.Link == PrinterLink.Shared ? printer.Address : printer.Name;
            var chosen = await printers.SetDefaultAsync(name, cancellationToken).ConfigureAwait(false);
            return chosen.Succeeded
                ? new(item.Id, item.Label, "ok", "Impressora adicionada; definida como padrão")
                : new(item.Id, item.Label, "warn", $"Impressora adicionada; não foi possível defini-la como padrão ({chosen.Message})");
        }

        return new(item.Id, item.Label, "ok", "Impressora adicionada");
    }
}
