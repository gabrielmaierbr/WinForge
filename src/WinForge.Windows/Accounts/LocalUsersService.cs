using System.Runtime.InteropServices;
using System.Security.Principal;
using WinForge.Application.Network;
using WinForge.Core.Accounts;

namespace WinForge.Windows.Accounts;

/// <summary>Usuários locais e o grupo Administradores (Setup Center, Etapa 7).</summary>
public interface ILocalUsers
{
    Task<IReadOnlyList<LocalUserInfo>> ReadAsync(CancellationToken cancellationToken);

    Task<SystemChangeResult> CreateAsync(string name, string? fullName, string password, bool administrator, CancellationToken cancellationToken);

    Task<SystemChangeResult> SetAdministratorAsync(string name, bool administrator, CancellationToken cancellationToken);

    Task<SystemChangeResult> DeleteAsync(string name, CancellationToken cancellationToken);
}

/// <summary>
/// API de contas do Windows (netapi32): sem processos externos e com a senha só em memória.
/// Grupos pelo SID (Administradores S-1-5-32-544, Usuários S-1-5-32-545), independente do idioma.
/// </summary>
public sealed partial class LocalUsersService : ILocalUsers
{
    private const int FilterNormalAccount = 2;
    private const int UfAccountDisable = 0x2;
    private const int UfScript = 0x1;
    private const int UfNormalAccount = 0x200;
    private const int UfDontExpirePasswd = 0x10000;
    private const int MaxPreferredLength = -1;

