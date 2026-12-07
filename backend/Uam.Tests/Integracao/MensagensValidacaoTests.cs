using System.Net;
using System.Text;
using System.Text.Json;

namespace Uam.Tests.Integracao;

/// <summary>Todas as mensagens de validação, inclusive as automáticas, saem em português.</summary>
public class MensagensValidacaoTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static async Task<Dictionary<string, string[]>> Erros(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("Um ou mais erros de validação ocorreram.", json.RootElement.GetProperty("title").GetString());
        return json.RootElement.GetProperty("errors").Deserialize<Dictionary<string, string[]>>()!;
    }

    private Task<HttpResponseMessage> Cadastrar(string corpo) =>
        api.CreateClient().PostAsync("/api/auth/registro", new StringContent(corpo, Encoding.UTF8, "application/json"));

    [Fact]
    public async Task Campos_obrigatorios()
    {
        var erros = await Erros(await Cadastrar("{}"));

        foreach (var campo in new[] { "Nome", "Email", "Senha", "Perfil" })
            Assert.Equal($"O campo {campo} é obrigatório.", Assert.Single(erros[campo]));
    }

    [Fact]
    public async Task Formato_e_tamanho()
    {
        var erros = await Erros(await Cadastrar(
            $$"""{"nome":"{{new string('a', 151)}}","email":"invalido","senha":"1","perfil":"ALUNO"}"""));

        Assert.Equal("O campo Nome deve ter no máximo 150 caracteres.", Assert.Single(erros["Nome"]));
        Assert.Equal("O campo Email não é um e-mail válido.", Assert.Single(erros["Email"]));
        Assert.Equal("O campo Senha deve ter entre 8 e 128 caracteres.", Assert.Single(erros["Senha"]));
    }

    [Theory]
    [InlineData("""{"perfil":"COORDENADOR"}""")]
    [InlineData("""{"perfil":1}""")]
    [InlineData("""{"nome":5}""")]
    [InlineData("""{"nome": """)]
    [InlineData("[]")]
    public async Task Json_invalido(string corpo)
    {
        var erros = await Erros(await Cadastrar(corpo));

        Assert.All(erros, e => Assert.StartsWith("$", e.Key));
        Assert.All(erros.Values.SelectMany(m => m), m => Assert.Equal("Valor inválido ou JSON mal formado.", m));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    public async Task Corpo_ausente(string corpo)
    {
        var mensagens = (await Erros(await Cadastrar(corpo))).Values.SelectMany(m => m).ToList();

        Assert.NotEmpty(mensagens);
        Assert.All(mensagens, m => Assert.Equal("O corpo da requisição é obrigatório.", m));
    }

    [Theory]
    [InlineData("/api/usuarios?perfil=XYZ")]
    [InlineData("/api/usuarios?status=99x")]
    [InlineData("/api/solicitacoes?status=XYZ")]
    public async Task Parametro_de_consulta_invalido(string url)
    {
        var erros = await Erros(await (await api.Admin()).GetAsync(url));

        var mensagem = Assert.Single(Assert.Single(erros).Value);
        Assert.Contains("não é válido", mensagem);
    }
}
