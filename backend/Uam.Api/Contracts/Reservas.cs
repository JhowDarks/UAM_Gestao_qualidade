using System.ComponentModel.DataAnnotations;
using Uam.Api.Domain;

namespace Uam.Api.Contracts;

public record TipoAtividadeResponse(int Id, string Nome);

public record ReservaRequest(
    [Required, StringLength(100), SemCaractereNulo] string Nome,
    [Display(Name = "Descrição"), Required, StringLength(1000), SemCaractereNulo] string Descricao,
    [Required] int? TipoAtividadeId,
    [Required] int? SalaId,
    [Required] DateOnly? Data,
    [Required] TimeOnly? HoraInicio,
    [Required] TimeOnly? HoraFim,
    [Display(Name = "Limite de participantes"), Required] int? LimiteParticipantes,
    // Usado só na alteração: mesmo controle de edição concorrente de salas e usuários.
    DateTime? AtualizadoEm = null);

public record ReservaResponse(
    int Id, string Nome, string Descricao, int TipoAtividadeId, string TipoAtividade, int SalaId, string Sala,
    int ProfessorId, string Professor, DateOnly Data, TimeOnly HoraInicio, TimeOnly HoraFim, int LimiteParticipantes,
    StatusReserva Status, bool Iniciada, bool Encerrada, DateTime CriadoEm, DateTime AtualizadoEm, DateTime? CanceladaEm,
    bool SalaAtiva, int Inscritos = 0)
{
    /// <summary>Exige Sala, Professor e TipoAtividade carregados.</summary>
    public static ReservaResponse De(Reserva r, DateTime agoraLocal, int inscritos = 0) => new(
        r.Id, r.Nome, r.Descricao, r.TipoAtividadeId, r.TipoAtividade.Nome, r.SalaId, r.Sala.Nome,
        r.ProfessorId, r.Professor.Nome, r.Data, r.HoraInicio, r.HoraFim, r.LimiteParticipantes,
        r.Status, r.Iniciada(agoraLocal), r.Encerrada(agoraLocal), r.CriadoEm, r.AtualizadoEm, r.CanceladaEm,
        r.Sala.Ativa, inscritos);
}

/// <summary>Quantas reservas a ação (desativar sala, inativar ou rebaixar professor) cancelaria.</summary>
public record DesativacaoResponse(int ReservasFuturas, int InscritosAtivos = 0, int ProfessoresAvisados = 0);

public record ReservaImpeditiva(int Id, string Nome, DateOnly Data, TimeOnly HoraInicio, int LimiteParticipantes);

public record UsuarioAtualizadoResponse(
    int Id, string Nome, string Email, Perfil Perfil, StatusUsuario Status, DateTime CriadoEm, DateTime AtualizadoEm,
    int ReservasCanceladas, int InscricoesCanceladas = 0)
    : UsuarioResponse(Id, Nome, Email, Perfil, Status, CriadoEm, AtualizadoEm);

public record SalaDesativadaResponse(
    int Id, string Nome, int TipoSalaId, string TipoSala, int Capacidade, string Localizacao, bool Ativa,
    DateTime CriadoEm, DateTime AtualizadoEm, int ReservasCanceladas, int InscricoesCanceladas = 0)
    : SalaResponse(Id, Nome, TipoSalaId, TipoSala, Capacidade, Localizacao, Ativa, CriadoEm, AtualizadoEm);
