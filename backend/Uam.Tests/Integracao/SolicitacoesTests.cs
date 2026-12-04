using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Uam.Api.Contracts;
using Uam.Api.Domain;

namespace Uam.Tests.Integracao;

/// <summary>RF02: análise de solicitações.</summary>
public class SolicitacoesTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private async Task<List<SolicitacaoResponse>> Listar(string query = "") =>
        (await (await api.Admin()).GetFromJsonAsync<List<SolicitacaoResponse>>($"/api/solicitacoes{query}", ApiFactory.Json))!;

    private async Task<HttpResponseMessage> Analisar(int id, string acao, string? justificativa = null) =>
        await (await api.Admin()).PostAsJsonAsync($"/api/solicitacoes/{id}/{acao}", new { justificativa });

    [Fact]
    public async Task Lista_traz_dados_filtra_por_status_e_ordena_da_mais_recente()
    {
        var primeiro = await api.Registrar("ALUNO", nome: "Primeiro");
        var segundo = await api.Registrar("PROFESSOR", nome: "Segundo");
        await Analisar(await api.SolicitacaoDe(primeiro.Id), "rejeitar");

        var todas = await Listar();
        var pendentes = await Listar("?status=PENDENTE");
        var rejeitadas = await Listar("?status=REJEITADA");

        Assert.Equal(todas.OrderByDescending(s => s.SolicitadoEm), todas);
        var item = Assert.Single(pendentes, s => s.UsuarioId == segundo.Id);
        Assert.Equal(("Segundo", segundo.Email, Perfil.PROFESSOR), (item.Nome, item.Email, item.PerfilSolicitado));
        Assert.All(pendentes, s => Assert.Equal(StatusSolicitacao.PENDENTE, s.Status));
        Assert.DoesNotContain(pendentes, s => s.UsuarioId == primeiro.Id);
        Assert.Contains(rejeitadas, s => s.UsuarioId == primeiro.Id);
    }

    [Fact]
    public async Task Filtro_de_status_invalido_retorna_400()
    {
        var resposta = await (await api.Admin()).GetAsync("/api/solicitacoes?status=QUALQUER");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Theory]
    [InlineData("ALUNO")]
    [InlineData("PROFESSOR")]
    public async Task Aprovar_concede_perfil_registra_historico_e_libera_login(string perfil)
    {
        var usuario = await api.Registrar(perfil);
        var id = await api.SolicitacaoDe(usuario.Id);

        var resposta = await Analisar(id, "aprovar", "  Documentos conferidos  ");

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        var item = Assert.Single(await Listar("?status=APROVADA"), s => s.Id == id);
        Assert.Equal("Documentos conferidos", item.Justificativa);
        Assert.Equal("Administrador", item.AnalisadoPor);
        Assert.NotNull(item.AnalisadoEm);
        Assert.Equal(Enum.Parse<Perfil>(perfil), (await api.Entrar(usuario.Email)).Usuario.Perfil);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Rejeitar_com_justificativa_opcional_mantem_pendente(string? justificativa)
    {
        var usuario = await api.Registrar();
        var id = await api.SolicitacaoDe(usuario.Id);

        var resposta = await Analisar(id, "rejeitar", justificativa);

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        var item = Assert.Single(await Listar("?status=REJEITADA"), s => s.Id == id);
        Assert.Null(item.Justificativa);
        var perfil = await api.NoBanco(db => db.Usuarios.Where(u => u.Id == usuario.Id).Select(u => u.Perfil).SingleAsync());
        Assert.Equal(Perfil.PENDENTE, perfil);
    }

    [Theory]
    [InlineData("aprovar", "aprovar")]
    [InlineData("aprovar", "rejeitar")]
    [InlineData("rejeitar", "aprovar")]
    [InlineData("rejeitar", "rejeitar")]
    public async Task Solicitacao_analisada_nao_pode_ser_reanalisada(string primeira, string segunda)
    {
        var id = await api.SolicitacaoDe((await api.Registrar()).Id);
        await Analisar(id, primeira);

        var resposta = await Analisar(id, segunda);

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Fact]
    public async Task Analises_simultaneas_aceitam_somente_uma()
    {
        var admin = await api.Admin();
        for (var rodada = 0; rodada < 5; rodada++)
        {
            var usuario = await api.Registrar();
            var id = await api.SolicitacaoDe(usuario.Id);

            var respostas = await Task.WhenAll(Enumerable.Range(0, 6).Select(i =>
                admin.PostAsJsonAsync($"/api/solicitacoes/{id}/{(i % 2 == 0 ? "aprovar" : "rejeitar")}", new { })));

            Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.NoContent);
            Assert.Equal(5, respostas.Count(r => r.StatusCode == HttpStatusCode.Conflict));
            var (status, perfil) = await api.NoBanco(async db =>
            {
                var s = await db.Solicitacoes.Include(s => s.Usuario).SingleAsync(s => s.Id == id);
                return (s.Status, s.Usuario.Perfil);
            });
            Assert.Equal(status == StatusSolicitacao.APROVADA ? Perfil.ALUNO : Perfil.PENDENTE, perfil);
        }
    }

    [Theory]
    [InlineData("aprovar")]
    [InlineData("rejeitar")]
    public async Task Solicitacao_inexistente_retorna_404(string acao) =>
        Assert.Equal(HttpStatusCode.NotFound, (await Analisar(int.MaxValue, acao)).StatusCode);

    [Fact]
    public async Task Justificativa_limitada_a_500_caracteres()
    {
        var id = await api.SolicitacaoDe((await api.Registrar()).Id);

        Assert.Equal(HttpStatusCode.BadRequest, (await Analisar(id, "rejeitar", new string('j', 501))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Analisar(id, "rejeitar", new string('j', 500))).StatusCode);
    }

    [Theory]
    [InlineData("aprovar", StatusSolicitacao.APROVADA)]
    [InlineData("rejeitar", StatusSolicitacao.REJEITADA)]
    public async Task Analise_aceita_post_sem_corpo(string acao, StatusSolicitacao esperado)
    {
        var id = await api.SolicitacaoDe((await api.Registrar()).Id);

        var resposta = await (await api.Admin()).PostAsync($"/api/solicitacoes/{id}/{acao}", content: null);

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        Assert.Contains(await Listar($"?status={esperado}"), s => s.Id == id && s.Justificativa == null);
    }

    [Fact]
    public async Task Justificativa_com_caractere_nulo_retorna_400()
    {
        var id = await api.SolicitacaoDe((await api.Registrar()).Id);

        Assert.Equal(HttpStatusCode.BadRequest, (await Analisar(id, "rejeitar", "a\0b")).StatusCode);
    }
}
