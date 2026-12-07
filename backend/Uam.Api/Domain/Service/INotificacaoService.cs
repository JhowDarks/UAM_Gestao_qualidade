using Uam.Api.Contracts;
using Uam.Api.Services;

namespace Uam.Api.Domain.Service;

public interface INotificacaoService
{
    Task<Resultado<PaginaResponse<NotificacaoResponse>>> ListarAsync(int usuarioId, bool somenteNaoLidas, int pagina, int tamanho);
    Task<ContagemNaoLidasResponse> ContarNaoLidasAsync(int usuarioId);
    Task<Resultado<NotificacaoResponse>> MarcarLidaAsync(int id, int usuarioId);
    Task<MarcadasResponse> MarcarTodasLidasAsync(int usuarioId);
    /// <summary>Envia os lembretes vencidos e descarta os de atividade já iniciada; devolve quantos foram enviados.</summary>
    Task<int> ProcessarLembretesAsync();
}
