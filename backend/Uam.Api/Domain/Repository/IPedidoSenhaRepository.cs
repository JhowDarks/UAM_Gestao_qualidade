using Uam.Api.Contracts;

namespace Uam.Api.Domain.Repository;

public interface IPedidoSenhaRepository
{
    void Adicionar(PedidoRecuperacaoSenha pedido);
    Task<bool> ExistePendenteAsync(int usuarioId);
    /// <summary>Pendentes de contas não excluídas, mais antigos primeiro.</summary>
    Task<List<PedidoSenhaResponse>> ListarPendentesAsync();
    Task AtenderPendentesAsync(int usuarioId, int atendidoPorId, DateTime agoraUtc);
}
