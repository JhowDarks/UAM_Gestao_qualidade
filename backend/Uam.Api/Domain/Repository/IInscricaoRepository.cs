using Uam.Api.Contracts;

namespace Uam.Api.Domain.Repository;

public interface IInscricaoRepository
{
    /// <summary>
    /// Até o fim da transação, ninguém mais grava inscrições nem reservas deste usuário (como professor).
    /// Ordem das travas: agenda do professor, este, sala, reserva.
    /// </summary>
    Task TravarDoUsuarioAsync(int usuarioId);
    void Adicionar(Inscricao inscricao);
    Task<Inscricao?> ObterRastreadaAsync(int id);
    Task<Inscricao?> ObterComDetalhesAsync(int id);
    Task<int> ContarAtivasAsync(int reservaId);
    Task<Dictionary<int, int>> ContarAtivasPorReservaAsync(IReadOnlyCollection<int> reservaIds);
    Task<bool> ExisteAtivaAsync(int reservaId, int usuarioId);
    /// <summary>Atividade confirmada do usuário (inscrição ativa ou reserva dele como professor) que sobrepõe o período.</summary>
    Task<ConflitoHorario?> ObterConflitoAsync(int usuarioId, DateOnly data, TimeOnly inicio, TimeOnly fim, int? ignorarReservaId);
    /// <summary>Só as inscrições ativas em outras reservas (para o professor que cria ou altera uma reserva).</summary>
    Task<ConflitoHorario?> ObterConflitoComoInscritoAsync(int usuarioId, DateOnly data, TimeOnly inicio, TimeOnly fim);
    Task<List<Inscricao>> ListarDoUsuarioAsync(int usuarioId, DateOnly? de, DateOnly? ate, StatusInscricao? status);
    Task<List<Inscricao>> ListarAtivasDaReservaAsync(int reservaId);
    Task<(List<ReservaDisponivelResponse> Itens, int Total)> ListarDisponiveisAsync(
        int usuarioId, DateOnly? de, DateOnly? ate, int? tipoAtividadeId, int? professorId, bool somenteComVagas,
        int pagina, int tamanho, DateTime agoraLocal);
    Task<List<InscricaoCancelada>> CancelarAtivasDaReservaAsync(int reservaId, DateTime agoraUtc);
    /// <summary>Roda DEPOIS de cancelar as reservas: pega inclusive inscrições gravadas enquanto o cancelamento esperava.</summary>
    Task<List<InscricaoCancelada>> CancelarAtivasDeReservasCanceladasDaSalaAsync(int salaId, DateTime agoraUtc);
    Task<List<InscricaoCancelada>> CancelarAtivasDeReservasCanceladasDoProfessorAsync(int professorId, DateTime agoraUtc);
    Task<List<InscricaoCancelada>> CancelarFuturasDoUsuarioAsync(int usuarioId, DateTime agoraLocal, DateTime agoraUtc);
    /// <summary>Inscritos ativos nas reservas futuras da sala (os que a desativação cancelaria e avisaria).</summary>
    Task<int> ContarAtivasDeReservasFuturasDaSalaAsync(int salaId, DateTime agoraLocal);
    Task<int> ContarAtivasDeReservasFuturasDoProfessorAsync(int professorId, DateTime agoraLocal);
    /// <summary>Inscrições do próprio usuário que <see cref="CancelarFuturasDoUsuarioAsync"/> cancelaria.</summary>
    Task<int> ContarFuturasDoUsuarioAsync(int usuarioId, DateTime agoraLocal);
}
