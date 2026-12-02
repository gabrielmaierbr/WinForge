namespace WinForge.Deployment.Iso;

/// <summary>
/// Argumentos do Oscdimg (docs/04 §5): UDF, nomes longos, otimização, e boot conforme a mídia de origem:
/// BIOS (<c>boot\etfsboot.com</c>) e/ou UEFI (<c>efi\microsoft\boot\efisys.bin</c>). Lista para ArgumentList.
/// </summary>
public static class OscdimgArguments
{
    public static IReadOnlyList<string> Build(string stagingRoot, string outputFile, string volumeLabel, bool bios, bool uefi)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stagingRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputFile);
        if (!bios && !uefi)
        {
            throw new InvalidOperationException("A mídia não tem imagem de boot BIOS nem UEFI.");
        }

        var etfs = Path.Combine(stagingRoot, "boot", "etfsboot.com");
        var efi = Path.Combine(stagingRoot, "efi", "microsoft", "boot", "efisys.bin");
        var bootData = bios && uefi
            ? $"-bootdata:2#p0,e,b{etfs}#pEF,e,b{efi}"
            : bios ? $"-bootdata:1#p0,e,b{etfs}" : $"-bootdata:1#pEF,e,b{efi}";

        return
        [
            "-m",
            "-o",
            "-u2",
            "-udfver102",
            "-l" + SanitizeLabel(volumeLabel),
            bootData,
            stagingRoot,
            outputFile,
        ];
    }

    /// <summary>Rótulo de volume: até 32 caracteres, só letras/dígitos/_/-.</summary>
    public static string SanitizeLabel(string label)
    {
        var clean = new string([.. (label ?? string.Empty).ToUpperInvariant().Select(static c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' ? c : '_')]);
        clean = clean.Trim('_');
        if (clean.Length == 0)
        {
            clean = "WINFORGE";
        }

        return clean.Length > 32 ? clean[..32] : clean;
    }
}
