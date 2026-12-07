using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Uam.Api.Data;

namespace Uam.Api.Repositories;

/// <summary>Falhas de gravação que os serviços sabem traduzir em regra de negócio.</summary>
public enum FalhaGravacao
{
    Nenhuma,
    Concorrencia,
    EmailDuplicado,
    NomeSalaDuplicado,
    ConflitoSala,
    ConflitoProfessor,
    Deadlock,
}

public interface ITransacao : IAsyncDisposable
{
    Task CommitAsync();
}

/// <summary>Gravação e transações. O serviço decide o escopo; o banco continua escondido aqui.</summary>
public interface IUnidadeDeTrabalho
{
    Task<ITransacao> IniciarTransacaoAsync(IsolationLevel? nivel = null);

    /// <summary>Grava; só as falhas em <paramref name="tratar"/> viram retorno, as demais continuam sendo exceção.</summary>
    Task<FalhaGravacao> SalvarAsync(params FalhaGravacao[] tratar);
}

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
        _ when ex.IsDeadlock() => FalhaGravacao.Deadlock,
        _ => null,
    };

    private sealed class Transacao(IDbContextTransaction inner) : ITransacao
    {
        public Task CommitAsync() => inner.CommitAsync();
        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}
