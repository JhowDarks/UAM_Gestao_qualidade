namespace Uam.Api.Domain;

// Os nomes são gravados no banco e trafegam no JSON exatamente como escritos aqui.

/// <summary>PENDENTE não é um perfil de acesso: indica que a conta ainda não foi aprovada.</summary>
public enum Perfil { PENDENTE, ADMIN, PROFESSOR, ALUNO }

public enum StatusUsuario { ATIVO, INATIVO, EXCLUIDO }

public enum StatusSolicitacao { PENDENTE, APROVADA, REJEITADA }

public static class Perfis
{
    public const string Admin = nameof(Perfil.ADMIN);
    public const string Professor = nameof(Perfil.PROFESSOR);
    public const string Aluno = nameof(Perfil.ALUNO);
}
