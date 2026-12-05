using System.Diagnostics;
using System.Security.Cryptography;
using WinForge.Core.Contracts;
using WinForge.Deployment.Iso;
using WinForge.Deployment.Staging;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Output;
using WinForge.Windows.Processes;

namespace WinForge.Deployment.Build;

/// <summary>
/// Gera a nova ISO (docs/04 §5): valida → monta a origem só para leitura → copia → grava o
/// autounattend.xml final (somente leitura) na raiz → payload $OEM$ → Oscdimg → verifica a saída
/// montando-a → dá o nome final. A ISO original nunca é alterada; a pasta de trabalho é sempre limpa.
/// </summary>
public sealed class IsoBuildPipeline(IIsoMounter mounter)
{
    private const long SafetyMarginBytes = 512L * 1024 * 1024;

    public async Task<IsoBuildResult> BuildAsync(IsoBuildRequest request, IProgress<IsoBuildProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var stopwatch = Stopwatch.StartNew();
        void Report(IsoBuildStage stage, string message, double? percent = null) => progress?.Report(new IsoBuildProgress(stage, message, percent));

        Report(IsoBuildStage.Validating, "Conferindo arquivos e espaço…");
        var source = Path.GetFullPath(request.SourceIso);
        var output = Path.GetFullPath(request.OutputFile);
        var outputDir = Path.GetDirectoryName(output) ?? throw new InvalidOperationException("Pasta de saída inválida.");
        if (!File.Exists(source))
        {
            throw new FileNotFoundException("ISO de origem não encontrada.", source);
        }

        if (string.Equals(source, output, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("A ISO gerada não pode substituir a ISO original.");
        }

        if (File.Exists(output) && !request.Overwrite)
        {
            throw new IOException($"Já existe um arquivo com esse nome: {output}");
        }

        if (!File.Exists(request.OscdimgPath))
        {
            throw new FileNotFoundException("oscdimg.exe não encontrado (ADK Deployment Tools).", request.OscdimgPath);
        }

        Directory.CreateDirectory(outputDir);
        var operationId = Guid.NewGuid();
        var tempOutput = Path.Combine(outputDir, $".{Path.GetFileNameWithoutExtension(output)}.{operationId:N}.tmp.iso");
        var workspace = WorkspaceManager.Create(outputDir, operationId);
        var stage = Path.Combine(workspace, "media");

        try
        {
            Report(IsoBuildStage.Mounting, "Montando a ISO original só para leitura…");
            var mounted = await mounter.MountReadOnlyAsync(source, cancellationToken).ConfigureAwait(false);
            MediaLayout layout;
            string label;
            try
            {
                layout = MediaLayoutInspector.Inspect(mounted.RootPath);
                if (!layout.IsUsable)
                {
                    throw new InvalidOperationException("A ISO de origem não é uma mídia de instalação utilizável: "
                        + string.Join(" ", layout.Issues.Where(static i => i.IsError).Select(static i => i.Message)));
                }

                label = new DriveInfo(mounted.RootPath).VolumeLabel;
                var mediaBytes = MediaStager.MeasureBytes(mounted.RootPath);
                var installers = OemPayloadBuilder.MeasureInstallers(request.Applications) + OemPayloadBuilder.MeasureFolders(request.DriverBackupFolders)
                    + (request.Files ?? []).Sum(static f => new FileInfo(f.SourcePath).Length);
                var required = (mediaBytes + installers) * 2 + SafetyMarginBytes;
                var free = new DriveInfo(Path.GetPathRoot(outputDir)!).AvailableFreeSpace;
                if (free < required)
                {
                    throw new IOException($"Espaço insuficiente em {Path.GetPathRoot(outputDir)}: precisa de {required / 1073741824d:N1} GB, há {free / 1073741824d:N1} GB livres.");
                }

                var total = (double)Math.Max(1, mediaBytes);
                await MediaStager.CopyAsync(mounted.RootPath, stage,
                    new Progress<long>(b => Report(IsoBuildStage.Copying, "Copiando a mídia do Windows…", b * 100 / total)),
                    cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                await mounter.DismountAsync(mounted, CancellationToken.None).ConfigureAwait(false);
            }

            Report(IsoBuildStage.Writing, "Gravando autounattend.xml, scripts e instaladores…");
            var answer = Path.Combine(stage, "autounattend.xml");
            if (File.Exists(answer))
            {
                File.SetAttributes(answer, FileAttributes.Normal);
            }

            var written = await FinalUnattendFileWriter.WriteAsync(request.Unattend, answer, overwrite: true, cancellationToken).ConfigureAwait(false);
            var manifest = await OemPayloadBuilder.BuildAsync(stage, request.Applications, request.Assets, request.SetupCenterExe, request.DriverBackupFolders, operationId,
                new Progress<string>(m => Report(IsoBuildStage.Writing, m)), cancellationToken, request.Files).ConfigureAwait(false);
            if (request.Assets.Any(static a => string.Equals(a.RelativePath, NetFx3FeatureHandler.Script, StringComparison.OrdinalIgnoreCase)))
            {
                Report(IsoBuildStage.Writing, "Copiando o .NET Framework 3.5 da ISO…");
                OemPayloadBuilder.CopyNetFx3Source(stage, cancellationToken);
            }

            Report(IsoBuildStage.Building, "Gerando a ISO com o Oscdimg…");
            var args = OscdimgArguments.Build(stage, tempOutput, label, layout.SupportsBios, layout.SupportsUefi);
            var run = await ProcessRunner.RunAsync(request.OscdimgPath, args, null, TimeSpan.FromHours(2), cancellationToken).ConfigureAwait(false);
            if (run.ExitCode != 0 || !File.Exists(tempOutput))
            {
                var detail = (run.StandardError + "\n" + run.StandardOutput).Trim();
                throw new InvalidOperationException($"O Oscdimg falhou (código {run.ExitCode}). {Tail(detail)}");
            }

            Report(IsoBuildStage.Verifying, "Conferindo a ISO gerada…");
            await VerifyAsync(tempOutput, manifest.Packages.Count > 0, cancellationToken).ConfigureAwait(false);
            var sha = await HashAsync(tempOutput, cancellationToken).ConfigureAwait(false);

            if (File.Exists(output))
            {
                File.SetAttributes(output, FileAttributes.Normal);
                File.Delete(output);
            }

            File.Move(tempOutput, output);
            var size = new FileInfo(output).Length;
            Report(IsoBuildStage.Completed, "ISO gerada.", 100);
            return new IsoBuildResult(output, size, sha, written.Sha256, manifest.Packages.Count, stopwatch.Elapsed);
        }
        catch
        {
            if (File.Exists(tempOutput))
            {
                File.Delete(tempOutput);
            }

            throw;
        }
        finally
        {
            WorkspaceManager.DeleteIfOwned(workspace);
        }
    }

    private async Task VerifyAsync(string iso, bool expectsPayload, CancellationToken ct)
    {
        var mounted = await mounter.MountReadOnlyAsync(iso, ct).ConfigureAwait(false);
        try
        {
            string[] required = expectsPayload
                ? ["setup.exe", "autounattend.xml", Path.Combine(OemPayload.MediaRoot, OemPayload.PackagesManifest), Path.Combine(OemPayload.MediaRoot, OemPayload.SetupCenterExe)]
                : ["setup.exe", "autounattend.xml"];
            var missing = required.Where(r => !File.Exists(Path.Combine(mounted.RootPath, r))).ToList();
            if (missing.Count > 0)
            {
                throw new InvalidOperationException("A ISO gerada não contém: " + string.Join(", ", missing));
            }
        }
        finally
        {
            await mounter.DismountAsync(mounted, CancellationToken.None).ConfigureAwait(false);
        }
    }

    private static async Task<string> HashAsync(string path, CancellationToken ct)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan | FileOptions.Asynchronous);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false));
    }

    private static string Tail(string text) => text.Length <= 400 ? text : "…" + text[^400..];
}
