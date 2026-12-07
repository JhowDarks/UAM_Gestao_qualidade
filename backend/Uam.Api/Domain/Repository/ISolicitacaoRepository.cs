using Uam.Api.Contracts;

namespace Uam.Api.Domain.Repository;

public interface ISolicitacaoRepository
{
    Task<List<SolicitacaoResponse>> ListarAsync(StatusSolicitacao? status);
    Task<SolicitacaoPerfil?> ObterComUsuarioAsync(int id);
}
