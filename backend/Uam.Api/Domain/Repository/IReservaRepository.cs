using Uam.Api.Contracts;

namespace Uam.Api.Domain.Repository;

public interface IReservaRepository
{
    /// <summary>Até o fim da transação, ninguém mais grava reservas deste professor.</summary>
    Task TravarAgendaProfessorAsync(int professorId);
    Task<Reserva?> TravarAsync(int id);
    Task<Reserva?> ObterComDetalhesAsync(int id);
    Task<List<Reserva>> ListarDoProfessorAsync(int professorId, DateOnly? de, DateOnly? ate, StatusReserva? status, int? salaId);
    Task<List<Reserva>> ListarConfirmadasDaSalaAsync(int salaId, DateOnly? data);
    Task<List<ReservaImpeditiva>> ListarAcimaDaCapacidadeAsync(int salaId, int capacidade, DateTime agoraLocal);
    Task<int> ContarFuturasDaSalaAsync(int salaId, DateTime agoraLocal);
    Task<int> ContarFuturasDoProfessorAsync(int professorId, DateTime agoraLocal);
    Task<List<ReservaCancelada>> CancelarFuturasDaSalaAsync(int salaId, DateTime agoraLocal, DateTime agoraUtc);
    Task<List<ReservaCancelada>> CancelarFuturasDoProfessorAsync(int professorId, DateTime agoraLocal, DateTime agoraUtc);
    /// <summary>Professores distintos das reservas futuras da sala (também avisados na desativação).</summary>
    Task<int> ContarProfessoresDeFuturasDaSalaAsync(int salaId, DateTime agoraLocal);
    Task<bool> ExisteTipoAtividadeAsync(int? id);
    Task<List<TipoAtividadeResponse>> ListarTiposAtividadeAsync();
    void Adicionar(Reserva reserva);
}
