using Uam.Api.Domain;

namespace Uam.Api.Contracts;

public record InscricaoResponse(
    int Id, int ReservaId, string ReservaNome, string TipoAtividade, string Sala, string Professor,
    DateOnly Data, TimeOnly HoraInicio, TimeOnly HoraFim, StatusReserva ReservaStatus,
    StatusInscricao Status, DateTime InscritoEm, DateTime? CanceladaEm, bool PodeCancelar, DateTime CancelavelAte)
{
    /// <summary>Exige Reserva (com Sala, Professor e TipoAtividade) carregada.</summary>
    public static InscricaoResponse De(Inscricao i, DateTime agoraLocal)
    {
        var r = i.Reserva;
        var limite = r.Data.ToDateTime(r.HoraInicio) - Inscricao.PrazoCancelamento;
        return new(i.Id, r.Id, r.Nome, r.TipoAtividade.Nome, r.Sala.Nome, r.Professor.Nome,
            r.Data, r.HoraInicio, r.HoraFim, r.Status, i.Status, i.InscritoEm, i.CanceladaEm,
            i.Status == StatusInscricao.ATIVA && agoraLocal <= limite, limite);
    }
}

public record ReservaDisponivelResponse(
    int Id, string Nome, string Descricao, int TipoAtividadeId, string TipoAtividade, int SalaId, string Sala,
    int ProfessorId, string Professor, DateOnly Data, TimeOnly HoraInicio, TimeOnly HoraFim,
    int LimiteParticipantes, int Inscritos, int Vagas, bool Lotada, bool Inscrito, int? InscricaoId, bool Responsavel);

public record PaginaResponse<T>(List<T> Itens, int Total, int Pagina, int Tamanho);

public record ProfessorResumoResponse(int Id, string Nome);

public record ParticipanteResponse(int InscricaoId, int UsuarioId, string Nome, string Email, Perfil Perfil, DateTime InscritoEm);

public record ParticipantesResponse(
    int ReservaId, int LimiteParticipantes, int Total, int Vagas, List<ParticipanteResponse> Participantes);

/// <summary>Atividade do usuário que se sobrepõe ao horário pedido.</summary>
public record ConflitoHorario(string Nome, DateOnly Data, TimeOnly HoraInicio, TimeOnly HoraFim, bool ComoProfessor);
