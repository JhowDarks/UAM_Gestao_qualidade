using Microsoft.EntityFrameworkCore;
using Uam.Api.Contracts;
using Uam.Api.Data;
using Uam.Api.Domain;

namespace Uam.Api.Repositories;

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
    Task<int> CancelarFuturasDaSalaAsync(int salaId, DateTime agoraLocal, DateTime agoraUtc);
    Task<int> CancelarFuturasDoProfessorAsync(int professorId, DateTime agoraLocal, DateTime agoraUtc);
    Task<bool> ExisteTipoAtividadeAsync(int? id);
    Task<List<TipoAtividadeResponse>> ListarTiposAtividadeAsync();
    void Adicionar(Reserva reserva);
}

public sealed class ReservaRepository(AppDbContext db) : IReservaRepository
{
    public Task TravarAgendaProfessorAsync(int professorId) => db.TravarAgendaProfessor(professorId);

    public async Task<Reserva?> TravarAsync(int id) =>
        (await db.Reservas.FromSql($"SELECT * FROM reserva WHERE id = {id} FOR UPDATE").ToListAsync()).SingleOrDefault();

    public Task<Reserva?> ObterComDetalhesAsync(int id) =>
        db.Reservas.ComDetalhes().SingleOrDefaultAsync(r => r.Id == id);

    public Task<List<Reserva>> ListarDoProfessorAsync(
        int professorId, DateOnly? de, DateOnly? ate, StatusReserva? status, int? salaId)
    {
        var query = db.Reservas.ComDetalhes().Where(r => r.ProfessorId == professorId);
        if (de is not null)
            query = query.Where(r => r.Data >= de);
        if (ate is not null)
            query = query.Where(r => r.Data <= ate);
        if (status is not null)
            query = query.Where(r => r.Status == status);
        if (salaId is not null)
            query = query.Where(r => r.SalaId == salaId);

        return query.OrderBy(r => r.Data).ThenBy(r => r.HoraInicio).ThenBy(r => r.Id).ToListAsync();
    }

    public Task<List<Reserva>> ListarConfirmadasDaSalaAsync(int salaId, DateOnly? data) =>
        db.Reservas.ComDetalhes()
            .Where(r => r.SalaId == salaId && r.Data == data && r.Status == StatusReserva.CONFIRMADA)
            .OrderBy(r => r.HoraInicio)
            .ToListAsync();

    public Task<List<ReservaImpeditiva>> ListarAcimaDaCapacidadeAsync(int salaId, int capacidade, DateTime agoraLocal) =>
        db.Reservas.Futuras(agoraLocal)
            .Where(r => r.SalaId == salaId && r.LimiteParticipantes > capacidade)
            .OrderBy(r => r.Data).ThenBy(r => r.HoraInicio)
            .Select(r => new ReservaImpeditiva(r.Id, r.Nome, r.Data, r.HoraInicio, r.LimiteParticipantes))
            .ToListAsync();

    public Task<int> ContarFuturasDaSalaAsync(int salaId, DateTime agoraLocal) =>
        db.Reservas.Futuras(agoraLocal).CountAsync(r => r.SalaId == salaId);

    public Task<int> ContarFuturasDoProfessorAsync(int professorId, DateTime agoraLocal) =>
        db.Reservas.Futuras(agoraLocal).CountAsync(r => r.ProfessorId == professorId);

    public Task<int> CancelarFuturasDaSalaAsync(int salaId, DateTime agoraLocal, DateTime agoraUtc) =>
        db.Reservas.Futuras(agoraLocal).Where(r => r.SalaId == salaId).CancelarTodas(agoraUtc);

    public Task<int> CancelarFuturasDoProfessorAsync(int professorId, DateTime agoraLocal, DateTime agoraUtc) =>
        db.Reservas.Futuras(agoraLocal).Where(r => r.ProfessorId == professorId).CancelarTodas(agoraUtc);

    public Task<bool> ExisteTipoAtividadeAsync(int? id) => db.TiposAtividade.AnyAsync(t => t.Id == id);

    public Task<List<TipoAtividadeResponse>> ListarTiposAtividadeAsync() =>
        db.TiposAtividade.OrderBy(t => t.Nome).Select(t => new TipoAtividadeResponse(t.Id, t.Nome)).ToListAsync();

    public void Adicionar(Reserva reserva) => db.Reservas.Add(reserva);
}
