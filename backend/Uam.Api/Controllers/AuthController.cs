using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Uam.Api.Auth;
using Uam.Api.Contracts;
using Uam.Api.Data;
using Uam.Api.Domain;

namespace Uam.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AppDbContext db, IPasswordHasher<Usuario> hasher, TokenService tokens) : ControllerBase
{
    /// <summary>RF01: cadastro público. A conta nasce PENDENTE, com uma solicitação de perfil.</summary>
    [HttpPost("registro")]
    [AllowAnonymous]
    public async Task<ActionResult<UsuarioResponse>> Registrar(RegistroRequest request)
    {
        if (request.Perfil is not (Perfil.ALUNO or Perfil.PROFESSOR))
            return Problem("O perfil desejado deve ser ALUNO ou PROFESSOR.", statusCode: StatusCodes.Status400BadRequest);

        var email = Usuario.NormalizarEmail(request.Email);
        if (await db.Usuarios.AnyAsync(u => u.Email == email))
            return EmailEmUso();

        var agora = DateTime.UtcNow;
        var usuario = new Usuario { Nome = request.Nome.Trim(), Email = email, CriadoEm = agora, AtualizadoEm = agora };
        usuario.SenhaHash = hasher.HashPassword(usuario, request.Senha);
        usuario.Solicitacoes.Add(new SolicitacaoPerfil { PerfilSolicitado = request.Perfil.Value, SolicitadoEm = agora });
        db.Usuarios.Add(usuario);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsEmailDuplicado())
        {
            return EmailEmUso();
        }

        return StatusCode(StatusCodes.Status201Created, UsuarioResponse.De(usuario));
    }

    /// <summary>RF03: login. A situação da conta só é revelada a quem informa a senha correta.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request)
    {
        var email = Usuario.NormalizarEmail(request.Email);
        var usuario = await db.Usuarios.Include(u => u.Solicitacoes).SingleOrDefaultAsync(u => u.Email == email);
        var resultado = usuario is null
            ? PasswordVerificationResult.Failed
            : hasher.VerifyHashedPassword(usuario, usuario.SenhaHash, request.Senha);

        if (usuario is null || resultado == PasswordVerificationResult.Failed || usuario.Status == StatusUsuario.EXCLUIDO)
            return Problem("E-mail ou senha inválidos.", statusCode: StatusCodes.Status401Unauthorized);

        if (!usuario.PodeAcessar)
            return Problem(MotivoSemAcesso(usuario), statusCode: StatusCodes.Status403Forbidden);

        if (resultado == PasswordVerificationResult.SuccessRehashNeeded)
        {
            usuario.SenhaHash = hasher.HashPassword(usuario, request.Senha);
            await db.SaveChangesAsync();
        }

        var (token, expiraEm) = tokens.Gerar(usuario);
        return new LoginResponse(token, expiraEm, UsuarioResponse.De(usuario));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<UsuarioResponse> Me()
    {
        var id = User.UsuarioId();
        return UsuarioResponse.De(await db.Usuarios.AsNoTracking().SingleAsync(u => u.Id == id));
    }

    private static string MotivoSemAcesso(Usuario usuario)
    {
        if (usuario.Status == StatusUsuario.INATIVO)
            return "Conta inativa. Procure o administrador.";

        var ultima = usuario.Solicitacoes.OrderByDescending(s => s.SolicitadoEm).FirstOrDefault();
        if (ultima?.Status != StatusSolicitacao.REJEITADA)
            return "Cadastro aguardando aprovação do administrador.";

        return string.IsNullOrWhiteSpace(ultima.Justificativa)
            ? "Cadastro rejeitado pelo administrador."
            : $"Cadastro rejeitado pelo administrador. Justificativa: {ultima.Justificativa}";
    }

    private ObjectResult EmailEmUso() => Problem("E-mail já cadastrado.", statusCode: StatusCodes.Status409Conflict);
}
