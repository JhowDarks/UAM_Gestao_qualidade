using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Uam.Api.Auth;
using Uam.Api.Contracts;
using Uam.Api.Domain.Service;

namespace Uam.Api.Controllers;

/// <summary>RF29–RF31: avisos dentro do sistema. Qualquer perfil autenticado, sempre só os do próprio usuário.</summary>
[ApiController]
[Route("api/notificacoes")]
[Authorize]
public class NotificacoesController(INotificacaoService notificacoes) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PaginaResponse<NotificacaoResponse>>> Listar(
        [FromQuery] bool somenteNaoLidas = false, [FromQuery] int pagina = 1, [FromQuery] int tamanho = 20) =>
        Resposta(await notificacoes.ListarAsync(User.UsuarioId(), somenteNaoLidas, pagina, tamanho));

    [HttpGet("contagem")]
    public async Task<ContagemNaoLidasResponse> Contar() => await notificacoes.ContarNaoLidasAsync(User.UsuarioId());

    [HttpPost("{id:int}/lida")]
    public async Task<ActionResult<NotificacaoResponse>> MarcarLida(int id) =>
        Resposta(await notificacoes.MarcarLidaAsync(id, User.UsuarioId()));

    [HttpPost("lidas")]
    public async Task<MarcadasResponse> MarcarTodasLidas() => await notificacoes.MarcarTodasLidasAsync(User.UsuarioId());
}
