using Uam.Api.Contracts;
using Uam.Api.Domain;
using Uam.Api.Repositories;

namespace Uam.Api.Services;

public interface ISolicitacaoService
{
    Task<List<SolicitacaoResponse>> ListarAsync(StatusSolicitacao? status);
    Task<Erro?> AnalisarAsync(int id, StatusSolicitacao decisao, string? justificativa, int analistaId);
}

/// <summary>RF02: análise das solicitações de perfil.</summary>
public sealed class SolicitacaoService(ISolicitacaoRepository solicitacoes, IUnidadeDeTrabalho unidade) : ISolicitacaoService
{
    public Task<List<SolicitacaoResponse>> ListarAsync(StatusSolicitacao? status) => solicitacoes.ListarAsync(status);

    public async Task<Erro?> AnalisarAsync(int id, StatusSolicitacao decisao, string? justificativa, int analistaId)
    {
        var solicitacao = await solicitacoes.ObterComUsuarioAsync(id);
        if (solicitacao is null)
            return Erro.NaoEncontrado("Solicitação não encontrada.");
        if (solicitacao.Status != StatusSolicitacao.PENDENTE)
            return JaAnalisada;

        var agora = DateTime.UtcNow;
        solicitacao.Status = decisao;
        solicitacao.Justificativa = string.IsNullOrWhiteSpace(justificativa) ? null : justificativa.Trim();
        solicitacao.AnalisadoPorId = analistaId;
        solicitacao.AnalisadoEm = agora;

        if (decisao == StatusSolicitacao.APROVADA)
        {
            solicitacao.Usuario.Perfil = solicitacao.PerfilSolicitado;
            solicitacao.Usuario.AtualizadoEm = agora;
        }

        return await unidade.SalvarAsync(FalhaGravacao.Concorrencia) == FalhaGravacao.Concorrencia ? JaAnalisada : null;
    }

    private static readonly Erro JaAnalisada = Erro.Conflito("Solicitação já analisada.");
}
