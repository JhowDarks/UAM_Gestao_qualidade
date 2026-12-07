using Uam.Api.Contracts;

namespace Uam.Api.Domain.Repository;

public interface ISalaRepository
{
    Task<List<Sala>> ListarAsync(string? nome, int? tipoSalaId, int? capacidadeMinima, bool? ativa, bool somenteAtivas);
    Task<List<Sala>> ListarDisponiveisAsync(
        DateOnly dia, TimeOnly inicio, TimeOnly fim, int? tipoSalaId, int? capacidadeMinima, int? ignorarReservaId);
    Task<Sala?> ObterSemRastreioAsync(int id);
    Task<Sala?> ObterRastreadaAsync(int id);
    Task<bool> ExisteAsync(int id);
    Task<bool> ExisteVisivelAsync(int id, bool incluirInativas);
    Task<bool> EstaAtivaAsync(int id);
    /// <summary>Trava a linha da sala (FOR NO KEY UPDATE) sem carregá-la.</summary>
    Task TravarAsync(int id);
    /// <summary>Trava a linha da sala (FOR NO KEY UPDATE) e a devolve rastreada.</summary>
    Task<Sala?> TravarEObterAsync(int id);
    Task<TipoSala?> ObterTipoAsync(int? id);
    Task<bool> ExisteNomeAsync(string nomeMinusculo, int ignorarId);
    void Adicionar(Sala sala);
    /// <summary>UPDATE condicional; devolve se a situação mudou.</summary>
    Task<bool> DefinirSituacaoAsync(int id, bool ativa, DateTime agora);
    Task<List<TipoSalaResponse>> ListarTiposAsync();
}
