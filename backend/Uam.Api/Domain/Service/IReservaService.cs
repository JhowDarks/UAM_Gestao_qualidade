using Uam.Api.Contracts;
using Uam.Api.Services;

namespace Uam.Api.Domain.Service;

public interface IReservaService
{
    Task<Resultado<ReservaResponse>> CriarAsync(ReservaRequest request, int professorId);
    Task<Resultado<ReservaResponse>> AlterarAsync(int id, ReservaRequest request, int professorId);
    Task<Resultado<ReservaResponse>> CancelarAsync(int id, int usuarioId, bool admin, string? motivo = null);
    Task<Resultado<ReservaResponse>> ObterAsync(int id);
    Task<Resultado<List<ReservaResponse>>> MinhasAsync(int professorId, DateOnly? de, DateOnly? ate, StatusReserva? status, int? salaId);
    Task<List<TipoAtividadeResponse>> ListarTiposAtividadeAsync();
}
