using CommunityToolkit.Mvvm.ComponentModel;
using WinForge.Core.Drivers;
using WinForge.Windows.Recovery;

namespace WinForge.SetupCenter.Services;

/// <summary>
/// Cria um ponto de restauração antes da primeira alteração da sessão (drivers, rede, nome, domínio, sistema).
/// Uma vez criado (ou se já existe um recente), não cria de novo. Se falhar, a alteração segue e o motivo fica visível.
/// </summary>
public sealed partial class RestorePointGuard(IRestorePoints points) : ObservableObject
{
    private bool _done;

    [ObservableProperty]
    private bool _isEnabled = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEnableProtection))]
    private RestorePointResult? _last;

    [ObservableProperty]
    private string _statusText = "Nenhum ainda nesta sessão. Será criado antes da primeira alteração";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEnableProtection))]
    private bool _isBusy;

    /// <summary>Falhou (provavelmente Proteção do Sistema desligada): o usuário pode ligá-la.</summary>
    public bool CanEnableProtection => !IsBusy && Last?.Outcome == RestorePointOutcome.Failed;

    /// <summary>Antes de alterar: nulo quando nada foi tentado (desligado ou já feito).</summary>
    public async Task<RestorePointResult?> EnsureAsync(string reason)
    {
        if (!IsEnabled || _done || IsBusy)
        {
            return null;
        }

        IsBusy = true;
        StatusText = "Criando ponto de restauração…";
        try
        {
            RestorePointResult result;
            try
            {
                result = await points.CreateAsync($"WinForge: antes de {reason}", CancellationToken.None).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or System.ComponentModel.Win32Exception or System.IO.IOException)
            {
                result = new RestorePointResult(RestorePointOutcome.Failed, ex.Message);
            }

            Show(result, reason);
            _done = result.Outcome != RestorePointOutcome.Failed;
            return result;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Liga a Proteção do Sistema (pedido explícito) e tenta criar o ponto em seguida.</summary>
    public async Task EnableProtectionAsync()
    {
        IsBusy = true;
        StatusText = "Ligando a Proteção do Sistema…";
        try
        {
            RestorePointResult enabled;
            try
            {
                enabled = await points.EnableProtectionAsync(CancellationToken.None).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or System.ComponentModel.Win32Exception or System.IO.IOException)
            {
                enabled = new RestorePointResult(RestorePointOutcome.Failed, ex.Message);
            }

            if (enabled.Outcome == RestorePointOutcome.Failed)
            {
                Show(enabled, null);
                return;
            }
        }
        finally
        {
            IsBusy = false;
        }

        _done = false;
        await EnsureAsync("alterações do Setup Center").ConfigureAwait(true);
    }

    private void Show(RestorePointResult result, string? reason)
    {
        Last = result;
        StatusText = result.Outcome switch
        {
            RestorePointOutcome.Created => $"Criado às {DateTime.Now:HH:mm}" + (reason is null ? string.Empty : $", antes de {reason}"),
            RestorePointOutcome.Recent => "Já existe um ponto recente (o Windows cria no máximo um a cada 24 horas)",
            _ => "Não foi criado: " + (result.Message ?? "erro desconhecido") + ". A Proteção do Sistema pode estar desligada",
        };
    }
}
