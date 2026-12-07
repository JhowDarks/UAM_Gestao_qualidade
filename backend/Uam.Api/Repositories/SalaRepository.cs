using Microsoft.EntityFrameworkCore;
using Uam.Api.Contracts;
using Uam.Api.Data;
using Uam.Api.Domain;
using Uam.Api.Domain.Repository;

namespace Uam.Api.Repositories;

public sealed class SalaRepository(AppDbContext db) : ISalaRepository
{
    public Task<List<Sala>> ListarAsync(string? nome, int? tipoSalaId, int? capacidadeMinima, bool? ativa, bool somenteAtivas)
    {
        var query = db.Salas.AsNoTracking().Include(s => s.TipoSala).AsQueryable();
        if (somenteAtivas)
            query = query.Where(s => s.Ativa);
        else if (ativa is not null)
            query = query.Where(s => s.Ativa == ativa);

        if (!string.IsNullOrWhiteSpace(nome))
        {
            var termo = nome.Trim().ToLower();
            query = query.Where(s => s.Nome.ToLower().Contains(termo));
        }
        if (tipoSalaId is not null)
            query = query.Where(s => s.TipoSalaId == tipoSalaId);
        if (capacidadeMinima is not null)
            query = query.Where(s => s.Capacidade >= capacidadeMinima);

        return query.OrderBy(s => s.Nome).ThenBy(s => s.Id).ToListAsync();
    }

    public Task<List<Sala>> ListarDisponiveisAsync(
        DateOnly dia, TimeOnly inicio, TimeOnly fim, int? tipoSalaId, int? capacidadeMinima, int? ignorarReservaId)
    {
        // ignorarReservaId: na alteração, a própria reserva não ocupa a sala.
        var ocupadas = db.Reservas.Ocupando(dia, inicio, fim).Where(r => r.Id != ignorarReservaId);
        var query = db.Salas.AsNoTracking().Include(s => s.TipoSala)
            .Where(s => s.Ativa && !ocupadas.Any(r => r.SalaId == s.Id));
        if (tipoSalaId is not null)
            query = query.Where(s => s.TipoSalaId == tipoSalaId);
        if (capacidadeMinima is not null)
            query = query.Where(s => s.Capacidade >= capacidadeMinima);

        return query.OrderBy(s => s.Nome).ThenBy(s => s.Id).ToListAsync();
    }

    public Task<Sala?> ObterSemRastreioAsync(int id) =>
        db.Salas.AsNoTracking().Include(s => s.TipoSala).SingleOrDefaultAsync(s => s.Id == id);

    public Task<Sala?> ObterRastreadaAsync(int id) =>
        db.Salas.Include(s => s.TipoSala).SingleOrDefaultAsync(s => s.Id == id);

    public Task<bool> ExisteAsync(int id) => db.Salas.AnyAsync(s => s.Id == id);

    public Task<bool> ExisteVisivelAsync(int id, bool incluirInativas) =>
        db.Salas.AnyAsync(s => s.Id == id && (s.Ativa || incluirInativas));

    public Task<bool> EstaAtivaAsync(int id) => db.Salas.AnyAsync(s => s.Id == id && s.Ativa);

    public Task TravarAsync(int id) =>
        db.Database.ExecuteSqlAsync($"SELECT 1 FROM sala WHERE id = {id} FOR NO KEY UPDATE");

    // A mesma linha é atualizada na desativação e na mudança de capacidade, que assim esperam esta transação.
    public async Task<Sala?> TravarEObterAsync(int id) =>
        (await db.Salas.FromSql($"SELECT * FROM sala WHERE id = {id} FOR NO KEY UPDATE").ToListAsync()).SingleOrDefault();

    public Task<TipoSala?> ObterTipoAsync(int? id) => db.TiposSala.SingleOrDefaultAsync(t => t.Id == id);

    public Task<bool> ExisteNomeAsync(string nomeMinusculo, int ignorarId) =>
        db.Salas.AnyAsync(s => s.Id != ignorarId && s.Nome.ToLower() == nomeMinusculo);

    public void Adicionar(Sala sala) => db.Salas.Add(sala);

    public async Task<bool> DefinirSituacaoAsync(int id, bool ativa, DateTime agora) =>
        await db.Salas.Where(s => s.Id == id && s.Ativa != ativa)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.Ativa, ativa).SetProperty(s => s.AtualizadoEm, agora)) > 0;

    public Task<List<TipoSalaResponse>> ListarTiposAsync() =>
        db.TiposSala.OrderBy(t => t.Nome).Select(t => new TipoSalaResponse(t.Id, t.Nome)).ToListAsync();
}
