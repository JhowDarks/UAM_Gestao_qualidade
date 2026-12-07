using Microsoft.EntityFrameworkCore;
using Uam.Api.Contracts;
using Uam.Api.Data;
using Uam.Api.Domain;
using Uam.Api.Domain.Repository;

namespace Uam.Api.Repositories;

public sealed class SolicitacaoRepository(AppDbContext db) : ISolicitacaoRepository
{
    public async Task<List<SolicitacaoResponse>> ListarAsync(StatusSolicitacao? status)
    {
        // A pendente de uma conta excluída não pode mais ser analisada; as já analisadas ficam no histórico.
        var query = db.Solicitacoes.AsNoTracking()
            .Where(s => s.Status != StatusSolicitacao.PENDENTE || s.Usuario.Status != StatusUsuario.EXCLUIDO);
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
