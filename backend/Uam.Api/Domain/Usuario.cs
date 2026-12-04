namespace Uam.Api.Domain;

public class Usuario
{
    public int Id { get; set; }
    public required string Nome { get; set; }
    public required string Email { get; set; }
    public string SenhaHash { get; set; } = "";
    public Perfil Perfil { get; set; } = Perfil.PENDENTE;
    public StatusUsuario Status { get; set; } = StatusUsuario.ATIVO;
    public DateTime CriadoEm { get; set; }
    public DateTime AtualizadoEm { get; set; }
    public DateTime? ExcluidoEm { get; set; }

    public List<SolicitacaoPerfil> Solicitacoes { get; set; } = [];

    public bool PodeAcessar => Status == StatusUsuario.ATIVO && Perfil != Perfil.PENDENTE;

    public static string NormalizarEmail(string email) => email.Trim().ToLowerInvariant();
}
