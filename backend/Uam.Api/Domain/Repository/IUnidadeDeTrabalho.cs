using System.Data;

namespace Uam.Api.Domain.Repository;

/// <summary>Gravação e transações. O serviço decide o escopo; o banco continua escondido aqui.</summary>
public interface IUnidadeDeTrabalho
{
    Task<ITransacao> IniciarTransacaoAsync(IsolationLevel? nivel = null);

    /// <summary>Grava; só as falhas em <paramref name="tratar"/> viram retorno, as demais continuam sendo exceção.</summary>
    Task<FalhaGravacao> SalvarAsync(params FalhaGravacao[] tratar);
}
