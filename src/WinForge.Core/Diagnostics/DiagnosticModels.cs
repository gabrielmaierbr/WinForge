namespace WinForge.Core.Diagnostics;

/// <summary>Resultado de cada leitura do diagnóstico (docs/05). Campo ausente nunca vira zero.</summary>
public enum ProbeStatus
{
    Available,
    Unavailable,
    AccessDenied,
    Timeout,
    Error,
}

public enum DiagnosticGroup
{
    System,
    Hardware,
    Storage,
    Network,
    Security,
    Licensing,
    Devices,
    Reboot,
}

/// <summary>Um item lido. <see cref="Value"/> já vem formatado para exibição (ou a mensagem de erro).</summary>
public sealed record DiagnosticItem(
    string Id,
    DiagnosticGroup Group,
    string Label,
    ProbeStatus Status,
    string? Value,
    bool IsIdentifier = false);

public sealed record BitLockerVolumeInfo(
    string MountPoint,
    string VolumeType,
    string VolumeStatus,
    string ProtectionStatus,
    int? EncryptionPercentage,
    string? EncryptionMethod);

/// <summary>Estado do BitLocker (somente leitura) e preferência de criptografia automática.</summary>
/// <param name="AutomaticEncryptionPrevented">Valor de <c>PreventDeviceEncryption</c>; nulo quando não definido.</param>
/// <param name="PolicyManaged">Há política de BitLocker (GPO/MDM) em <c>Policies\Microsoft\FVE</c>.</param>
public sealed record BitLockerSnapshot(
    ProbeStatus Status,
    IReadOnlyList<BitLockerVolumeInfo> Volumes,
    bool? AutomaticEncryptionPrevented,
    bool PolicyManaged,
    string? Message)
{
    public static BitLockerSnapshot NotCollected(ProbeStatus status, string? message) => new(status, [], null, false, message);
}

public sealed record DiagnosticsSnapshot(
    DateTime CollectedUtc,
    IReadOnlyList<DiagnosticItem> Items,
    BitLockerSnapshot BitLocker)
{
    public DiagnosticItem? Find(string id) => Items.FirstOrDefault(i => i.Id == id);
}
