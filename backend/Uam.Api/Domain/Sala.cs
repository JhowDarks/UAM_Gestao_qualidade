namespace Uam.Api.Domain;

public class TipoSala
{
    public int Id { get; set; }
    public required string Nome { get; set; }
}

public class Sala
{
    public int Id { get; set; }
    public int TipoSalaId { get; set; }
    public TipoSala TipoSala { get; set; } = null!;
    public required string Nome { get; set; }
    public int Capacidade { get; set; }
    public required string Localizacao { get; set; }
    public bool Ativa { get; set; } = true;
    public DateTime CriadoEm { get; set; }
    public DateTime AtualizadoEm { get; set; }
}
