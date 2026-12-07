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

/// <summary>Lista leve (id e nome) dos professores ativos, para o filtro das reservas disponíveis.</summary>
[ApiController]
[Route("api/professores")]
[Authorize]
public class ProfessoresController(IUsuarioService usuarios) : ControllerBase
{
    [HttpGet]
    public Task<List<ProfessorResumoResponse>> Listar() => usuarios.ListarProfessoresAsync();
}
