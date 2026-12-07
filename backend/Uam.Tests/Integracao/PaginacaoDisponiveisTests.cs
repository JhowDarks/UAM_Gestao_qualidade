using System.Net;

namespace Uam.Tests.Integracao;

/// <summary>Limite da página das reservas disponíveis.</summary>
public class PaginacaoDisponiveisTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Pagina_extrema_e_recusada_com_400_e_nao_estoura()
    {
        var usuario = await api.Aprovado("ALUNO");
        var aluno = api.ComToken((await api.Entrar(usuario.Email)).Token);

        Assert.Equal(HttpStatusCode.OK, (await aluno.GetAsync("/api/reservas/disponiveis?pagina=100000&tamanho=100")).StatusCode);
        foreach (var pagina in new[] { "100001", int.MaxValue.ToString() })
            Assert.Equal(HttpStatusCode.BadRequest, (await aluno.GetAsync($"/api/reservas/disponiveis?pagina={pagina}&tamanho=100")).StatusCode);
    }
}
