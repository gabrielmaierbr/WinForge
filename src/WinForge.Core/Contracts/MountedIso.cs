namespace WinForge.Core.Contracts;

/// <summary>ISO montada. <see cref="MountedByWinForge"/> falso = já estava montada por terceiros: não desmontar.</summary>
public sealed record MountedIso(string ImagePath, string RootPath, bool MountedByWinForge);
