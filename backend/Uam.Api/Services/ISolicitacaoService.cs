using Uam.Api.Contracts;
using Uam.Api.Domain;

namespace Uam.Api.Services;

public interface ISolicitacaoService
{
    Task<List<SolicitacaoResponse>> ListarAsync(StatusSolicitacao? status);
    Task<Erro?> AnalisarAsync(int id, StatusSolicitacao decisao, string? justificativa, int analistaId);
}
