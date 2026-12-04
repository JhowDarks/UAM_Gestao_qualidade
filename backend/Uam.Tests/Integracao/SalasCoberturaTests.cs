using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Uam.Api.Contracts;
using Uam.Api.Domain;

namespace Uam.Tests.Integracao;

/// <summary>RF06–RF09 e RF32: limites, autorização, erros, concorrência e restrições do banco.</summary>
public class SalasCoberturaTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static object Dados(string? nome, int? tipoSalaId = 1, int? capacidade = 30, string? localizacao = "Bloco A",
        DateTime? atualizadoEm = null) => new { nome, tipoSalaId, capacidade, localizacao, atualizadoEm };

    private static string Marca() => Guid.NewGuid().ToString("N")[..10];

    private static async Task<SalaResponse> Ler(HttpResponseMessage resposta)
    {
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<SalaResponse>(ApiFactory.Json))!;
    }

    private static async Task<List<SalaResponse>> Listar(HttpClient cliente, string query) =>
        (await cliente.GetFromJsonAsync<List<SalaResponse>>($"/api/salas{query}", ApiFactory.Json))!;

    private async Task<SalaResponse> Criar(string? nome = null, int tipo = 1, int capacidade = 30) =>
        await Ler(await (await api.Admin()).PostAsJsonAsync("/api/salas", Dados(nome ?? $"Sala {Marca()}", tipo, capacidade)));

    private async Task<HttpClient> Como(string perfil) =>
        api.ComToken((await api.Entrar((await api.Aprovado(perfil)).Email)).Token);

    private static HttpRequestMessage Requisicao(string metodo, string rota) => new(new HttpMethod(metodo), rota)
    {
        Content = metodo == "GET" ? null : JsonContent.Create(Dados($"Sala {Marca()}")),
    };

    public static TheoryData<string, string> Escrita => new()
    {
        { "POST", "/api/salas" },
        { "PUT", "/api/salas/{id}" },
        { "POST", "/api/salas/{id}/desativar" },
        { "POST", "/api/salas/{id}/reativar" },
    };

    public static TheoryData<string, string> Todas
    {
        get
        {
            var dados = Escrita;
            dados.Add("GET", "/api/salas");
            dados.Add("GET", "/api/salas/{id}");
            dados.Add("GET", "/api/tipos-sala");
            return dados;
        }
    }

    [Theory]
    [MemberData(nameof(Todas))]
    public async Task Anonimo_recebe_401(string metodo, string rota)
    {
        var resposta = await api.CreateClient().SendAsync(Requisicao(metodo, rota.Replace("{id}", "1")));

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Escrita))]
    public async Task Aluno_e_professor_nao_alteram_salas(string metodo, string rota)
    {
        var sala = await Criar();

        foreach (var perfil in new[] { "ALUNO", "PROFESSOR" })
        {
            var resposta = await (await Como(perfil)).SendAsync(Requisicao(metodo, rota.Replace("{id}", $"{sala.Id}")));
            Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        }

        Assert.Equal(sala.AtualizadoEm.Ticks / 10, (await Ler(await (await api.Admin()).GetAsync($"/api/salas/{sala.Id}"))).AtualizadoEm.Ticks / 10);
    }

    [Theory]
    [InlineData("ALUNO")]
    [InlineData("PROFESSOR")]
    public async Task Nao_admin_consulta_somente_salas_ativas(string perfil)
    {
        var marca = Marca();
        var ativa = await Criar($"A {marca}");
        var inativa = await Criar($"I {marca}");
        (await (await api.Admin()).PostAsync($"/api/salas/{inativa.Id}/desativar", null)).EnsureSuccessStatusCode();
        var cliente = await Como(perfil);

        foreach (var filtro in new[] { "", "&ativa=false", "&ativa=true" })
            Assert.Equal(ativa.Id, Assert.Single(await Listar(cliente, $"?nome={marca}{filtro}")).Id);
        Assert.Equal(ativa.Id, (await Ler(await cliente.GetAsync($"/api/salas/{ativa.Id}"))).Id);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync($"/api/salas/{inativa.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/api/tipos-sala")).StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/salas/999999")]
    [InlineData("PUT", "/api/salas/999999")]
    [InlineData("POST", "/api/salas/999999/desativar")]
    [InlineData("POST", "/api/salas/999999/reativar")]
    public async Task Sala_inexistente_retorna_404(string metodo, string rota)
    {
        var resposta = await (await api.Admin()).SendAsync(Requisicao(metodo, rota));

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Contains("Sala não encontrada.", await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Cadastro_aceita_limites_apara_espacos_e_informa_location()
    {
        var admin = await api.Admin();
        var nome = Marca().PadRight(100, 'n');
        var local = new string('l', 150);

        var resposta = await admin.PostAsJsonAsync("/api/salas", Dados(nome, 3, 1, local));
        var aparada = await Ler(await admin.PostAsJsonAsync("/api/salas", Dados("  Ap " + nome[..10] + "  ", 3, 1, "  B  ")));
        var sala = await Ler(resposta);
        var maxima = await Ler(await admin.PostAsJsonAsync("/api/salas", Dados(Marca(), 3, 100_000)));

        Assert.Equal((nome, local, 1, "Sala de aula"), (sala.Nome, sala.Localizacao, sala.Capacidade, sala.TipoSala));
        Assert.Equal(100_000, maxima.Capacidade);
        Assert.Equal(("Ap " + nome[..10], "B"), (aparada.Nome, aparada.Localizacao));
        Assert.Equal(sala.Nome, (await Ler(await admin.GetAsync(resposta.Headers.Location))).Nome);
    }

    public static TheoryData<string?, int?, int?, string?> Invalidos => new()
    {
        { null, 1, 30, "A" },
        { "   ", 1, 30, "A" },
        { new string('n', 101), 1, 30, "A" },
        { "a\0b", 1, 30, "A" },
        { "Inv", null, 30, "A" },
        { "Inv", 0, 30, "A" },
        { "Inv", 1, null, "A" },
        { "Inv", 1, -5, "A" },
        { "Inv", 1, 30, null },
        { "Inv", 1, 30, "   " },
        { "Inv", 1, 30, new string('l', 151) },
        { "Inv", 1, 30, "a\0b" },
    };

    [Theory]
    [MemberData(nameof(Invalidos))]
    public async Task Cadastro_e_alteracao_recusam_dados_invalidos_sem_gravar(string? nome, int? tipo, int? capacidade, string? local)
    {
        var admin = await api.Admin();
        var sala = await Criar();
        var antes = (await Listar(admin, "")).Count;

        var post = await admin.PostAsJsonAsync("/api/salas", Dados(nome, tipo, capacidade, local));
        var put = await admin.PutAsJsonAsync($"/api/salas/{sala.Id}", Dados(nome, tipo, capacidade, local));

        Assert.Equal(HttpStatusCode.BadRequest, post.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
        Assert.Equal(antes, (await Listar(admin, "")).Count);
        Assert.Equal(sala.Nome, (await Ler(await admin.GetAsync($"/api/salas/{sala.Id}"))).Nome);
    }

    [Fact]
    public async Task Mensagens_de_validacao_em_portugues()
    {
        var resposta = await (await api.Admin()).PostAsJsonAsync("/api/salas", Dados(null, null, 0, null));

        using var json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var erros = json.RootElement.GetProperty("errors").Deserialize<Dictionary<string, string[]>>()!;
        Assert.Equal("O campo Nome é obrigatório.", Assert.Single(erros["Nome"]));
        Assert.Equal("O campo TipoSalaId é obrigatório.", Assert.Single(erros["TipoSalaId"]));
        Assert.Equal("O campo Capacidade deve estar entre 1 e 100000.", Assert.Single(erros["Capacidade"]));
        Assert.Equal("O campo Localização é obrigatório.", Assert.Single(erros["Localizacao"]));
    }

    [Fact]
    public async Task Nome_de_sala_desativada_continua_reservado_inclusive_com_acentos()
    {
        var admin = await api.Admin();
        var marca = Marca();
        var sala = await Criar($"Ação {marca}");
        (await admin.PostAsync($"/api/salas/{sala.Id}/desativar", null)).EnsureSuccessStatusCode();

        var resposta = await admin.PostAsJsonAsync("/api/salas", Dados($"AÇÃO {marca.ToUpperInvariant()}"));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Contains("Já existe uma sala com esse nome.", await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Alteracao_sem_versao_mantem_situacao_e_permite_o_proprio_nome()
    {
        var admin = await api.Admin();
        var sala = await Criar();
        (await admin.PostAsync($"/api/salas/{sala.Id}/desativar", null)).EnsureSuccessStatusCode();

        var alterada = await Ler(await admin.PutAsJsonAsync($"/api/salas/{sala.Id}",
            new { nome = sala.Nome.ToUpperInvariant(), tipoSalaId = 2, capacidade = 5, localizacao = "B", ativa = true }));

        Assert.False(alterada.Ativa);
        Assert.Equal(sala.Nome.ToUpperInvariant(), alterada.Nome);
        Assert.Equal("Auditório", alterada.TipoSala);
    }

    [Fact]
    public async Task Desativar_e_reativar_sao_idempotentes_e_invalidam_a_versao_lida()
    {
        var admin = await api.Admin();
        var sala = await Criar();
        var url = $"/api/salas/{sala.Id}";

        var primeira = await Ler(await admin.PostAsync($"{url}/desativar", null));
        var segunda = await Ler(await admin.PostAsync($"{url}/desativar", null));
        var antiga = await admin.PutAsJsonAsync(url, Dados(sala.Nome, atualizadoEm: sala.AtualizadoEm));

        Assert.Equal(primeira.AtualizadoEm.Ticks / 10, segunda.AtualizadoEm.Ticks / 10);
        Assert.Equal(HttpStatusCode.Conflict, antiga.StatusCode);
        Assert.Contains("alterada por outra pessoa", await antiga.Content.ReadAsStringAsync());
        Assert.True((await Ler(await admin.PostAsync($"{url}/reativar", null))).Ativa);
        Assert.True((await Ler(await admin.PostAsync($"{url}/reativar", null))).Ativa);
    }

    [Fact]
    public async Task Cadastros_simultaneos_com_mesmo_nome_criam_uma_unica_sala()
    {
        var admin = await api.Admin();
        var nome = $"Sala {Marca()}";

        var respostas = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(i => admin.PostAsJsonAsync("/api/salas", Dados(i % 2 == 0 ? nome : nome.ToUpperInvariant()))));

        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(7, respostas.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Edicoes_simultaneas_da_mesma_versao_aceitam_somente_uma()
    {
        var admin = await api.Admin();

        for (var rodada = 0; rodada < 5; rodada++)
        {
            var sala = await Criar();
            var respostas = await Task.WhenAll(Enumerable.Range(1, 8).Select(i => admin.PutAsJsonAsync(
                $"/api/salas/{sala.Id}", Dados(sala.Nome, capacidade: i, atualizadoEm: sala.AtualizadoEm))));

            Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.OK);
            Assert.All(respostas, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
        }
    }

    [Fact]
    public async Task Busca_combina_filtros_inclui_o_limite_e_trata_curingas_como_texto()
    {
        var admin = await api.Admin();
        var marca = Marca();
        var lab = await Criar($"Lab {marca}", 1, 40);
        var auditorio = await Criar($"Aud {marca}", 2, 40);
        (await admin.PostAsync($"/api/salas/{auditorio.Id}/desativar", null)).EnsureSuccessStatusCode();

        Assert.Equal(2, (await Listar(admin, $"?nome=%20{marca}%20")).Count);
        Assert.Equal(2, (await Listar(admin, $"?nome={marca}&capacidadeMinima=40")).Count);
        Assert.Empty(await Listar(admin, $"?nome={marca}&capacidadeMinima=41"));
        Assert.Equal(lab.Id, Assert.Single(await Listar(admin, $"?nome={marca}&ativa=true")).Id);
        Assert.Equal(auditorio.Id, Assert.Single(await Listar(admin, $"?nome={marca}&ativa=false&tipoSalaId=2&capacidadeMinima=40")).Id);
        Assert.Empty(await Listar(admin, $"?nome={marca}&tipoSalaId=99"));
        Assert.Empty(await Listar(admin, "?nome=%25%25%25"));
        Assert.Empty(await Listar(admin, "?nome=___"));
    }

    [Theory]
    [InlineData("?capacidadeMinima=abc")]
    [InlineData("?capacidadeMinima=99999999999")]
    [InlineData("?tipoSalaId=x")]
    [InlineData("?ativa=talvez")]
    [InlineData("?nome=a%00b")]
    public async Task Filtro_invalido_retorna_400(string query)
    {
        var resposta = await (await api.Admin()).GetAsync($"/api/salas{query}");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Banco_garante_capacidade_positiva_nome_unico_e_tipo_em_uso()
    {
        var sala = await Criar();
        Task<int> Sql(FormattableString comando) => api.NoBanco(db => db.Database.ExecuteSqlAsync(comando));
        var outra = await Criar();

        var capacidade = await Assert.ThrowsAsync<PostgresException>(() => Sql($"UPDATE sala SET capacidade = 0 WHERE id = {sala.Id}"));
        var nome = await Assert.ThrowsAsync<PostgresException>(() => Sql($"UPDATE sala SET nome = upper({sala.Nome}) WHERE id = {outra.Id}"));
        var tipo = await Assert.ThrowsAsync<PostgresException>(() => Sql($"DELETE FROM tipo_sala WHERE id = {sala.TipoSalaId}"));

        Assert.Equal("ck_sala_capacidade", capacidade.ConstraintName);
        Assert.Equal("ux_sala_nome", nome.ConstraintName);
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, tipo.SqlState);
    }
}
