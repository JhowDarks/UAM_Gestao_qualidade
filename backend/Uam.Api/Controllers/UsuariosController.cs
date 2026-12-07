using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Uam.Api.Auth;
using Uam.Api.Contracts;
using Uam.Api.Domain;
using Uam.Api.Services;
using Uam.Api.Domain.Service;

namespace Uam.Api.Controllers;

/// <summary>RF04: consulta e gerenciamento de usuários.</summary>
[ApiController]
[Route("api/usuarios")]
[Authorize(Roles = Perfis.Admin)]
public class UsuariosController(IUsuarioService usuarios) : ApiControllerBase
{
    [HttpGet]
    public Task<List<UsuarioResponse>> Listar(
        [FromQuery, SemCaractereNulo] string? busca, [FromQuery] Perfil? perfil, [FromQuery] StatusUsuario? status) =>
        usuarios.ListarAsync(busca, perfil, status);

    /// <summary>RF26: pedidos de nova senha ainda não atendidos.</summary>
    [HttpGet("pedidos-senha")]
    public Task<List<PedidoSenhaResponse>> ListarPedidosSenha() => usuarios.ListarPedidosSenhaAsync();

    [HttpPut("{id:int}/senha")]
    public async Task<IActionResult> DefinirSenha(int id, DefinirSenhaRequest request) =>
        SemConteudo(await usuarios.DefinirSenhaAsync(id, request.NovaSenha, User.UsuarioId()));

    /// <summary>Para a confirmação antes de excluir.</summary>
    [HttpGet("{id:int}/exclusao")]
    public async Task<ActionResult<ExclusaoResponse>> PreverExclusao(int id) =>
        Resposta(await usuarios.PreverExclusaoAsync(id));

    [HttpDelete("{id:int}")]
    public async Task<ActionResult<ExclusaoResponse>> Excluir(int id) =>
        Resposta(await usuarios.ExcluirAsync(id, User.UsuarioId()));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<UsuarioResponse>> Obter(int id) => Resposta(await usuarios.ObterAsync(id));

    /// <summary>Para a confirmação antes de inativar ou mudar o perfil de um professor.</summary>
    [HttpGet("{id:int}/desativacao")]
    public async Task<ActionResult<DesativacaoResponse>> PreverDesativacao(int id) =>
        Resposta(await usuarios.PreverDesativacaoAsync(id));

    [HttpPut("{id:int}")]
    public async Task<ActionResult<UsuarioAtualizadoResponse>> Atualizar(int id, AtualizarUsuarioRequest request) =>
        Resposta(await usuarios.AtualizarAsync(id, request, User.UsuarioId()));
}
