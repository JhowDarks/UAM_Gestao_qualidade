using Microsoft.EntityFrameworkCore;
using Uam.Api.Domain;

namespace Uam.Api.Data;

public static class ConsultasReserva
{
    /// <summary>Primeira chave do advisory lock por professor (a segunda é o id dele).</summary>
    private const int ChaveAgendaProfessor = 0x55414D02;

    /// <summary>Até o fim da transação, ninguém mais grava reservas deste professor.</summary>
    public static Task TravarAgendaProfessor(this AppDbContext db, int professorId) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({ChaveAgendaProfessor}, {professorId})");

    /// <summary>Primeira chave do advisory lock por usuário das inscrições (a segunda é o id dele).</summary>
    private const int ChaveInscricoesUsuario = 0x55414D03;

    /// <summary>Até o fim da transação, ninguém mais grava inscrições deste usuário nem reservas dele como professor.</summary>
    public static Task TravarInscricoesDoUsuario(this AppDbContext db, int usuarioId) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({ChaveInscricoesUsuario}, {usuarioId})");

    /// <summary>Somente leitura, com o necessário para montar <c>InscricaoResponse</c>.</summary>
    public static IQueryable<Inscricao> ComDetalhes(this IQueryable<Inscricao> inscricoes) =>
        inscricoes.AsNoTracking().Include(i => i.Reserva).ThenInclude(r => r.Sala)
            .Include(i => i.Reserva).ThenInclude(r => r.Professor)
            .Include(i => i.Reserva).ThenInclude(r => r.TipoAtividade);

    /// <summary>Cancela as reservas da consulta; devolve quantas eram.</summary>
    public static Task<int> CancelarTodas(this IQueryable<Reserva> reservas, DateTime agoraUtc) =>
        reservas.ExecuteUpdateAsync(u => u
            .SetProperty(r => r.Status, StatusReserva.CANCELADA)
            .SetProperty(r => r.CanceladaEm, agoraUtc)
            .SetProperty(r => r.AtualizadoEm, agoraUtc));

    /// <summary>Somente leitura, com o necessário para montar a resposta.</summary>
    public static IQueryable<Reserva> ComDetalhes(this IQueryable<Reserva> reservas) =>
        reservas.AsNoTracking().Include(r => r.Sala).Include(r => r.Professor).Include(r => r.TipoAtividade);

    /// <summary>Confirmadas que ocupam parte do período. Encostar (fim igual ao início) não é sobreposição.</summary>
    public static IQueryable<Reserva> Ocupando(this IQueryable<Reserva> reservas, DateOnly data, TimeOnly inicio, TimeOnly fim) =>
        reservas.Where(r => r.Status == StatusReserva.CONFIRMADA && r.Data == data && r.HoraInicio < fim && r.HoraFim > inicio);

    /// <summary>Confirmadas que ainda não começaram.</summary>
    public static IQueryable<Reserva> Futuras(this IQueryable<Reserva> reservas, DateTime agoraLocal)
    {
        var hoje = DateOnly.FromDateTime(agoraLocal);
        var hora = TimeOnly.FromDateTime(agoraLocal);
        return reservas.Where(r => r.Status == StatusReserva.CONFIRMADA
            && (r.Data > hoje || (r.Data == hoje && r.HoraInicio > hora)));
    }
}
