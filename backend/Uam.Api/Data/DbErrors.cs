using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Uam.Api.Data;

public static class DbErrors
{
    /// <summary>O EF embrulha erros transitórios, então o do PostgreSQL pode estar vários níveis abaixo.</summary>
    public static bool IsDeadlock(this Exception ex)
    {
        for (Exception? atual = ex; atual is not null; atual = atual.InnerException)
            if (atual is PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected })
                return true;
        return false;
    }

    public static bool IsEmailDuplicado(this DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_usuario_email" };

    public static bool IsPedidoSenhaDuplicado(this DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_pedido_senha_pendente" };

    public static bool IsNomeSalaDuplicado(this DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_sala_nome" };

    public static bool IsConflitoDeSala(this DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation, ConstraintName: "ex_reserva_sala" };

    public static bool IsConflitoDeProfessor(this DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation, ConstraintName: "ex_reserva_professor" };

    public static bool IsInscricaoDuplicada(this DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_inscricao_ativa" };
}
