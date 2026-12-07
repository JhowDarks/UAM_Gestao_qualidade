using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Uam.Api.Data;

/// <summary>
/// Um deadlock que escapa dos serviços (como nas cascatas, que gravam por UPDATE em massa) vira 409,
/// como nas demais rotas: a transação foi desfeita e o usuário pode repetir o pedido.
/// </summary>
public sealed class DeadlockExceptionHandler(IProblemDetailsService problemas) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext contexto, Exception excecao, CancellationToken ct)
    {
        if (!excecao.IsDeadlock())
            return false;

        contexto.Response.StatusCode = StatusCodes.Status409Conflict;
        return await problemas.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = contexto,
            Exception = excecao,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Detail = "Outra alteração simultânea impediu a gravação. Tente novamente.",
            },
        });
    }
}
