using System.Reflection;
using Uam.Api.Controllers;

namespace Uam.Tests;

/// <summary>Controller -> Serviço -> Repositório -> banco: os controllers nunca tocam o banco.</summary>
public class ArquiteturaTests
{
    private static readonly string[] Proibidos = ["Uam.Api.Data.AppDbContext", "Microsoft.EntityFrameworkCore", "Npgsql"];

    private static IEnumerable<Type> Controllers() =>
        typeof(ApiControllerBase).Assembly.GetTypes()
            .Where(t => t.Namespace == typeof(ApiControllerBase).Namespace && !t.IsNested);

    private static IEnumerable<Type> TiposUsados(Type controller)
    {
        const BindingFlags todos = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static
            | BindingFlags.DeclaredOnly;

        foreach (var campo in controller.GetFields(todos))
            yield return campo.FieldType;
        foreach (var ctor in controller.GetConstructors(todos))
            foreach (var p in ctor.GetParameters())
                yield return p.ParameterType;
        foreach (var metodo in controller.GetMethods(todos))
        {
            yield return metodo.ReturnType;
            foreach (var p in metodo.GetParameters())
                yield return p.ParameterType;
        }
    }

    private static IEnumerable<Type> Desmembrar(Type tipo)
    {
        yield return tipo;
        if (tipo.HasElementType)
            foreach (var t in Desmembrar(tipo.GetElementType()!))
                yield return t;
        if (tipo.IsGenericType)
            foreach (var arg in tipo.GetGenericArguments())
                foreach (var t in Desmembrar(arg))
                    yield return t;
    }

    [Fact]
    public void Controllers_nao_referenciam_banco()
    {
        var violacoes = Controllers()
            .SelectMany(c => TiposUsados(c).SelectMany(Desmembrar).Select(t => (Controller: c, Tipo: t)))
            .Where(x => Proibidos.Any(p => (x.Tipo.FullName ?? "").StartsWith(p, StringComparison.Ordinal)))
            .Select(x => $"{x.Controller.Name} -> {x.Tipo.FullName}")
            .Distinct()
            .ToList();

        Assert.Empty(violacoes);
    }
}
