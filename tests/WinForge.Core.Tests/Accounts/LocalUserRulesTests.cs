using WinForge.Core.Accounts;

namespace WinForge.Core.Tests.Accounts;

public class LocalUserRulesTests
{
    private static readonly LocalUserInfo Tecnico = new("tecnico", null, true, true, false, true);
    private static readonly LocalUserInfo Maria = new("maria", "Maria", true, true, false, false);
    private static readonly LocalUserInfo Joao = new("joao", null, true, false, false, false);
    private static readonly LocalUserInfo Admin = new("Administrador", null, false, true, true, false);

    [Fact]
    public void RemoverAdmin_UsuarioConectado_Bloqueia() =>
        Assert.NotNull(LocalUserRules.CanRemoveAdministrator([Tecnico, Maria], Tecnico));

    [Fact]
    public void RemoverAdmin_OutroComAdminRestante_Permite() =>
        Assert.Null(LocalUserRules.CanRemoveAdministrator([Tecnico, Maria], Maria));

    [Fact]
    public void RemoverAdmin_UltimoAtivo_Bloqueia()
    {
        var tecnico = Tecnico with { IsCurrentUser = false };
        Assert.NotNull(LocalUserRules.CanRemoveAdministrator([tecnico, Joao, Admin], tecnico));
    }

    [Fact]
    public void Excluir_ContaInterna_Bloqueia() =>
        Assert.NotNull(LocalUserRules.CanDelete([Tecnico, Admin], Admin));

    [Fact]
    public void Excluir_UsuarioComum_Permite() =>
        Assert.Null(LocalUserRules.CanDelete([Tecnico, Joao], Joao));

    [Fact]
    public void Novo_NomeRepetido_Erro() =>
        Assert.Contains("Já existe um usuário com esse nome.", LocalUserRules.ValidateNew([Joao], "JOAO", "x", "x"));

    [Fact]
    public void Novo_ConfirmacaoDiferente_Erro() =>
        Assert.Contains("A confirmação não confere com a senha.", LocalUserRules.ValidateNew([], "ana", "a", "b"));

    [Fact]
    public void Novo_Valido_SemErros() =>
        Assert.Empty(LocalUserRules.ValidateNew([Joao], "ana", "S3nha!", "S3nha!"));
}
