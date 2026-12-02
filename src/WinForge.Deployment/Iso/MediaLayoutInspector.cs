using WinForge.Core.Images;
using WinForge.Core.Validation;

namespace WinForge.Deployment.Iso;

/// <summary>Confere a estrutura de uma mídia do Windows Setup (docs/04 §5 passo 1). Somente leitura.</summary>
public static class MediaLayoutInspector
{
    public const long Fat32MaxFileBytes = 4L * 1024 * 1024 * 1024 - 1;

    public static MediaLayout Inspect(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        var issues = new List<ValidationIssue>();

        bool Has(string relative) => File.Exists(Path.Combine(root, relative));

        if (!Has("setup.exe"))
        {
            issues.Add(Error("media.setupMissing", "setup.exe não encontrado na raiz da mídia."));
        }

        if (!Has(Path.Combine("sources", "boot.wim")))
        {
            issues.Add(Error("media.bootWimMissing", "sources\\boot.wim não encontrado."));
        }

        var (kind, installPath) = Has(Path.Combine("sources", "install.wim")) ? (InstallImageKind.Wim, Path.Combine(root, "sources", "install.wim"))
            : Has(Path.Combine("sources", "install.esd")) ? (InstallImageKind.Esd, Path.Combine(root, "sources", "install.esd"))
            : Has(Path.Combine("sources", "install.swm")) ? (InstallImageKind.SplitWim, Path.Combine(root, "sources", "install.swm"))
            : (InstallImageKind.None, null);

        switch (kind)
        {
            case InstallImageKind.None:
                issues.Add(Error("media.installImageMissing", "Nenhum install.wim, install.esd ou install.swm em sources."));
                break;
            case InstallImageKind.SplitWim:
                issues.Add(Error("media.splitWimUnsupported", "Imagem dividida (install.swm) ainda não é suportada."));
                break;
        }

        var supportsBios = Has(Path.Combine("boot", "etfsboot.com"));
        var supportsUefi = Has(Path.Combine("efi", "microsoft", "boot", "efisys.bin"));
        if (!supportsBios && !supportsUefi)
        {
            issues.Add(Error("media.noBootImage", "A mídia não tem imagem de boot BIOS nem UEFI."));
        }

        var hasAnswer = Has("autounattend.xml");
        if (hasAnswer)
        {
            issues.Add(Warning("media.answerFileExists",
                "A ISO já tem um autounattend.xml. Será preciso decidir se ele será substituído ou importado."));
        }

        var hasPayload = Directory.Exists(Path.Combine(root, "sources", "$OEM$", "$1", "WinForgeDeployment"));
        if (hasPayload)
        {
            issues.Add(Warning("media.winForgePayloadExists",
                "A ISO já contém uma implantação WinForge. Ela não será sobrescrita sem confirmação."));
        }

        long? installBytes = installPath is null ? null : new FileInfo(installPath).Length;
        if (installBytes > Fat32MaxFileBytes)
        {
            issues.Add(Warning("media.installOver4GiB",
                "A imagem de instalação tem mais de 4 GB: não cabe num pendrive FAT32 sem dividir ou usar NTFS/exFAT."));
        }

        return new MediaLayout(root, kind, installPath, installBytes, supportsBios, supportsUefi, hasAnswer, hasPayload, issues);
    }

    private static ValidationIssue Error(string code, string message) => new(code, "iso", message, ValidationSeverity.Error);

    private static ValidationIssue Warning(string code, string message) => new(code, "iso", message, ValidationSeverity.Warning);
}
