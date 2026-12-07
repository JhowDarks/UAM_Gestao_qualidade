using Microsoft.Extensions.Options;
using Uam.Api.Domain.Service;

namespace Uam.Api.Background;

/// <summary>
/// Infraestrutura: de tempos em tempos pede ao serviço de notificações que envie os lembretes vencidos.
/// Só usa serviços por escopo; a segurança com mais de uma instância está no serviço (SKIP LOCKED).
/// Para desligar (testes), configure <c>Notificacoes:ProcessadorAtivo=false</c>.
/// </summary>
public sealed class ProcessadorDeLembretes(
    IServiceScopeFactory escopos, IOptions<NotificacoesOptions> opcoes, ILogger<ProcessadorDeLembretes> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken parar)
    {
        var intervalo = TimeSpan.FromSeconds(Math.Max(1, opcoes.Value.IntervaloSegundos));
        using var relogio = new PeriodicTimer(intervalo);
        do
        {
            try
            {
                await using var escopo = escopos.CreateAsyncScope();
                var enviados = await escopo.ServiceProvider.GetRequiredService<INotificacaoService>().ProcessarLembretesAsync();
                if (enviados > 0)
                    log.LogInformation("{Enviados} lembrete(s) enviado(s).", enviados);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Uma falha (banco fora do ar, deadlock) não derruba o processador: tenta de novo no próximo ciclo.
                log.LogError(ex, "Falha ao processar os lembretes.");
            }
        }
        while (await ProximoCicloAsync(relogio, parar));
    }

    private static async Task<bool> ProximoCicloAsync(PeriodicTimer relogio, CancellationToken parar)
    {
        try { return await relogio.WaitForNextTickAsync(parar); }
        catch (OperationCanceledException) { return false; }
    }
}
