using Microsoft.EntityFrameworkCore;
using Uam.Api.Contracts;
using Uam.Api.Data;
using Uam.Api.Domain;
using Uam.Api.Domain.Repository;

namespace Uam.Api.Repositories;

public sealed class InscricaoRepository(AppDbContext db) : IInscricaoRepository
{
    public Task TravarDoUsuarioAsync(int usuarioId) => db.TravarInscricoesDoUsuario(usuarioId);

    public void Adicionar(Inscricao inscricao) => db.Inscricoes.Add(inscricao);

    public Task<Inscricao?> ObterRastreadaAsync(int id) =>
        db.Inscricoes.Include(i => i.Reserva).SingleOrDefaultAsync(i => i.Id == id);

    public Task<Inscricao?> ObterComDetalhesAsync(int id) =>
        db.Inscricoes.ComDetalhes().SingleOrDefaultAsync(i => i.Id == id);

    public Task<int> ContarAtivasAsync(int reservaId) =>
        db.Inscricoes.CountAsync(i => i.ReservaId == reservaId && i.Status == StatusInscricao.ATIVA);

    public async Task<Dictionary<int, int>> ContarAtivasPorReservaAsync(IReadOnlyCollection<int> reservaIds) =>
        await db.Inscricoes.Where(i => i.Status == StatusInscricao.ATIVA && reservaIds.Contains(i.ReservaId))
            .GroupBy(i => i.ReservaId)
            .Select(g => new { g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Total);

    public Task<bool> ExisteAtivaAsync(int reservaId, int usuarioId) =>
        db.Inscricoes.AnyAsync(i => i.ReservaId == reservaId && i.UsuarioId == usuarioId && i.Status == StatusInscricao.ATIVA);

    public async Task<ConflitoHorario?> ObterConflitoAsync(
        int usuarioId, DateOnly data, TimeOnly inicio, TimeOnly fim, int? ignorarReservaId) =>
        await ObterConflitoComoInscritoAsync(usuarioId, data, inicio, fim, ignorarReservaId)
        ?? await db.Reservas
            .Ocupando(data, inicio, fim)
            .Where(r => r.ProfessorId == usuarioId && (ignorarReservaId == null || r.Id != ignorarReservaId))
            .OrderBy(r => r.Id)
            .Select(r => new ConflitoHorario(r.Nome, r.Data, r.HoraInicio, r.HoraFim, true))
            .FirstOrDefaultAsync();

    public Task<ConflitoHorario?> ObterConflitoComoInscritoAsync(int usuarioId, DateOnly data, TimeOnly inicio, TimeOnly fim) =>
        ObterConflitoComoInscritoAsync(usuarioId, data, inicio, fim, null);

    private Task<ConflitoHorario?> ObterConflitoComoInscritoAsync(
        int usuarioId, DateOnly data, TimeOnly inicio, TimeOnly fim, int? ignorarReservaId) =>
        db.Inscricoes
            .Where(i => i.UsuarioId == usuarioId && i.Status == StatusInscricao.ATIVA
                && (ignorarReservaId == null || i.ReservaId != ignorarReservaId))
            .Select(i => i.Reserva)
            .Ocupando(data, inicio, fim)
            .OrderBy(r => r.Id)
            .Select(r => new ConflitoHorario(r.Nome, r.Data, r.HoraInicio, r.HoraFim, false))
            .FirstOrDefaultAsync();

    public Task<List<Inscricao>> ListarDoUsuarioAsync(int usuarioId, DateOnly? de, DateOnly? ate, StatusInscricao? status)
    {
        var query = db.Inscricoes.ComDetalhes().Where(i => i.UsuarioId == usuarioId);
        if (de is not null)
            query = query.Where(i => i.Reserva.Data >= de);
        if (ate is not null)
            query = query.Where(i => i.Reserva.Data <= ate);
        if (status is not null)
            query = query.Where(i => i.Status == status);

        return query.OrderBy(i => i.Reserva.Data).ThenBy(i => i.Reserva.HoraInicio).ThenBy(i => i.Id).ToListAsync();
    }

    public Task<List<Inscricao>> ListarAtivasDaReservaAsync(int reservaId) =>
        db.Inscricoes.AsNoTracking().Include(i => i.Usuario)
            .Where(i => i.ReservaId == reservaId && i.Status == StatusInscricao.ATIVA)
            .OrderBy(i => i.InscritoEm).ThenBy(i => i.Id)
            .ToListAsync();

    public async Task<(List<ReservaDisponivelResponse> Itens, int Total)> ListarDisponiveisAsync(
        int usuarioId, DateOnly? de, DateOnly? ate, int? tipoAtividadeId, int? professorId, bool somenteComVagas,
        int pagina, int tamanho, DateTime agoraLocal)
    {
        var query = db.Reservas.AsNoTracking().Futuras(agoraLocal);
        if (de is not null)
            query = query.Where(r => r.Data >= de);
        if (ate is not null)
            query = query.Where(r => r.Data <= ate);
        if (tipoAtividadeId is not null)
            query = query.Where(r => r.TipoAtividadeId == tipoAtividadeId);
        if (professorId is not null)
            query = query.Where(r => r.ProfessorId == professorId);
        if (somenteComVagas)
            query = query.Where(r => db.Inscricoes.Count(i => i.ReservaId == r.Id && i.Status == StatusInscricao.ATIVA) < r.LimiteParticipantes);

        var total = await query.CountAsync();
        var itens = await query
            .OrderBy(r => r.Data).ThenBy(r => r.HoraInicio).ThenBy(r => r.Id)
            .Skip((pagina - 1) * tamanho).Take(tamanho)
            .Select(r => new
            {
                r,
                Tipo = r.TipoAtividade.Nome,
                Sala = r.Sala.Nome,
                Professor = r.Professor.Nome,
                Inscritos = db.Inscricoes.Count(i => i.ReservaId == r.Id && i.Status == StatusInscricao.ATIVA),
                MinhaId = db.Inscricoes
                    .Where(i => i.ReservaId == r.Id && i.UsuarioId == usuarioId && i.Status == StatusInscricao.ATIVA)
                    .Select(i => (int?)i.Id).FirstOrDefault(),
            })
            .ToListAsync();

        return (itens.Select(x =>
        {
            var vagas = Math.Max(0, x.r.LimiteParticipantes - x.Inscritos);
            return new ReservaDisponivelResponse(
                x.r.Id, x.r.Nome, x.r.Descricao, x.r.TipoAtividadeId, x.Tipo, x.r.SalaId, x.Sala,
                x.r.ProfessorId, x.Professor, x.r.Data, x.r.HoraInicio, x.r.HoraFim,
                x.r.LimiteParticipantes, x.Inscritos, vagas, vagas == 0, x.MinhaId is not null, x.MinhaId,
                x.r.ProfessorId == usuarioId);
        }).ToList(), total);
    }

    /// <summary>
    /// Trava as inscrições ativas da consulta em ordem de id e só então as cancela. O UPDATE em massa sozinho
    /// trava na ordem em que o plano varre a tabela; duas cascatas em ordens diferentes poderiam se travar.
    /// </summary>
    private async Task<List<InscricaoCancelada>> Cancelar(IQueryable<Inscricao> inscricoes, DateTime agoraUtc)
    {
        var candidatas = await inscricoes.Where(i => i.Status == StatusInscricao.ATIVA)
            .Select(i => i.Id).OrderBy(id => id).ToArrayAsync();
        if (candidatas.Length == 0)
            return [];

        // O WHERE é reavaliado depois da espera: só voltam as que continuam ativas (quem se desinscreveu nesse meio
        // tempo não é cancelado de novo nem avisado).
        var ids = await db.Database.SqlQuery<int>($"""
            SELECT id AS "Value" FROM inscricao WHERE id = ANY({candidatas}) AND status = 'ATIVA' ORDER BY id FOR UPDATE
            """).ToArrayAsync();
        if (ids.Length == 0)
            return [];

        var canceladas = await db.Inscricoes.AsNoTracking().Where(i => ids.Contains(i.Id))
            .OrderBy(i => i.Id)
            .Select(i => new InscricaoCancelada(
                i.Id, i.UsuarioId, i.ReservaId, i.Reserva.Nome, i.Reserva.Data, i.Reserva.HoraInicio, i.Reserva.Sala.Nome))
            .ToListAsync();
        await db.Inscricoes.Where(i => ids.Contains(i.Id) && i.Status == StatusInscricao.ATIVA)
            .ExecuteUpdateAsync(u => u
                .SetProperty(i => i.Status, StatusInscricao.CANCELADA)
                .SetProperty(i => i.CanceladaEm, agoraUtc));
        return canceladas;
    }

    public Task<List<InscricaoCancelada>> CancelarAtivasDaReservaAsync(int reservaId, DateTime agoraUtc) =>
        Cancelar(db.Inscricoes.Where(i => i.ReservaId == reservaId), agoraUtc);

    public Task<List<InscricaoCancelada>> CancelarAtivasDeReservasCanceladasDaSalaAsync(int salaId, DateTime agoraUtc) =>
        Cancelar(db.Inscricoes.Where(i => i.Reserva.SalaId == salaId && i.Reserva.Status == StatusReserva.CANCELADA), agoraUtc);

    public Task<List<InscricaoCancelada>> CancelarAtivasDeReservasCanceladasDoProfessorAsync(int professorId, DateTime agoraUtc) =>
        Cancelar(db.Inscricoes.Where(i => i.Reserva.ProfessorId == professorId && i.Reserva.Status == StatusReserva.CANCELADA), agoraUtc);

    public Task<List<InscricaoCancelada>> CancelarFuturasDoUsuarioAsync(int usuarioId, DateTime agoraLocal, DateTime agoraUtc)
    {
        var hoje = DateOnly.FromDateTime(agoraLocal);
        var hora = TimeOnly.FromDateTime(agoraLocal);
        return Cancelar(db.Inscricoes.Where(i => i.UsuarioId == usuarioId
            && (i.Reserva.Data > hoje || (i.Reserva.Data == hoje && i.Reserva.HoraInicio > hora))), agoraUtc);
    }

    public Task<int> ContarAtivasDeReservasFuturasDaSalaAsync(int salaId, DateTime agoraLocal) =>
        db.Inscricoes.CountAsync(i => i.Status == StatusInscricao.ATIVA
            && db.Reservas.Futuras(agoraLocal).Any(r => r.Id == i.ReservaId && r.SalaId == salaId));

    public Task<int> ContarAtivasDeReservasFuturasDoProfessorAsync(int professorId, DateTime agoraLocal) =>
        db.Inscricoes.CountAsync(i => i.Status == StatusInscricao.ATIVA
            && db.Reservas.Futuras(agoraLocal).Any(r => r.Id == i.ReservaId && r.ProfessorId == professorId));

    public Task<int> ContarFuturasDoUsuarioAsync(int usuarioId, DateTime agoraLocal) =>
        db.Inscricoes.CountAsync(i => i.UsuarioId == usuarioId && i.Status == StatusInscricao.ATIVA
            && db.Reservas.Futuras(agoraLocal).Any(r => r.Id == i.ReservaId));
}
