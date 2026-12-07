using Uam.Api.Contracts;
using Uam.Api.Domain;
using Uam.Api.Repositories;
using Uam.Api.Domain.Repository;
using Uam.Api.Domain.Service;

namespace Uam.Api.Services;

/// <summary>RF02: análise das solicitações de perfil.</summary>
public sealed class SolicitacaoService(
    ISolicitacaoRepository solicitacoes, IUsuarioRepository usuarios, IUnidadeDeTrabalho unidade) : ISolicitacaoService
{
    public Task<List<SolicitacaoResponse>> ListarAsync(StatusSolicitacao? status) => solicitacoes.ListarAsync(status);

    public async Task<Erro?> AnalisarAsync(int id, StatusSolicitacao decisao, string? justificativa, int analistaId)
    {
        // Serializa com a exclusão e a edição do usuário: tudo é lido depois da trava.
        await using var transacao = await unidade.IniciarTransacaoAsync();
        await usuarios.TravarEdicaoAsync();

        var solicitacao = await solicitacoes.ObterComUsuarioAsync(id);
        if (solicitacao is null)
            return Erro.NaoEncontrado("Solicitação não encontrada.");
        if (solicitacao.Usuario.Status == StatusUsuario.EXCLUIDO)
            return Erro.Conflito("A conta foi excluída e não pode mais ser alterada.");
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

        if (await unidade.SalvarAsync(FalhaGravacao.Concorrencia) == FalhaGravacao.Concorrencia)
            return JaAnalisada;
        await transacao.CommitAsync();
        return null;
    }

    private static readonly Erro JaAnalisada = Erro.Conflito("Solicitação já analisada.");
}
