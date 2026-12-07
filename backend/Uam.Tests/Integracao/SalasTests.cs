using System.Net;
using System.Net.Http.Json;
using Uam.Api.Contracts;

namespace Uam.Tests.Integracao;

/// <summary>RF06–RF09 e RF32: salas.</summary>
public class SalasTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static object Dados(string nome, int tipoSalaId = 1, int capacidade = 30, string localizacao = "Bloco A",
        DateTime? atualizadoEm = null) => new { nome, tipoSalaId, capacidade, localizacao, atualizadoEm };

    private static string NovoNome() => $"Sala {Guid.NewGuid():N}";

    private static async Task<SalaResponse> Ler(HttpResponseMessage resposta)
    {
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<SalaResponse>(ApiFactory.Json))!;
    }

    private static async Task<List<SalaResponse>> Listar(HttpClient cliente, string query) =>
        (await cliente.GetFromJsonAsync<List<SalaResponse>>($"/api/salas{query}", ApiFactory.Json))!;

    private async Task<HttpClient> Aluno() => api.ComToken((await api.Entrar((await api.Aprovado()).Email)).Token);

    [Fact]
    public async Task Tipos_sao_a_lista_fixa()
    {
        var tipos = await (await Aluno()).GetFromJsonAsync<List<TipoSalaResponse>>("/api/tipos-sala", ApiFactory.Json);

        Assert.Equal(["Auditório", "Laboratório", "Sala de aula"], tipos!.Select(t => t.Nome));
    }

    [Fact]
    public async Task Admin_cadastra_e_altera()
    {
        var admin = await api.Admin();
        var resposta = await admin.PostAsJsonAsync("/api/salas", Dados(NovoNome()));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var sala = await Ler(resposta);
        Assert.Equal(("Laboratório", true), (sala.TipoSala, sala.Ativa));

        var nome = NovoNome();
        var url = $"/api/salas/{sala.Id}";
        var alterada = await Ler(await admin.PutAsJsonAsync(url, Dados(nome, 2, 80, "Bloco B", sala.AtualizadoEm)));
        Assert.Equal((nome, "Auditório", 80, "Bloco B"),
            (alterada.Nome, alterada.TipoSala, alterada.Capacidade, alterada.Localizacao));

        var antiga = await admin.PutAsJsonAsync(url, Dados(nome, atualizadoEm: sala.AtualizadoEm));
        Assert.Equal(HttpStatusCode.Conflict, antiga.StatusCode);
    }

    [Fact]
    public async Task Nome_repetido_retorna_409_sem_diferenciar_maiusculas()
    {
        var admin = await api.Admin();
        var nome = NovoNome();
        await Ler(await admin.PostAsJsonAsync("/api/salas", Dados(nome)));
        var outra = await Ler(await admin.PostAsJsonAsync("/api/salas", Dados(NovoNome())));

        var post = await admin.PostAsJsonAsync("/api/salas", Dados($" {nome.ToUpperInvariant()} "));
        var put = await admin.PutAsJsonAsync($"/api/salas/{outra.Id}", Dados(nome));

        Assert.Equal(HttpStatusCode.Conflict, post.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, put.StatusCode);
    }

    [Theory]
    [InlineData("", 1, 30, "Bloco A")]
    [InlineData("Nome", 99, 30, "Bloco A")]
    [InlineData("Nome", 1, 0, "Bloco A")]
    [InlineData("Nome", 1, 100001, "Bloco A")]
    [InlineData("Nome", 1, 30, "")]
    public async Task Dados_invalidos_retornam_400(string nome, int tipo, int capacidade, string localizacao)
    {
        var resposta = await (await api.Admin()).PostAsJsonAsync("/api/salas", Dados(nome, tipo, capacidade, localizacao));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Sala_desativada_some_para_nao_admin_e_pode_ser_reativada()
    {
        var admin = await api.Admin();
        var aluno = await Aluno();
        var sala = await Ler(await admin.PostAsJsonAsync("/api/salas", Dados(NovoNome())));
        var url = $"/api/salas/{sala.Id}";
        var busca = $"?nome={Uri.EscapeDataString(sala.Nome)}";

        Assert.False((await Ler(await admin.PostAsync($"{url}/desativar", null))).Ativa);
        Assert.Empty(await Listar(aluno, busca));
        Assert.Empty(await Listar(aluno, $"{busca}&ativa=false"));
        Assert.Equal(HttpStatusCode.NotFound, (await aluno.GetAsync(url)).StatusCode);
        Assert.Single(await Listar(admin, $"{busca}&ativa=false"));

        Assert.True((await Ler(await admin.PostAsync($"{url}/reativar", null))).Ativa);
        Assert.Single(await Listar(aluno, busca));
    }

    [Fact]
    public async Task Busca_por_nome_tipo_e_capacidade_minima()
    {
        var admin = await api.Admin();
        var marca = Guid.NewGuid().ToString("N")[..10];
        var pequena = await Ler(await admin.PostAsJsonAsync("/api/salas", Dados($"B {marca}", 1, 20)));
        var grande = await Ler(await admin.PostAsJsonAsync("/api/salas", Dados($"A {marca}", 2, 200)));
        var busca = $"?nome={marca.ToUpperInvariant()}";

        Assert.Equal([grande.Id, pequena.Id], (await Listar(admin, busca)).Select(s => s.Id));
        Assert.Equal(pequena.Id, Assert.Single(await Listar(admin, $"{busca}&tipoSalaId=1")).Id);
        Assert.Equal(grande.Id, Assert.Single(await Listar(admin, $"{busca}&capacidadeMinima=21")).Id);
    }

    [Fact]
    public async Task Filtros_de_tipo_e_capacidade_nao_mostram_inativas_ao_aluno()
    {
        var admin = await api.Admin();
        var marca = Guid.NewGuid().ToString("N")[..10];
        var ativa = await Ler(await admin.PostAsJsonAsync("/api/salas", Dados($"A {marca}", 2, 500)));
        var inativa = await Ler(await admin.PostAsJsonAsync("/api/salas", Dados($"I {marca}", 2, 500)));
        (await admin.PostAsync($"/api/salas/{inativa.Id}/desativar", null)).EnsureSuccessStatusCode();
        var aluno = await Aluno();

        foreach (var filtro in new[] { "tipoSalaId=2", "capacidadeMinima=500", "tipoSalaId=2&capacidadeMinima=500&ativa=false" })
        {
            var ids = (await Listar(aluno, $"?{filtro}")).Select(s => s.Id).ToList();
            Assert.Contains(ativa.Id, ids);
            Assert.DoesNotContain(inativa.Id, ids);
        }
    }

    [Fact]
    public async Task Desativacoes_e_reativacoes_simultaneas_sao_idempotentes()
    {
        var admin = await api.Admin();
        var sala = await Ler(await admin.PostAsJsonAsync("/api/salas", Dados(NovoNome())));

        foreach (var (acao, ativa) in new[] { ("desativar", false), ("reativar", true) })
        {
            var respostas = await Task.WhenAll(Enumerable.Range(0, 8)
                .Select(_ => admin.PostAsync($"/api/salas/{sala.Id}/{acao}", null)));
            var salas = await Task.WhenAll(respostas.Select(Ler));

            Assert.All(salas, s => Assert.Equal(ativa, s.Ativa));
            // Só um pedido grava: todos veem a mesma versão.
            Assert.Single(salas.Select(s => s.AtualizadoEm).Distinct());
        }
    }

    [Fact]
    public async Task Somente_admin_altera_e_consulta_exige_login()
    {
        var aluno = await Aluno();

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/salas")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await aluno.PostAsJsonAsync("/api/salas", Dados(NovoNome()))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await aluno.PutAsJsonAsync("/api/salas/1", Dados(NovoNome()))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await aluno.PostAsync("/api/salas/1/desativar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await aluno.PostAsync("/api/salas/1/reativar", null)).StatusCode);
    }
}
