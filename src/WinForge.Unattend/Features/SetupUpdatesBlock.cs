namespace WinForge.Unattend.Features;

/// <summary>
/// "Pular as atualizações durante a instalação": no specialize o Windows Update aponta para um endereço local
/// (a busca do OOBE falha em segundos, sem baixar nada); o primeiro logon remove esses valores e o Windows
/// Update volta ao normal. Técnica usada por outros arquivos de resposta (ex.: Windows11-Unattended-Debloat).
/// </summary>
public static class SetupUpdatesBlock
{
    public const string LocalServer = "http://127.0.0.1:8530";

    public const string CleanupDescription = "WinForge: restaurar o Windows Update";

    public static IReadOnlyList<string> ServerValues { get; } = ["WUServer", "WUStatusServer", "UpdateServiceUrlAlternate"];

    /// <summary>Comando fixo do primeiro logon (FirstLogonCommands rodam como administrador).</summary>
    public const string CleanupCommand =
        "powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \""
        + @"Remove-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate' -Name WUServer,WUStatusServer,UpdateServiceUrlAlternate -ErrorAction SilentlyContinue; "
        + @"Remove-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU' -Name UseWUServer -ErrorAction SilentlyContinue""";
}
