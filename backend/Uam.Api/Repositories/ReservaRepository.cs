using Microsoft.EntityFrameworkCore;
using Uam.Api.Contracts;
using Uam.Api.Data;
using Uam.Api.Domain;
using Uam.Api.Domain.Repository;

namespace Uam.Api.Repositories;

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

    public async Task<List<ReservaCancelada>> CancelarFuturasDaSalaAsync(int salaId, DateTime agoraLocal, DateTime agoraUtc)
    {
        var hoje = DateOnly.FromDateTime(agoraLocal);
        var hora = TimeOnly.FromDateTime(agoraLocal);
        return await Cancelar(db.Reservas.FromSql($"""
            SELECT * FROM reserva
            WHERE sala_id = {salaId} AND status = 'CONFIRMADA' AND (data > {hoje} OR (data = {hoje} AND hora_inicio > {hora}))
            ORDER BY id FOR UPDATE
            """), agoraUtc);
    }

    public async Task<List<ReservaCancelada>> CancelarFuturasDoProfessorAsync(int professorId, DateTime agoraLocal, DateTime agoraUtc)
    {
        var hoje = DateOnly.FromDateTime(agoraLocal);
        var hora = TimeOnly.FromDateTime(agoraLocal);
        return await Cancelar(db.Reservas.FromSql($"""
            SELECT * FROM reserva
            WHERE professor_id = {professorId} AND status = 'CONFIRMADA' AND (data > {hoje} OR (data = {hoje} AND hora_inicio > {hora}))
            ORDER BY id FOR UPDATE
            """), agoraUtc);
    }

    /// <summary>
    /// A consulta já trava as linhas (FOR UPDATE, em ordem de id; o WHERE é reavaliado depois da espera), então
    /// quem é cancelado é exatamente quem é devolvido para avisar.
    /// </summary>
    private async Task<List<ReservaCancelada>> Cancelar(IQueryable<Reserva> travadas, DateTime agoraUtc)
    {
        var canceladas = await travadas.AsNoTracking()
            .Select(r => new ReservaCancelada(r.Id, r.Nome, r.Data, r.HoraInicio, r.Sala.Nome, r.ProfessorId))
            .ToListAsync();
        if (canceladas.Count == 0)
            return canceladas;

        var ids = canceladas.Select(r => r.Id).ToArray();
        await db.Reservas.Where(r => ids.Contains(r.Id)).CancelarTodas(agoraUtc);
        return canceladas;
    }

    public Task<int> ContarProfessoresDeFuturasDaSalaAsync(int salaId, DateTime agoraLocal) =>
        db.Reservas.Futuras(agoraLocal).Where(r => r.SalaId == salaId).Select(r => r.ProfessorId).Distinct().CountAsync();

    public Task<bool> ExisteTipoAtividadeAsync(int? id) => db.TiposAtividade.AnyAsync(t => t.Id == id);

    public Task<List<TipoAtividadeResponse>> ListarTiposAtividadeAsync() =>
        db.TiposAtividade.OrderBy(t => t.Nome).Select(t => new TipoAtividadeResponse(t.Id, t.Nome)).ToListAsync();

    public void Adicionar(Reserva reserva) => db.Reservas.Add(reserva);
}
