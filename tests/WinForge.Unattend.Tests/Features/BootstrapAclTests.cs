using System.Diagnostics;
using WinForge.Unattend.Features.Handlers;

namespace WinForge.Unattend.Tests.Features;

/// <summary>Roda o trecho de permissões do Bootstrap numa pasta temporária do usuário (nada do sistema é alterado).</summary>
public sealed class BootstrapAclTests
{
    [Fact]
    public void ProtectBlock_PastaTemporaria_ArquivoContinuaLegivelEHerdaPermissoes()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), "wf-acl-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(Path.Combine(root, "Runtime"));
        File.WriteAllText(Path.Combine(root, "Runtime", "WinForge.SetupCenter.exe"), "teste");
        try
        {
            var script = "$ErrorActionPreference = 'Continue'\r\n"
                + "$root = $env:WF_ROOT\r\n"
                + @"$exe = Join-Path $root 'Runtime\WinForge.SetupCenter.exe'" + "\r\n"
                + "function Write-WfLog([string]$message) { [Console]::Out.WriteLine($message) }\r\n"
                + BootstrapFeatureHandler.ProtectBlock + "\r\n"
                + "[System.IO.File]::OpenRead($exe).Dispose()\r\n"
                + "$rules = @((Get-Acl -LiteralPath $exe).Access | Where-Object { $_.IsInherited })\r\n"
                + "if ($rules.Count -lt 3) { [Console]::Error.WriteLine(\"regras herdadas: $($rules.Count)\"); exit 2 }\r\n"
                + "exit 0\r\n";
            var (code, output) = RunPowerShell(script, root);

            Assert.True(code == 0, output);
            Assert.Contains("Setup Center legivel", output, StringComparison.Ordinal);
            Assert.DoesNotContain("ilegivel", output, StringComparison.Ordinal);
        }
        finally
        {
            RunIcaclsReset(root);
            Directory.Delete(root, recursive: true);
        }
    }

    private static (int Code, string Output) RunPowerShell(string script, string root)
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", script })
        {
            info.ArgumentList.Add(a);
        }

        info.Environment["WF_ROOT"] = root;
        // Rodando dentro do PowerShell 7 (CI), o PSModulePath herdado faz o 5.1 falhar ao carregar Get-Acl.
        info.Environment.Remove("PSModulePath");
        using var p = Process.Start(info)!;
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEnd();
        p.WaitForExit(60_000);
        return (p.ExitCode, stdout.Result + stderr);
    }

    private static void RunIcaclsReset(string root)
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "icacls.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        };
        foreach (var a in new[] { root, "/reset", "/T", "/C", "/Q" })
        {
            info.ArgumentList.Add(a);
        }

        using var p = Process.Start(info)!;
        p.StandardOutput.ReadToEnd();
        p.WaitForExit(30_000);
    }
}
