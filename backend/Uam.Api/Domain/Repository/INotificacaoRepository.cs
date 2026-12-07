using Uam.Api.Domain;

namespace Uam.Api.Domain.Repository;

public interface INotificacaoRepository
{
    void Adicionar(Notificacao notificacao);
    /// <summary>Só as enviadas do usuário, mais novas primeiro.</summary>
    Task<(List<Notificacao> Itens, int Total)> ListarEnviadasAsync(int usuarioId, bool somenteNaoLidas, int pagina, int tamanho);
    Task<int> ContarNaoLidasAsync(int usuarioId);
    /// <summary>Somente leitura; nula se não existe, não foi enviada ou é de outro usuário.</summary>
    Task<Notificacao?> ObterEnviadaAsync(int id, int usuarioId);
    /// <summary>UPDATE condicional (só as não lidas); devolve quantas mudaram.</summary>
    Task<int> MarcarLidaAsync(int id, int usuarioId, DateTime agoraUtc);
    Task<int> MarcarTodasLidasAsync(int usuarioId, DateTime agoraUtc);
    /// <summary>Apaga os lembretes ainda não enviados das inscrições (travando as linhas em ordem de id).</summary>
    Task<int> RemoverLembretesPendentesAsync(IReadOnlyCollection<int> inscricaoIds);
    /// <summary>
    /// Lembretes vencidos e não enviados, travados (FOR UPDATE SKIP LOCKED) até o fim da transação, com a reserva
    /// (e a sala) e a inscrição carregadas. Outra instância não pega as mesmas linhas.
    /// </summary>
    Task<List<Notificacao>> TravarLembretesVencidosAsync(DateTime agoraUtc, int limite);
    void Remover(Notificacao notificacao);
}
