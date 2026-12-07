using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Uam.Api.Auth;
using Uam.Api.Contracts;
using Uam.Api.Domain;
using Uam.Api.Domain.Service;

namespace Uam.Api.Controllers;

/// <summary>RF19–RF25 e RF33: inscrições em reservas (aluno e professor).</summary>
[ApiController]
[Authorize]
public class InscricoesController(IInscricaoService inscricoes) : ApiControllerBase
{
    private const string Inscritos = $"{Perfis.Aluno},{Perfis.Professor}";

    /// <summary>RF19 e RF33.</summary>
    [HttpGet("api/reservas/disponiveis")]
    [Authorize(Roles = Inscritos)]
    public async Task<ActionResult<PaginaResponse<ReservaDisponivelResponse>>> Disponiveis(
        [FromQuery] DateOnly? de, [FromQuery] DateOnly? ate, [FromQuery] int? tipoAtividadeId,
        [FromQuery] int? professorId, [FromQuery] bool somenteComVagas = false,
        [FromQuery] int pagina = 1, [FromQuery] int tamanho = 20) =>
        Resposta(await inscricoes.DisponiveisAsync(
            User.UsuarioId(), de, ate, tipoAtividadeId, professorId, somenteComVagas, pagina, tamanho));

    /// <summary>RF20, RF21 e RF22.</summary>
    [HttpPost("api/reservas/{reservaId:int}/inscricoes")]
    [Authorize(Roles = Inscritos)]
    public async Task<ActionResult<InscricaoResponse>> Inscrever(int reservaId)
    {
        var resultado = await inscricoes.InscreverAsync(reservaId, User.UsuarioId());
        return resultado.Erro is { } erro
            ? Problema(erro)
            : Created($"/api/inscricoes/{resultado.Valor!.Id}", resultado.Valor);
    }

    /// <summary>RF23.</summary>
    [HttpPost("api/inscricoes/{id:int}/cancelar")]
    [Authorize(Roles = Inscritos)]
    public async Task<ActionResult<InscricaoResponse>> Cancelar(int id) =>
        Resposta(await inscricoes.CancelarAsync(id, User.UsuarioId()));

    /// <summary>RF24.</summary>
    [HttpGet("api/inscricoes/minhas")]
    [Authorize(Roles = Inscritos)]
    public async Task<ActionResult<List<InscricaoResponse>>> Minhas(
        [FromQuery] DateOnly? de, [FromQuery] DateOnly? ate, [FromQuery] StatusInscricao? status) =>
        Resposta(await inscricoes.MinhasAsync(User.UsuarioId(), de, ate, status));

    /// <summary>RF25. Quem pode ver (professor dono ou administrador) é decidido no serviço, para o 403 trazer a mensagem.</summary>
    [HttpGet("api/reservas/{reservaId:int}/participantes")]
    public async Task<ActionResult<ParticipantesResponse>> Participantes(int reservaId) =>
        Resposta(await inscricoes.ParticipantesAsync(reservaId, User.UsuarioId(), User.IsInRole(Perfis.Admin)));
}
