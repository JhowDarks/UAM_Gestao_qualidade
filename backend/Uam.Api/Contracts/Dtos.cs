using System.ComponentModel.DataAnnotations;
using Uam.Api.Domain;

namespace Uam.Api.Contracts;

/// <summary>O PostgreSQL não aceita o caractere nulo em texto; sem esta validação a requisição vira erro 500.</summary>
public sealed class SemCaractereNuloAttribute : ValidationAttribute
{
    public SemCaractereNuloAttribute() : base("O campo {0} contém caracteres inválidos.") { }

    public override bool IsValid(object? value) => value is not string texto || !texto.Contains('\0');
}

public record RegistroRequest(
    [Required, StringLength(150), SemCaractereNulo] string Nome,
    [Required, EmailAddress, StringLength(254), SemCaractereNulo] string Email,
    [Required, StringLength(128, MinimumLength = 8)] string Senha,
    [Required] Perfil? Perfil);

public record LoginRequest([Required, SemCaractereNulo] string Email, [Required, StringLength(128)] string Senha);

public record LoginResponse(string Token, DateTime ExpiraEm, UsuarioResponse Usuario);

public record UsuarioResponse(int Id, string Nome, string Email, Perfil Perfil, StatusUsuario Status, DateTime CriadoEm, DateTime AtualizadoEm)
{
    public static UsuarioResponse De(Usuario u) => new(u.Id, u.Nome, u.Email, u.Perfil, u.Status, u.CriadoEm, u.AtualizadoEm);
}

public record AtualizarUsuarioRequest(
    [Required, StringLength(150), SemCaractereNulo] string Nome,
    [Required, EmailAddress, StringLength(254), SemCaractereNulo] string Email,
    [Required] Perfil? Perfil,
    [Required] StatusUsuario? Status,
    // Valor de atualizadoEm lido pelo cliente; se informado e desatualizado, a edição é recusada (409).
    DateTime? AtualizadoEm = null);

public record AnaliseRequest([StringLength(500), SemCaractereNulo] string? Justificativa);

public record SolicitacaoResponse(
    int Id, int UsuarioId, string Nome, string Email, Perfil PerfilSolicitado, StatusSolicitacao Status,
    string? Justificativa, DateTime SolicitadoEm, DateTime? AnalisadoEm, string? AnalisadoPor);

public record TipoSalaResponse(int Id, string Nome);

public record SalaRequest(
    [Required, StringLength(100), SemCaractereNulo] string Nome,
    [Required] int? TipoSalaId,
    [Required, Range(1, 100_000)] int? Capacidade,
    [Display(Name = "Localização"), Required, StringLength(150), SemCaractereNulo] string Localizacao,
    // Usado só na alteração: mesmo controle de edição concorrente dos usuários.
    DateTime? AtualizadoEm = null);

public record SalaResponse(
    int Id, string Nome, int TipoSalaId, string TipoSala, int Capacidade, string Localizacao, bool Ativa,
    DateTime CriadoEm, DateTime AtualizadoEm)
{
    public static SalaResponse De(Sala s) =>
        new(s.Id, s.Nome, s.TipoSalaId, s.TipoSala.Nome, s.Capacidade, s.Localizacao, s.Ativa, s.CriadoEm, s.AtualizadoEm);
}
