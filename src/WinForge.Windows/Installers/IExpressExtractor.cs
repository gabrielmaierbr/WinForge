using System.Runtime.InteropServices;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Installers;

/// <summary>
/// Extrai pacotes IExpress (ex.: <c>directx_Jun2010_redist.exe</c>) SEM executá-los: lê o recurso
/// <c>CABINET</c> do .exe como dados e descompacta com o <c>expand.exe</c> do Windows.
/// </summary>
public static partial class IExpressExtractor
{
    private const uint LoadAsDataFile = 0x00000002 | 0x00000020;
    private const int RtRcData = 10;
    private const long MaxCabinetBytes = 1L << 30;

    /// <summary>Devolve os bytes do CAB embutido, ou nulo se o arquivo não for IExpress.</summary>
    public static byte[]? ReadCabinet(string exePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exePath);
        var module = LoadLibraryExW(exePath, IntPtr.Zero, LoadAsDataFile);
        if (module == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var resource = FindResourceW(module, "CABINET", RtRcData);
            if (resource == IntPtr.Zero)
            {
                return null;
            }

            var size = SizeofResource(module, resource);
            var pointer = LockResource(LoadResource(module, resource));
            if (pointer == IntPtr.Zero || size < 4 || size > MaxCabinetBytes)
            {
                return null;
            }

            var bytes = new byte[size];
            Marshal.Copy(pointer, bytes, 0, (int)size);
            return bytes is [(byte)'M', (byte)'S', (byte)'C', (byte)'F', ..] ? bytes : null;
        }
        finally
        {
            FreeLibrary(module);
        }
    }

    /// <summary>Extrai todo o conteúdo para <paramref name="targetFolder"/> (recriada). Lança se não for IExpress.</summary>
    public static async Task ExtractAsync(string exePath, string targetFolder, CancellationToken cancellationToken)
    {
        var cabinet = ReadCabinet(exePath) ?? throw new InvalidOperationException("O arquivo não é um pacote IExpress (sem recurso CABINET).");
        if (Directory.Exists(targetFolder))
        {
            Directory.Delete(targetFolder, recursive: true);
        }

        Directory.CreateDirectory(targetFolder);
        var cabPath = Path.Combine(Path.GetTempPath(), $"winforge-{Guid.NewGuid():N}.cab");
        try
        {
            await File.WriteAllBytesAsync(cabPath, cabinet, cancellationToken).ConfigureAwait(false);
            var result = await ProcessRunner.RunAsync(
                Path.Combine(Environment.SystemDirectory, "expand.exe"),
                [cabPath, "-F:*", targetFolder],
                null,
                TimeSpan.FromMinutes(10),
                cancellationToken).ConfigureAwait(false);
            if (result.ExitCode != 0 || !Directory.EnumerateFiles(targetFolder).Any())
            {
                throw new InvalidOperationException($"expand.exe falhou (código {result.ExitCode}).");
            }
        }
        finally
        {
            File.Delete(cabPath);
        }
    }

    [LibraryImport("kernel32.dll", EntryPoint = "LoadLibraryExW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial IntPtr LoadLibraryExW(string path, IntPtr file, uint flags);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool FreeLibrary(IntPtr module);

    [LibraryImport("kernel32.dll", EntryPoint = "FindResourceW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindResourceW(IntPtr module, string name, nint type);

    [LibraryImport("kernel32.dll")]
    private static partial uint SizeofResource(IntPtr module, IntPtr resource);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr LoadResource(IntPtr module, IntPtr resource);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr LockResource(IntPtr data);
}
