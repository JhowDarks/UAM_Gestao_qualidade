using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Uam.Api.Data;

public static class DbErrors
{
    public static bool IsEmailDuplicado(this DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_usuario_email" };
}
