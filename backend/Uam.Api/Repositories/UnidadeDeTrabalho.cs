using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Uam.Api.Data;
using Uam.Api.Domain.Repository;

namespace Uam.Api.Repositories;

public sealed class UnidadeDeTrabalho(AppDbContext db) : IUnidadeDeTrabalho
{
    public async Task<ITransacao> IniciarTransacaoAsync(IsolationLevel? nivel = null) =>
        new Transacao(nivel is null ? await db.Database.BeginTransactionAsync() : await db.Database.BeginTransactionAsync(nivel.Value));

    public async Task<FalhaGravacao> SalvarAsync(params FalhaGravacao[] tratar)
    {
        try
        {
            await db.SaveChangesAsync();
            return FalhaGravacao.Nenhuma;
        }
        catch (Exception ex) when (Classificar(ex) is { } falha && tratar.Contains(falha))
        {
            return falha;
        }
    }

    private static FalhaGravacao? Classificar(Exception ex) => ex switch
    {
        DbUpdateConcurrencyException => FalhaGravacao.Concorrencia,
        DbUpdateException e when e.IsEmailDuplicado() => FalhaGravacao.EmailDuplicado,
        DbUpdateException e when e.IsNomeSalaDuplicado() => FalhaGravacao.NomeSalaDuplicado,
        DbUpdateException e when e.IsConflitoDeSala() => FalhaGravacao.ConflitoSala,
        DbUpdateException e when e.IsConflitoDeProfessor() => FalhaGravacao.ConflitoProfessor,
        DbUpdateException e when e.IsInscricaoDuplicada() => FalhaGravacao.InscricaoDuplicada,
        DbUpdateException e when e.IsPedidoSenhaDuplicado() => FalhaGravacao.PedidoSenhaDuplicado,
        _ when ex.IsDeadlock() => FalhaGravacao.Deadlock,
        _ => null,
    };

    private sealed class Transacao(IDbContextTransaction inner) : ITransacao
    {
        public Task CommitAsync() => inner.CommitAsync();
        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}
