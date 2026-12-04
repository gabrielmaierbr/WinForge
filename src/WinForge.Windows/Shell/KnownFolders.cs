using System.Runtime.InteropServices;

namespace WinForge.Windows.Shell;

/// <summary>Pastas conhecidas do Windows que o .NET não expõe (ex.: Downloads, que o usuário pode ter movido).</summary>
public static partial class KnownFolders
{
    private static readonly Guid DownloadsId = new("374DE290-123F-4565-9164-39C4925E467B");

    /// <summary>Pasta Downloads do usuário atual, ou nada se o Windows não informar.</summary>
    public static string? Downloads()
    {
        if (SHGetKnownFolderPath(DownloadsId, 0, IntPtr.Zero, out var pointer) != 0)
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUni(pointer);
        }
        finally
        {
            Marshal.FreeCoTaskMem(pointer);
        }
    }

    [LibraryImport("shell32.dll")]
    private static partial int SHGetKnownFolderPath(in Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);
}
