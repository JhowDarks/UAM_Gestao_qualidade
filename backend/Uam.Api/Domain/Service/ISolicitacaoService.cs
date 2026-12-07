using Uam.Api.Contracts;
using Uam.Api.Services;

namespace Uam.Api.Domain.Service;

public interface ISolicitacaoService
{
    Task<List<SolicitacaoResponse>> ListarAsync(StatusSolicitacao? status);
    Task<Erro?> AnalisarAsync(int id, StatusSolicitacao decisao, string? justificativa, int analistaId);
}
