using System.Net;

namespace Uam.Tests.Integracao;

/// <summary>GET /health: anônimo, 200 com banco, sem dados sensíveis.</summary>
public class HealthTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Health_responde_200_sem_autenticacao_e_sem_dados_sensiveis()
    {
        var resposta = await api.CreateClient().GetAsync("/health");
        var corpo = await resposta.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("Healthy", corpo);
        Assert.DoesNotContain("Host=", corpo);
        Assert.DoesNotContain(ApiFactory.JwtKey, corpo);
    }
}
