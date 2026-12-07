using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Uam.Api.Auth;
using Uam.Api.Contracts;
using Uam.Api.Domain;
using Uam.Api.Services;
using Uam.Api.Domain.Service;

namespace Uam.Api.Controllers;

/// <summary>RF11–RF17 e RF34.</summary>
[ApiController]
[Route("api/reservas")]
[Authorize]
public class ReservasController(IReservaService reservas) : ApiControllerBase
{
    [HttpPost]
    [Authorize(Roles = Perfis.Professor)]
    public async Task<ActionResult<ReservaResponse>> Criar(ReservaRequest request)
    {
        var resultado = await reservas.CriarAsync(request, User.UsuarioId());
        return resultado.Erro is { } erro
            ? Problema(erro)
            : CreatedAtAction(nameof(Obter), new { id = resultado.Valor!.Id }, resultado.Valor);
    }

    /// <summary>RF15.</summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = Perfis.Professor)]
    public async Task<ActionResult<ReservaResponse>> Alterar(int id, ReservaRequest request) =>
        Resposta(await reservas.AlterarAsync(id, request, User.UsuarioId()));

    /// <summary>RF16: o professor cancela as próprias e o administrador qualquer uma.</summary>
    [HttpPost("{id:int}/cancelar")]
    [Authorize(Roles = $"{Perfis.Professor},{Perfis.Admin}")]
    public async Task<ActionResult<ReservaResponse>> Cancelar(int id, [FromBody] MotivoRequest? corpo = null) =>
        Resposta(await reservas.CancelarAsync(id, User.UsuarioId(), User.IsInRole(Perfis.Admin), corpo?.Motivo));

    [HttpGet("{id:int}")]
    [Authorize(Roles = $"{Perfis.Professor},{Perfis.Admin}")]
    public async Task<ActionResult<ReservaResponse>> Obter(int id) => Resposta(await reservas.ObterAsync(id));

    /// <summary>RF17 e RF34.</summary>
    [HttpGet("minhas")]
    [Authorize(Roles = Perfis.Professor)]
    public async Task<ActionResult<List<ReservaResponse>>> Minhas(
        [FromQuery] DateOnly? de, [FromQuery] DateOnly? ate,
        [FromQuery] StatusReserva? status, [FromQuery] int? salaId) =>
        Resposta(await reservas.MinhasAsync(User.UsuarioId(), de, ate, status, salaId));
}

/// <summary>Lista fixa de tipos de atividade.</summary>
[ApiController]
[Route("api/tipos-atividade")]
[Authorize]
public class TiposAtividadeController(IReservaService reservas) : ControllerBase
{
    [HttpGet]
    public Task<List<TipoAtividadeResponse>> Listar() => reservas.ListarTiposAtividadeAsync();
}
