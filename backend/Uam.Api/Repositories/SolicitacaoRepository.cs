using Microsoft.EntityFrameworkCore;
using Uam.Api.Contracts;
using Uam.Api.Data;
using Uam.Api.Domain;

namespace Uam.Api.Repositories;

public interface ISolicitacaoRepository
{
    Task<List<SolicitacaoResponse>> ListarAsync(StatusSolicitacao? status);
    Task<SolicitacaoPerfil?> ObterComUsuarioAsync(int id);
}

public sealed class SolicitacaoRepository(AppDbContext db) : ISolicitacaoRepository
{
    public async Task<List<SolicitacaoResponse>> ListarAsync(StatusSolicitacao? status)
    {
        var query = db.Solicitacoes.AsNoTracking();
        if (status is not null)
            query = query.Where(s => s.Status == status);

        return await query
            .OrderByDescending(s => s.SolicitadoEm)
            .Select(s => new SolicitacaoResponse(
                s.Id, s.UsuarioId, s.Usuario.Nome, s.Usuario.Email, s.PerfilSolicitado, s.Status,
                s.Justificativa, s.SolicitadoEm, s.AnalisadoEm, s.AnalisadoPor != null ? s.AnalisadoPor.Nome : null))
            .ToListAsync();
    }

    public Task<SolicitacaoPerfil?> ObterComUsuarioAsync(int id) =>
        db.Solicitacoes.Include(s => s.Usuario).SingleOrDefaultAsync(s => s.Id == id);
}
