using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Uam.Api.Contracts;
using Uam.Api.Domain.Service;

namespace Uam.Api.Controllers;

/// <summary>Lista leve (id e nome) dos professores ativos, para o filtro das reservas disponíveis.</summary>
[ApiController]
[Route("api/professores")]
[Authorize]
public class ProfessoresController(IUsuarioService usuarios) : ApiControllerBase
{
    [HttpGet]
    public Task<List<ProfessorResumoResponse>> Listar() => usuarios.ListarProfessoresAsync();
}
