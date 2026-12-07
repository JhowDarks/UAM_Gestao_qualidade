using System.Net;
using System.Net.Http.Json;

namespace Uam.Tests.Integracao;

/// <summary>RF05: matriz de acesso por perfil.</summary>
public class AutorizacaoTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    public static TheoryData<string, string> RotasAdmin => new()
    {
        { "GET", "/api/solicitacoes" },
        { "POST", "/api/solicitacoes/1/aprovar" },
        { "POST", "/api/solicitacoes/1/rejeitar" },
        { "GET", "/api/usuarios" },
        { "GET", "/api/usuarios/1" },
        { "PUT", "/api/usuarios/1" },
    };

    private static HttpRequestMessage Requisicao(string metodo, string rota) => new(new HttpMethod(metodo), rota)
    {
        Content = metodo == "GET" ? null : JsonContent.Create(new { nome = "X", email = "x@teste.local", perfil = "ADMIN", status = "ATIVO" }),
    };

    [Theory]
    [MemberData(nameof(RotasAdmin))]
    public async Task Anonimo_recebe_401(string metodo, string rota) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().SendAsync(Requisicao(metodo, rota))).StatusCode);

    [Theory]
    [MemberData(nameof(RotasAdmin))]
    public async Task Aluno_e_professor_recebem_403(string metodo, string rota)
    {
        foreach (var perfil in new[] { "ALUNO", "PROFESSOR" })
        {
            var usuario = await api.Aprovado(perfil);
            var cliente = api.ComToken((await api.Entrar(usuario.Email)).Token);

            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.SendAsync(Requisicao(metodo, rota))).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/api/auth/me")).StatusCode);
        }
    }

    [Fact]
    public async Task Me_exige_autenticacao() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/auth/me")).StatusCode);
}
