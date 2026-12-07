using System.ComponentModel.DataAnnotations;
using Uam.Api.Domain;

namespace Uam.Api.Contracts;

public record RecuperarSenhaRequest([Required, EmailAddress, StringLength(254), SemCaractereNulo] string Email);

public record MensagemResponse(string Mensagem);

public record PedidoSenhaResponse(
    int Id, int UsuarioId, string Nome, string Email, Perfil Perfil, StatusUsuario Status, DateTime SolicitadoEm);

// Mesmas regras de senha do cadastro (RegistroRequest).
public record DefinirSenhaRequest([Required, StringLength(128, MinimumLength = 8)] string NovaSenha);

public record ExcluirContaRequest([Required, StringLength(128)] string Senha);

/// <summary>O que a exclusão cancela (pré-visualização) ou cancelou.</summary>
public record ExclusaoResponse(int ReservasCanceladas, int InscritosAvisados, int InscricoesCanceladas);
