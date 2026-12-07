using Microsoft.EntityFrameworkCore;
using Uam.Api.Data;
using Uam.Api.Domain;
using Uam.Api.Domain.Repository;

namespace Uam.Api.Repositories;

public sealed class NotificacaoRepository(AppDbContext db) : INotificacaoRepository
{
    public void Adicionar(Notificacao notificacao) => db.Notificacoes.Add(notificacao);

    public void Remover(Notificacao notificacao) => db.Notificacoes.Remove(notificacao);

    public async Task<(List<Notificacao> Itens, int Total)> ListarEnviadasAsync(
        int usuarioId, bool somenteNaoLidas, int pagina, int tamanho)
    {
        var query = db.Notificacoes.AsNoTracking().Where(n => n.UsuarioId == usuarioId && n.EnviadaEm != null);
        if (somenteNaoLidas)
            query = query.Where(n => !n.Lida);

        var total = await query.CountAsync();
        var itens = await query.OrderByDescending(n => n.EnviadaEm).ThenByDescending(n => n.Id)
            .Skip((pagina - 1) * tamanho).Take(tamanho).ToListAsync();
        return (itens, total);
    }

    public Task<int> ContarNaoLidasAsync(int usuarioId) =>
        db.Notificacoes.CountAsync(n => n.UsuarioId == usuarioId && n.EnviadaEm != null && !n.Lida);

    public Task<Notificacao?> ObterEnviadaAsync(int id, int usuarioId) =>
        db.Notificacoes.AsNoTracking().SingleOrDefaultAsync(n => n.Id == id && n.UsuarioId == usuarioId && n.EnviadaEm != null);

    public Task<int> MarcarLidaAsync(int id, int usuarioId, DateTime agoraUtc) =>
        db.Notificacoes.Where(n => n.Id == id && n.UsuarioId == usuarioId && n.EnviadaEm != null && !n.Lida)
            .ExecuteUpdateAsync(u => u.SetProperty(n => n.Lida, true).SetProperty(n => n.LidaEm, agoraUtc));

    public Task<int> MarcarTodasLidasAsync(int usuarioId, DateTime agoraUtc) =>
        db.Notificacoes.Where(n => n.UsuarioId == usuarioId && n.EnviadaEm != null && !n.Lida)
            .ExecuteUpdateAsync(u => u.SetProperty(n => n.Lida, true).SetProperty(n => n.LidaEm, agoraUtc));

    public async Task<int> RemoverLembretesPendentesAsync(IReadOnlyCollection<int> inscricaoIds)
    {
        if (inscricaoIds.Count == 0)
            return 0;

        var ids = inscricaoIds.ToArray();
        // Trava em ordem de id (duas cascatas não se travam em ordens opostas); o WHERE é reavaliado depois da espera,
        // então um lembrete que o processador acabou de enviar não é apagado.
        var travados = await db.Database.SqlQuery<int>($"""
            SELECT id AS "Value" FROM notificacao
            WHERE inscricao_id = ANY({ids}) AND enviada_em IS NULL AND tipo IN ('LEMBRETE_24H','LEMBRETE_1H')
            ORDER BY id FOR UPDATE
            """).ToArrayAsync();
        return travados.Length == 0
            ? 0
            : await db.Notificacoes.Where(n => travados.Contains(n.Id) && n.EnviadaEm == null).ExecuteDeleteAsync();
    }

    public async Task<List<Notificacao>> TravarLembretesVencidosAsync(DateTime agoraUtc, int limite) =>
        await db.Notificacoes
            .FromSql($"""
                SELECT * FROM notificacao
                WHERE enviada_em IS NULL AND agendada_para <= {agoraUtc} AND tipo IN ('LEMBRETE_24H','LEMBRETE_1H')
                ORDER BY id LIMIT {limite} FOR UPDATE SKIP LOCKED
                """)
            .Include(n => n.Reserva).ThenInclude(r => r!.Sala)
            .Include(n => n.Inscricao)
            .ToListAsync();
}
