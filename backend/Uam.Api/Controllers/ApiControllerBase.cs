using Microsoft.AspNetCore.Mvc;
using Uam.Api.Services;

namespace Uam.Api.Controllers;

/// <summary>Traduz os resultados dos serviços em respostas HTTP.</summary>
public abstract class ApiControllerBase : ControllerBase
{
    protected ObjectResult Problema(Erro erro)
    {
        var resultado = Problem(erro.Detalhe, statusCode: erro.Tipo switch
        {
            TipoErro.Invalido => StatusCodes.Status400BadRequest,
            TipoErro.NaoAutenticado => StatusCodes.Status401Unauthorized,
            TipoErro.Proibido => StatusCodes.Status403Forbidden,
            TipoErro.NaoEncontrado => StatusCodes.Status404NotFound,
            _ => StatusCodes.Status409Conflict,
        });
        if (erro.Extensoes is not null)
            foreach (var (chave, valor) in erro.Extensoes)
                ((ProblemDetails)resultado.Value!).Extensions[chave] = valor;
        return resultado;
    }

    protected ActionResult<T> Resposta<T>(Resultado<T> resultado)
    {
        if (resultado.Erro is { } erro)
            return Problema(erro);
        return resultado.Valor!;
    }

    protected IActionResult SemConteudo(Erro? erro) => erro is null ? NoContent() : Problema(erro);
}
