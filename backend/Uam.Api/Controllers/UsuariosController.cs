using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Uam.Api.Auth;
using Uam.Api.Contracts;
using Uam.Api.Data;
using Uam.Api.Domain;

namespace Uam.Api.Controllers;

/// <summary>RF04: consulta e gerenciamento de usuários.</summary>
[ApiController]
[Route("api/usuarios")]
[Authorize(Roles = Perfis.Admin)]
public class UsuariosController(AppDbContext db, Relogio relogio) : ControllerBase
{
    /// <summary>Chave do advisory lock do PostgreSQL que serializa as edições de usuários.</summary>
    private const long TravaEdicaoUsuarios = 0x55414D01;

    [HttpGet]
    public async Task<List<UsuarioResponse>> Listar(
        [FromQuery, SemCaractereNulo] string? busca, [FromQuery] Perfil? perfil, [FromQuery] StatusUsuario? status)
    {
        var query = db.Usuarios.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim().ToLower();
            query = query.Where(u => u.Nome.ToLower().Contains(termo) || u.Email.Contains(termo));
        }
        if (perfil is not null)
            query = query.Where(u => u.Perfil == perfil);
        if (status is not null)
            query = query.Where(u => u.Status == status);

        var usuarios = await query.OrderBy(u => u.Nome).ThenBy(u => u.Id).ToListAsync();
        return usuarios.Select(UsuarioResponse.De).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<UsuarioResponse>> Obter(int id)
    {
        var usuario = await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id);
        return usuario is null ? NaoEncontrado() : UsuarioResponse.De(usuario);
    }

    /// <summary>Para a confirmação antes de inativar ou mudar o perfil de um professor.</summary>
    [HttpGet("{id:int}/desativacao")]
    public async Task<ActionResult<DesativacaoResponse>> PreverDesativacao(int id)
    {
        if (!await db.Usuarios.AnyAsync(u => u.Id == id))
            return NaoEncontrado();

        return new DesativacaoResponse(await db.Reservas.Futuras(relogio.AgoraLocal).CountAsync(r => r.ProfessorId == id));
    }

    /// <summary>
    /// Inativar ou mudar o perfil de um professor cancela, na mesma transação, as reservas futuras dele
    /// (a em andamento e as passadas permanecem).
    /// </summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<UsuarioAtualizadoResponse>> Atualizar(int id, AtualizarUsuarioRequest request)
    {
        // Uma edição por vez (vale entre instâncias; liberada no fim da transação). Tudo é lido depois da trava.
        await using var transacao = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({TravaEdicaoUsuarios})");

        // Quem edita pode ter sido rebaixado ou inativado enquanto esperava. Como ninguém altera o próprio
        // perfil ou status, exigir um autor ainda administrador garante que sempre reste um.
        var autorId = User.UsuarioId();
        if (!await db.Usuarios.AnyAsync(u => u.Id == autorId && u.Perfil == Perfil.ADMIN && u.Status == StatusUsuario.ATIVO))
            return Problem("Você não é mais um administrador ativo.", statusCode: StatusCodes.Status403Forbidden);

        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Id == id);
        if (usuario is null || usuario.Status == StatusUsuario.EXCLUIDO)
            return NaoEncontrado();

        if (request.AtualizadoEm is { } lido && Microssegundos(lido) != Microssegundos(usuario.AtualizadoEm))
            return Problem("O usuário foi alterado por outra pessoa. Recarregue os dados e tente novamente.",
                statusCode: StatusCodes.Status409Conflict);

        var perfil = request.Perfil!.Value;
        var status = request.Status!.Value;

        if (!Enum.IsDefined(perfil) || status is not (StatusUsuario.ATIVO or StatusUsuario.INATIVO))
            return Invalido("Perfil ou status inválido.");
        if ((usuario.Perfil == Perfil.PENDENTE) != (perfil == Perfil.PENDENTE))
            return Invalido("Um cadastro pendente só recebe perfil pela aprovação da solicitação, e um usuário aprovado não volta a pendente.");
        // Impede que o sistema fique sem administrador: ninguém rebaixa ou inativa a si mesmo.
        if (id == autorId && (perfil != usuario.Perfil || status != usuario.Status))
            return Invalido("Você não pode alterar o próprio perfil ou status.");

        var email = Usuario.NormalizarEmail(request.Email);
        if (await db.Usuarios.AnyAsync(u => u.Email == email && u.Id != id))
            return EmailEmUso();

        var deixaDeLecionar = usuario.Perfil == Perfil.PROFESSOR && (perfil != usuario.Perfil || status != usuario.Status)
            && (perfil != Perfil.PROFESSOR || status != StatusUsuario.ATIVO);
        // Espera as reservas em gravação e barra as próximas até o commit.
        if (deixaDeLecionar)
            await db.TravarAgendaProfessor(id);

        usuario.Nome = request.Nome.Trim();
        usuario.Email = email;
        usuario.Perfil = perfil;
        usuario.Status = status;
        usuario.AtualizadoEm = DateTime.UtcNow;

        var canceladas = 0;
        try
        {
            await db.SaveChangesAsync();
            if (deixaDeLecionar)
                canceladas = await db.Reservas.Futuras(relogio.AgoraLocal).Where(r => r.ProfessorId == id)
                    .CancelarTodas(relogio.AgoraUtc);
            await transacao.CommitAsync();
        }
        catch (DbUpdateException ex) when (ex.IsEmailDuplicado())
        {
            return EmailEmUso();
        }

        return new UsuarioAtualizadoResponse(usuario.Id, usuario.Nome, usuario.Email, usuario.Perfil, usuario.Status,
            usuario.CriadoEm, usuario.AtualizadoEm, canceladas);
    }

    // Precisão do timestamp no PostgreSQL.
    private static long Microssegundos(DateTime data) => data.ToUniversalTime().Ticks / TimeSpan.TicksPerMicrosecond;

    private ObjectResult NaoEncontrado() => Problem("Usuário não encontrado.", statusCode: StatusCodes.Status404NotFound);
    private ObjectResult Invalido(string detalhe) => Problem(detalhe, statusCode: StatusCodes.Status400BadRequest);
    private ObjectResult EmailEmUso() => Problem("E-mail já cadastrado.", statusCode: StatusCodes.Status409Conflict);
}
