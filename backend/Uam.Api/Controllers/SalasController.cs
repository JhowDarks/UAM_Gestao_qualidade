using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Uam.Api.Domain;
using Uam.Api.Contracts;
using Uam.Api.Services;
using Uam.Api.Domain.Service;

namespace Uam.Api.Controllers;

/// <summary>RF06–RF10, RF18 e RF32: salas. Consulta para qualquer usuário logado; alterações só para o administrador.</summary>
[ApiController]
[Route("api/salas")]
[Authorize]
public class SalasController(ISalaService salas) : ApiControllerBase
{
    [HttpGet]
    public Task<List<SalaResponse>> Listar(
        [FromQuery, SemCaractereNulo] string? nome, [FromQuery] int? tipoSalaId,
        [FromQuery] int? capacidadeMinima, [FromQuery] bool? ativa) =>
        salas.ListarAsync(nome, tipoSalaId, capacidadeMinima, ativa, User.IsInRole(Perfis.Admin));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SalaResponse>> Obter(int id) =>
        Resposta(await salas.ObterAsync(id, User.IsInRole(Perfis.Admin)));

    /// <summary>RF10: salas ativas sem reserva confirmada no período.</summary>
    [HttpGet("disponibilidade")]
    [Authorize(Roles = $"{Perfis.Professor},{Perfis.Admin}")]
    public async Task<ActionResult<List<SalaResponse>>> Disponibilidade(
        [FromQuery, Required] DateOnly? data, [FromQuery, Required] TimeOnly? horaInicio,
        [FromQuery, Required] TimeOnly? horaFim, [FromQuery] int? tipoSalaId,
        [FromQuery] int? capacidadeMinima, [FromQuery] int? ignorarReservaId) =>
        Resposta(await salas.DisponibilidadeAsync(
            data!.Value, horaInicio!.Value, horaFim!.Value, tipoSalaId, capacidadeMinima, ignorarReservaId));

    /// <summary>RF18: reservas confirmadas da sala na data.</summary>
    [HttpGet("{id:int}/agenda")]
    [Authorize(Roles = $"{Perfis.Professor},{Perfis.Admin}")]
    public async Task<ActionResult<List<ReservaResponse>>> Agenda(int id, [FromQuery, Required] DateOnly? data) =>
        Resposta(await salas.AgendaAsync(id, data, User.IsInRole(Perfis.Admin)));

    /// <summary>Quantas reservas a desativação cancelaria agora (para a confirmação na tela).</summary>
    [HttpGet("{id:int}/desativacao")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<DesativacaoResponse>> PreverDesativacao(int id) =>
        Resposta(await salas.PreverDesativacaoAsync(id));

    [HttpPost]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<SalaResponse>> Cadastrar(SalaRequest request)
    {
        var resultado = await salas.CadastrarAsync(request);
        return resultado.Erro is { } erro
            ? Problema(erro)
            : CreatedAtAction(nameof(Obter), new { id = resultado.Valor!.Id }, resultado.Valor);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<SalaResponse>> Alterar(int id, SalaRequest request) =>
        Resposta(await salas.AlterarAsync(id, request));

    [HttpPost("{id:int}/desativar")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<SalaDesativadaResponse>> Desativar(int id, [FromBody] MotivoRequest? corpo = null) =>
        Resposta(await salas.DesativarAsync(id, corpo?.Motivo));

    [HttpPost("{id:int}/reativar")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<SalaResponse>> Reativar(int id) => Resposta(await salas.ReativarAsync(id));
}

/// <summary>Lista fixa de tipos de sala.</summary>
[ApiController]
[Route("api/tipos-sala")]
[Authorize]
public class TiposSalaController(ISalaService salas) : ControllerBase
{
    [HttpGet]
    public Task<List<TipoSalaResponse>> Listar() => salas.ListarTiposAsync();
}
