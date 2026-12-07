using System.Globalization;
using Uam.Api.Contracts;
using Uam.Api.Services;

namespace Uam.Api.Domain.Service;

public interface ISalaService
{
    Task<List<SalaResponse>> ListarAsync(string? nome, int? tipoSalaId, int? capacidadeMinima, bool? ativa, bool admin);
    Task<Resultado<SalaResponse>> ObterAsync(int id, bool admin);
    Task<Resultado<List<SalaResponse>>> DisponibilidadeAsync(
        DateOnly dia, TimeOnly inicio, TimeOnly fim, int? tipoSalaId, int? capacidadeMinima, int? ignorarReservaId);
    Task<Resultado<List<ReservaResponse>>> AgendaAsync(int id, DateOnly? data, bool admin);
    Task<Resultado<DesativacaoResponse>> PreverDesativacaoAsync(int id);
    Task<Resultado<SalaResponse>> CadastrarAsync(SalaRequest request);
    Task<Resultado<SalaResponse>> AlterarAsync(int id, SalaRequest request);
    Task<Resultado<SalaDesativadaResponse>> DesativarAsync(int id, string? motivo = null);
    Task<Resultado<SalaResponse>> ReativarAsync(int id);
    Task<List<TipoSalaResponse>> ListarTiposAsync();
}
