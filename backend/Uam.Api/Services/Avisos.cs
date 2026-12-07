using System.Globalization;
using Uam.Api.Contracts;
using Uam.Api.Domain;

namespace Uam.Api.Services;

/// <summary>Texto e criação dos avisos. Só monta objetos: quem grava é o serviço, na transação da ação.</summary>
public static class Avisos
{
    public const int MotivoMaximo = 200;

    private static string Quando(DateOnly data, TimeOnly hora) =>
        string.Create(CultureInfo.InvariantCulture, $"{data:dd/MM/yyyy} às {hora:HH:mm}");

    private static string ComMotivo(string texto, string? motivo)
    {
        // "..." ou "." não dizem nada: sem motivo útil, a mensagem fica sem o trecho.
        var limpo = motivo?.TrimEnd('.', ' ');
        return string.IsNullOrEmpty(limpo) ? texto : $"{texto} Motivo: {limpo}.";
    }

    public static string Confirmacao(string nome, DateOnly data, TimeOnly hora, string sala) =>
        $"Inscrição confirmada em \"{nome}\" em {Quando(data, hora)}, sala {sala}.";

    public static string Lembrete(TipoNotificacao tipo, string nome, DateOnly data, TimeOnly hora, string sala) =>
        $"Lembrete: \"{nome}\" começa em {(tipo == TipoNotificacao.LEMBRETE_24H ? "24 horas" : "1 hora")} ({Quando(data, hora)}, sala {sala}).";

    public static string Cancelamento(string nome, DateOnly data, TimeOnly hora, string sala, string? motivo) =>
        ComMotivo($"A reserva \"{nome}\" de {Quando(data, hora)} (sala {sala}) foi cancelada.", motivo);

    public static string CancelamentoPelaAdministracao(string nome, DateOnly data, TimeOnly hora, string sala, string? motivo) =>
        ComMotivo($"Sua reserva \"{nome}\" de {Quando(data, hora)} (sala {sala}) foi cancelada pela administração.", motivo);

    public static string MudancaDeSala(string nome, DateOnly data, TimeOnly hora, string antiga, string nova) =>
        $"A sala de \"{nome}\" ({Quando(data, hora)}) mudou de {antiga} para {nova}.";

    /// <summary>Já enviada, na hora da ação.</summary>
    public static Notificacao Enviada(
        TipoNotificacao tipo, int usuarioId, int? reservaId, int? inscricaoId, string mensagem, DateTime agoraUtc) => new()
    {
        Tipo = tipo, UsuarioId = usuarioId, ReservaId = reservaId, InscricaoId = inscricaoId, Mensagem = mensagem,
        AgendadaPara = agoraUtc, EnviadaEm = agoraUtc,
    };

    /// <summary>Motivo limpo (null se em branco) ou erro se passar de 200 caracteres.</summary>
    public static Erro? ValidarMotivo(string? motivo, out string? limpo)
    {
        limpo = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        return limpo?.Length > MotivoMaximo ? Erro.Invalido($"O motivo deve ter no máximo {MotivoMaximo} caracteres.") : null;
    }

    /// <summary>Confirmação (já enviada) e os lembretes que ainda não venceram (24h e 1h antes do início).</summary>
    public static IEnumerable<Notificacao> AoInscrever(Inscricao inscricao, Reserva reserva, string sala, DateTime agoraUtc)
    {
        var confirmacao = Enviada(TipoNotificacao.CONFIRMACAO_INSCRICAO, inscricao.UsuarioId, reserva.Id, null,
            Confirmacao(reserva.Nome, reserva.Data, reserva.HoraInicio, sala), agoraUtc);
        confirmacao.Inscricao = inscricao;
        yield return confirmacao;

        var inicioUtc = Relogio.ParaUtc(reserva.Data.ToDateTime(reserva.HoraInicio));
        foreach (var (tipo, antecedencia) in new[] { (TipoNotificacao.LEMBRETE_24H, TimeSpan.FromHours(24)), (TipoNotificacao.LEMBRETE_1H, TimeSpan.FromHours(1)) })
        {
            var quando = inicioUtc - antecedencia;
            if (quando <= agoraUtc)
                continue;
            yield return new Notificacao
            {
                Tipo = tipo, UsuarioId = inscricao.UsuarioId, ReservaId = reserva.Id, Inscricao = inscricao,
                Mensagem = Lembrete(tipo, reserva.Nome, reserva.Data, reserva.HoraInicio, sala), AgendadaPara = quando,
            };
        }
    }

    public static IEnumerable<Notificacao> MudancaDeSalaAosInscritos(
        IEnumerable<Inscricao> inscritos, Reserva reserva, string antiga, string nova, DateTime agoraUtc) =>
        inscritos.Select(i => Enviada(TipoNotificacao.ALTERACAO_RESERVA, i.UsuarioId, reserva.Id, i.Id,
            MudancaDeSala(reserva.Nome, reserva.Data, reserva.HoraInicio, antiga, nova), agoraUtc));

    public static IEnumerable<Notificacao> CancelamentoAosInscritos(
        IEnumerable<InscricaoCancelada> canceladas, string? motivo, DateTime agoraUtc) =>
        canceladas.Select(c => Enviada(TipoNotificacao.CANCELAMENTO_RESERVA, c.UsuarioId, c.ReservaId, c.InscricaoId,
            Cancelamento(c.ReservaNome, c.Data, c.HoraInicio, c.Sala, motivo), agoraUtc));

    public static IEnumerable<Notificacao> CancelamentoAosProfessores(
        IEnumerable<ReservaCancelada> canceladas, string? motivo, DateTime agoraUtc) =>
        canceladas.Select(r => Enviada(TipoNotificacao.CANCELAMENTO_RESERVA, r.ProfessorId, r.Id, null,
            CancelamentoPelaAdministracao(r.Nome, r.Data, r.HoraInicio, r.Sala, motivo), agoraUtc));
}
