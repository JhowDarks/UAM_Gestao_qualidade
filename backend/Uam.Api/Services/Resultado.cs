namespace Uam.Api.Services;

public enum TipoErro { Invalido, NaoAutenticado, Proibido, NaoEncontrado, Conflito }

/// <summary>Falha de regra de negócio; o controller a traduz em 400, 403, 404 ou 409.</summary>
public sealed record Erro(TipoErro Tipo, string Detalhe, IReadOnlyDictionary<string, object?>? Extensoes = null)
{
    public static Erro Invalido(string detalhe) => new(TipoErro.Invalido, detalhe);
    public static Erro Proibido(string detalhe) => new(TipoErro.Proibido, detalhe);
    public static Erro NaoEncontrado(string detalhe) => new(TipoErro.NaoEncontrado, detalhe);
    public static Erro Conflito(string detalhe) => new(TipoErro.Conflito, detalhe);
}

/// <summary>Sucesso com valor ou <see cref="Erro"/>.</summary>
public readonly record struct Resultado<T>(T? Valor, Erro? Erro)
{
    public static implicit operator Resultado<T>(T valor) => new(valor, null);
    public static implicit operator Resultado<T>(Erro erro) => new(default, erro);
}
