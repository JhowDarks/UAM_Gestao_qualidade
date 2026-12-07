using System.Reflection;
using System.Text.RegularExpressions;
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

    private static string PastaApi()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidata = Path.Combine(dir.FullName, "Uam.Api");
            if (File.Exists(Path.Combine(candidata, "Uam.Api.csproj")))
                return candidata;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Pasta Uam.Api não encontrada a partir de " + AppContext.BaseDirectory);
    }

    private static IEnumerable<(string Arquivo, string Texto)> Fontes(string subpasta)
    {
        var pasta = Path.Combine(PastaApi(), subpasta);
        Assert.True(Directory.Exists(pasta), $"Pasta {pasta} não existe");
        var arquivos = Directory.GetFiles(pasta, "*.cs", SearchOption.AllDirectories);
        Assert.NotEmpty(arquivos);
        return arquivos.Select(a => (Path.GetFileName(a), File.ReadAllText(a)));
    }

    [Fact]
    public void Fontes_dos_controllers_nao_mencionam_banco_nem_repositorios()
    {
        string[] proibidos = ["AppDbContext", "DbContext", "EntityFrameworkCore", "Npgsql", "DbUpdateException", "Repositories", "Repository"];

        var violacoes = Fontes("Controllers")
            .SelectMany(f => proibidos.Where(p => f.Texto.Contains(p, StringComparison.Ordinal)).Select(p => $"{f.Arquivo} -> {p}"))
            .ToList();

        Assert.Empty(violacoes);
    }

    [Fact]
    public void Controllers_so_dependem_de_servicos()
    {
        var violacoes = Controllers()
            .SelectMany(c => c.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .SelectMany(ctor => ctor.GetParameters())
                .Select(p => (Controller: c, Tipo: p.ParameterType)))
            .Where(x => x.Tipo.Namespace is { } ns && ns.StartsWith("Uam.Api", StringComparison.Ordinal)
                        && ns != "Uam.Api.Services" && ns != "Uam.Api.Domain.Service")
            .Select(x => $"{x.Controller.Name} -> {x.Tipo.FullName}")
            .Distinct()
            .ToList();

        Assert.Empty(violacoes);
        Assert.DoesNotContain(Controllers().SelectMany(c => c.GetConstructors().SelectMany(k => k.GetParameters())),
            p => Regex.IsMatch(p.ParameterType.Name, "^I\\w+Repository$"));
    }

    [Fact]
    public void Servicos_nao_usam_ef_nem_repositorios_concretos()
    {
        var concretos = typeof(ApiControllerBase).Assembly.GetTypes()
            .Where(t => t.Namespace == "Uam.Api.Repositories" && t is { IsClass: true, IsAbstract: false } && !t.IsNested)
            .Select(t => t.Name)
            .ToList();
        Assert.NotEmpty(concretos);

        var violacoes = Fontes("Services")
            .SelectMany(f => new[] { "Microsoft.EntityFrameworkCore", "Npgsql", "AppDbContext" }
                .Concat(concretos)
                .Where(p => Regex.IsMatch(f.Texto, $@"\b{Regex.Escape(p)}\b") || (p.Contains('.') && f.Texto.Contains(p, StringComparison.Ordinal)))
                .Select(p => $"{f.Arquivo} -> {p}"))
            .ToList();

        Assert.Empty(violacoes);
    }
}
