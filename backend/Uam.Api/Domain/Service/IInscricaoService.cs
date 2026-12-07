using Uam.Api.Contracts;
using Uam.Api.Services;

namespace Uam.Api.Domain.Service;

public interface IInscricaoService
{
    Task<Resultado<InscricaoResponse>> InscreverAsync(int reservaId, int usuarioId);
    Task<Resultado<InscricaoResponse>> CancelarAsync(int id, int usuarioId);
    Task<Resultado<List<InscricaoResponse>>> MinhasAsync(int usuarioId, DateOnly? de, DateOnly? ate, StatusInscricao? status);
    Task<Resultado<PaginaResponse<ReservaDisponivelResponse>>> DisponiveisAsync(
        int usuarioId, DateOnly? de, DateOnly? ate, int? tipoAtividadeId, int? professorId, bool somenteComVagas,
        int pagina, int tamanho);
    Task<Resultado<ParticipantesResponse>> ParticipantesAsync(int reservaId, int usuarioId, bool admin);
}
