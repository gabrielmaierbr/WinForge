namespace WinForge.Deployment.Build;

public sealed record IsoBuildResult(string OutputFile, long SizeBytes, string Sha256, string UnattendSha256, int Packages, TimeSpan Duration);