    public Task<IReadOnlyList<LocalUserInfo>> ReadAsync(CancellationToken cancellationToken) => Task.Run<IReadOnlyList<LocalUserInfo>>(() =>
    {
        var admins = GroupMembers(GroupName(WellKnownSidType.BuiltinAdministratorsSid));
        var current = Environment.UserName;
        var users = new List<LocalUserInfo>();
        var resume = 0;
        int status;
        do
        {
            status = NetUserEnum(null, 20, FilterNormalAccount, out var buffer, MaxPreferredLength, out var read, out _, ref resume);
            if (status is not 0 and not 234)
            {
                throw new InvalidOperationException(NetError(status));
            }

            try
            {
                for (var i = 0; i < read; i++)
                {
                    var entry = buffer + (i * (3 * IntPtr.Size + 8));
                    var name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(entry)) ?? string.Empty;
                    var fullName = Marshal.PtrToStringUni(Marshal.ReadIntPtr(entry, IntPtr.Size));
                    var flags = Marshal.ReadInt32(entry, 3 * IntPtr.Size);
                    var rid = Marshal.ReadInt32(entry, 3 * IntPtr.Size + 4);
                    if (rid is 501 or 503 or 504)
                    {
                        // Convidado, DefaultAccount e WDAGUtilityAccount: contas internas de sistema.
                        continue;
                    }

                    users.Add(new LocalUserInfo(name, string.IsNullOrWhiteSpace(fullName) ? null : fullName, (flags & UfAccountDisable) == 0,
                        admins.Contains(name), rid == 500, string.Equals(name, current, StringComparison.OrdinalIgnoreCase)));
                }
            }
            finally
            {
                _ = NetApiBufferFree(buffer);
            }
        }
        while (status == 234);

        return [.. users.OrderBy(static u => u.Name, StringComparer.OrdinalIgnoreCase)];
    }, cancellationToken);

    public Task<SystemChangeResult> CreateAsync(string name, string? fullName, string password, bool administrator, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            var namePtr = Marshal.StringToHGlobalUni(name);
            var passwordPtr = Marshal.StringToHGlobalUni(password);
            var info = Marshal.AllocHGlobal(8 * IntPtr.Size);
            try
            {
                // USER_INFO_1: name, password, password_age, priv, home_dir, comment, flags, script_path
                Marshal.WriteIntPtr(info, 0, namePtr);
                Marshal.WriteIntPtr(info, IntPtr.Size, passwordPtr);
                Marshal.WriteInt32(info, 2 * IntPtr.Size, 0);
                Marshal.WriteInt32(info, 2 * IntPtr.Size + 4, 1);
                Marshal.WriteIntPtr(info, 3 * IntPtr.Size, IntPtr.Zero);
                Marshal.WriteIntPtr(info, 4 * IntPtr.Size, IntPtr.Zero);
                Marshal.WriteInt32(info, 5 * IntPtr.Size, UfScript | UfNormalAccount | UfDontExpirePasswd);
                Marshal.WriteIntPtr(info, 6 * IntPtr.Size, IntPtr.Zero);
                var status = NetUserAdd(null, 1, info, out _);
                if (status != 0)
                {
                    return new SystemChangeResult(false, status, NetError(status));
                }
            }
            finally
            {
                Marshal.ZeroFreeGlobalAllocUnicode(passwordPtr);
                Marshal.FreeHGlobal(namePtr);
                Marshal.FreeHGlobal(info);
            }

            if (!string.IsNullOrWhiteSpace(fullName))
            {
                SetFullName(name, fullName.Trim());
            }

            var group = AddMember(GroupName(WellKnownSidType.BuiltinUsersSid), name);
            if (group == 0 && administrator)
            {
                group = AddMember(GroupName(WellKnownSidType.BuiltinAdministratorsSid), name);
            }

            return group is 0 or 1378
                ? new SystemChangeResult(true, 0, administrator ? $"Usuário {name} criado como administrador." : $"Usuário {name} criado.")
                : new SystemChangeResult(false, group, $"Usuário criado, mas não foi possível ajustar os grupos: {NetError(group)}");
        }, cancellationToken);

    public Task<SystemChangeResult> SetAdministratorAsync(string name, bool administrator, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            var group = GroupName(WellKnownSidType.BuiltinAdministratorsSid);
            var status = administrator ? AddMember(group, name) : DelMember(group, name);
            return status is 0 or 1378 or 1377
                ? new SystemChangeResult(true, 0, administrator ? $"{name} agora é administrador." : $"{name} deixou de ser administrador.")
                : new SystemChangeResult(false, status, NetError(status));
        }, cancellationToken);

    public Task<SystemChangeResult> DeleteAsync(string name, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            var status = NetUserDel(null, name);
            return status == 0
                ? new SystemChangeResult(true, 0, $"Usuário {name} excluído. A pasta do perfil, se existir, continua em C:\\Users.")
                : new SystemChangeResult(false, status, NetError(status));
        }, cancellationToken);

    private static string GroupName(WellKnownSidType type)
    {
        var account = new SecurityIdentifier(type, null).Translate(typeof(NTAccount)).Value;
        var slash = account.IndexOf('\\', StringComparison.Ordinal);
        return slash >= 0 ? account[(slash + 1)..] : account;
    }

    private static HashSet<string> GroupMembers(string group)
    {
        var members = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var resume = IntPtr.Zero;
        int status;
        do
        {
            status = NetLocalGroupGetMembers(null, group, 3, out var buffer, MaxPreferredLength, out var read, out _, ref resume);
            if (status is not 0 and not 234)
            {
                break;
            }

            try
            {
                for (var i = 0; i < read; i++)
                {
                    var full = Marshal.PtrToStringUni(Marshal.ReadIntPtr(buffer, i * IntPtr.Size)) ?? string.Empty;
                    var slash = full.IndexOf('\\', StringComparison.Ordinal);
                    // Só membros locais (COMPUTADOR\nome); contas de domínio ficam de fora da comparação.
                    if (slash > 0 && string.Equals(full[..slash], Environment.MachineName, StringComparison.OrdinalIgnoreCase))
                    {
                        members.Add(full[(slash + 1)..]);
                    }
                }
            }
            finally
            {
                _ = NetApiBufferFree(buffer);
            }
        }
        while (status == 234);

        return members;
    }

    private static int AddMember(string group, string user) => ChangeMember(group, user, add: true);

    private static int DelMember(string group, string user) => ChangeMember(group, user, add: false);

    private static int ChangeMember(string group, string user, bool add)
    {
        var namePtr = Marshal.StringToHGlobalUni(user);
        var info = Marshal.AllocHGlobal(IntPtr.Size);
        try
        {
            Marshal.WriteIntPtr(info, namePtr);
            return add ? NetLocalGroupAddMembers(null, group, 3, info, 1) : NetLocalGroupDelMembers(null, group, 3, info, 1);
        }
        finally
        {
            Marshal.FreeHGlobal(info);
            Marshal.FreeHGlobal(namePtr);
        }
    }

    private static void SetFullName(string user, string fullName)
    {
        var namePtr = Marshal.StringToHGlobalUni(fullName);
        var info = Marshal.AllocHGlobal(IntPtr.Size);
        try
        {
            Marshal.WriteIntPtr(info, namePtr);
            _ = NetUserSetInfo(null, user, 1011, info, out _);
        }
        finally
        {
            Marshal.FreeHGlobal(info);
            Marshal.FreeHGlobal(namePtr);
        }
    }

    private static string NetError(int status) => status switch
    {
        2224 => "Já existe um usuário com esse nome.",
        2221 => "Usuário não encontrado.",
        2245 => "A senha não atende à política de senhas deste computador (tamanho ou complexidade).",
        5 => "Sem permissão. O Setup Center precisa rodar como administrador.",
        _ => new System.ComponentModel.Win32Exception(status).Message + $" (código {status})",
    };

    [LibraryImport("netapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int NetUserEnum(string? server, int level, int filter, out IntPtr buffer, int prefMaxLen, out int entriesRead, out int totalEntries, ref int resumeHandle);

    [LibraryImport("netapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int NetUserAdd(string? server, int level, IntPtr buffer, out int parmError);

    [LibraryImport("netapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int NetUserDel(string? server, string user);

    [LibraryImport("netapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int NetUserSetInfo(string? server, string user, int level, IntPtr buffer, out int parmError);

    [LibraryImport("netapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int NetLocalGroupGetMembers(string? server, string group, int level, out IntPtr buffer, int prefMaxLen, out int entriesRead, out int totalEntries, ref IntPtr resumeHandle);

    [LibraryImport("netapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int NetLocalGroupAddMembers(string? server, string group, int level, IntPtr buffer, int count);

    [LibraryImport("netapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int NetLocalGroupDelMembers(string? server, string group, int level, IntPtr buffer, int count);

    [LibraryImport("netapi32.dll")]
    private static partial int NetApiBufferFree(IntPtr buffer);
}
