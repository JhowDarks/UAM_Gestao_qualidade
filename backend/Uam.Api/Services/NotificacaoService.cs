using System.Data;
using Uam.Api.Contracts;
using Uam.Api.Domain;
using Uam.Api.Domain.Repository;
using Uam.Api.Domain.Service;

namespace Uam.Api.Services;

/// <summary>RF29–RF31 (leitura pelo usuário e processamento dos lembretes). Quem cria os avisos são os serviços das ações.</summary>
public sealed class NotificacaoService(INotificacaoRepository notificacoes, IUnidadeDeTrabalho unidade, Relogio relogio)
    : INotificacaoService
{
    private const int PaginaMaxima = 100_000;
    private const int LoteDoProcessador = 200;

    public async Task<Resultado<PaginaResponse<NotificacaoResponse>>> ListarAsync(
        int usuarioId, bool somenteNaoLidas, int pagina, int tamanho)
    {
        if (pagina < 1)
            return Erro.Invalido("A página deve ser maior que zero.");
        if (pagina > PaginaMaxima)
            return Erro.Invalido($"A página deve ser no máximo {PaginaMaxima}.");
        if (tamanho is < 1 or > 100)
            return Erro.Invalido("O tamanho da página deve estar entre 1 e 100.");

        var (itens, total) = await notificacoes.ListarEnviadasAsync(usuarioId, somenteNaoLidas, pagina, tamanho);
        return new PaginaResponse<NotificacaoResponse>(itens.Select(NotificacaoResponse.De).ToList(), total, pagina, tamanho);
    }

    public async Task<ContagemNaoLidasResponse> ContarNaoLidasAsync(int usuarioId) =>
        new(await notificacoes.ContarNaoLidasAsync(usuarioId));

    /// <summary>Repetir não muda nada. De outro usuário (ou ainda não enviada) é "não encontrada".</summary>
    public async Task<Resultado<NotificacaoResponse>> MarcarLidaAsync(int id, int usuarioId)
    {
        if (await notificacoes.ObterEnviadaAsync(id, usuarioId) is null)
            return NaoEncontrada;

        await notificacoes.MarcarLidaAsync(id, usuarioId, relogio.AgoraUtc);
        var atual = await notificacoes.ObterEnviadaAsync(id, usuarioId);
        return atual is null ? NaoEncontrada : NotificacaoResponse.De(atual);
    }

    public async Task<MarcadasResponse> MarcarTodasLidasAsync(int usuarioId) =>
        new(await notificacoes.MarcarTodasLidasAsync(usuarioId, relogio.AgoraUtc));

    /// <summary>
    /// Pega as linhas com SKIP LOCKED: com mais de uma instância, cada lembrete é enviado uma vez só.
    /// Lembrete de reserva cancelada, inscrição cancelada ou atividade já iniciada é descartado, não enviado.
    /// </summary>
    public async Task<int> ProcessarLembretesAsync()
    {
        var enviados = 0;
        while (true)
        {
            await using var transacao = await unidade.IniciarTransacaoAsync(IsolationLevel.ReadCommitted);
            var agoraUtc = relogio.AgoraUtc;
            var agoraLocal = relogio.AgoraLocal;
            var lote = await notificacoes.TravarLembretesVencidosAsync(agoraUtc, LoteDoProcessador);
            foreach (var n in lote)
            {
                var r = n.Reserva;
                if (r is null || n.Inscricao is null || r.Status != StatusReserva.CONFIRMADA
                    || n.Inscricao.Status != StatusInscricao.ATIVA || r.Iniciada(agoraLocal))
                {
                    notificacoes.Remover(n);
                    continue;
                }

                // A mensagem é montada agora: reflete a sala atual, mesmo que tenha mudado depois da inscrição.
                n.Mensagem = Avisos.Lembrete(n.Tipo, r.Nome, r.Data, r.HoraInicio, r.Sala.Nome);
                n.EnviadaEm = agoraUtc;
                enviados++;
            }
            await unidade.SalvarAsync();
            await transacao.CommitAsync();

            if (lote.Count < LoteDoProcessador)
                return enviados;
        }
    }

    private static readonly Erro NaoEncontrada = Erro.NaoEncontrado("Notificação não encontrada.");
}
