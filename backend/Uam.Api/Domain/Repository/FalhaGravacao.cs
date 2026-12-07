namespace Uam.Api.Domain.Repository;

/// <summary>Falhas de gravação que os serviços sabem traduzir em regra de negócio.</summary>
public enum FalhaGravacao
{
    Nenhuma,
    Concorrencia,
    EmailDuplicado,
    NomeSalaDuplicado,
    ConflitoSala,
    ConflitoProfessor,
    Deadlock,
    InscricaoDuplicada,
    PedidoSenhaDuplicado,
}
