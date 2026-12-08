namespace WinForge.Shared;

/// <summary>
/// Ambiente herdado pelos processos que os apps abrem (powershell.exe, pnputil…).
/// Aberto de um terminal do PowerShell 7, o app herdaria um <c>PSModulePath</c> com os módulos do 7, e o
/// Windows PowerShell 5.1 falharia ao carregar Get-Acl, Get-Printer e afins. Sem a variável, o 5.1 usa os padrões dele.
/// </summary>
internal static class ChildEnvironment
{
    public static void Prepare()
    {
        var modules = Environment.GetEnvironmentVariable("PSModulePath");
        if (modules is not null && modules.Contains(@"PowerShell\7", StringComparison.OrdinalIgnoreCase))
        {
            Environment.SetEnvironmentVariable("PSModulePath", null);
        }
    }
}
