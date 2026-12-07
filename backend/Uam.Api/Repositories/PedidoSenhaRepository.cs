using Microsoft.EntityFrameworkCore;
using Uam.Api.Contracts;
using Uam.Api.Data;
using Uam.Api.Domain;
using Uam.Api.Domain.Repository;

namespace Uam.Api.Repositories;

public sealed class PedidoSenhaRepository(AppDbContext db) : IPedidoSenhaRepository
{
    public void Adicionar(PedidoRecuperacaoSenha pedido) => db.PedidosRecuperacaoSenha.Add(pedido);

    public Task<bool> ExistePendenteAsync(int usuarioId) =>
        db.PedidosRecuperacaoSenha.AnyAsync(p => p.UsuarioId == usuarioId && p.AtendidoEm == null);

    public Task<List<PedidoSenhaResponse>> ListarPendentesAsync() =>
        db.PedidosRecuperacaoSenha.AsNoTracking()
            .Where(p => p.AtendidoEm == null && p.Usuario.Status != StatusUsuario.EXCLUIDO)
            .OrderBy(p => p.SolicitadoEm).ThenBy(p => p.Id)
            .Select(p => new PedidoSenhaResponse(
                p.Id, p.UsuarioId, p.Usuario.Nome, p.Usuario.Email, p.Usuario.Perfil, p.Usuario.Status, p.SolicitadoEm))
            .ToListAsync();

    public Task AtenderPendentesAsync(int usuarioId, int atendidoPorId, DateTime agoraUtc) =>
        db.PedidosRecuperacaoSenha.Where(p => p.UsuarioId == usuarioId && p.AtendidoEm == null)
            .ExecuteUpdateAsync(u => u
                .SetProperty(p => p.AtendidoEm, agoraUtc)
                .SetProperty(p => p.AtendidoPorId, atendidoPorId));
}
