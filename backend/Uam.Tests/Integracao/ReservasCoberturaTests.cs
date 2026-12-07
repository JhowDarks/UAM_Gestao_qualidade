using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Uam.Api.Contracts;
using Uam.Api.Domain;

namespace Uam.Tests.Integracao;

/// <summary>Cobertura complementar de reservas (RF10–RF18, RF34 e decisões 1–3).</summary>
public class ReservasCoberturaTests : IClassFixture<ApiFactory>
{
    private const string Dia = "2030-05-10";
    private readonly ApiFactory api;

    public ReservasCoberturaTests(ApiFactory api)
    {
        this.api = api;
        Agora("2030-05-01T08:00");
    }

    private void Agora(string local) => api.Tempo.Fixar(DateTime.Parse(local, CultureInfo.InvariantCulture));

    private async Task<(int Id, string Email, HttpClient Http)> NovoProfessor()
    {
        var usuario = await api.Aprovado("PROFESSOR");
        return (usuario.Id, usuario.Email, api.ComToken((await api.Entrar(usuario.Email)).Token));
    }

    private async Task<HttpClient> Professor() => (await NovoProfessor()).Http;

    private async Task<int> NovaSala(int capacidade = 30)
    {
        var resposta = await (await api.Admin()).PostAsJsonAsync("/api/salas",
            new { nome = $"Sala {Guid.NewGuid():N}", tipoSalaId = 1, capacidade, localizacao = "Bloco A" });
        return (await Ler<SalaResponse>(resposta)).Id;
    }

    private static Dictionary<string, object?> Dados(int salaId, string inicio = "10:00", string fim = "11:00",
        string data = Dia, int limite = 20) => new()
        {
            ["nome"] = "Atividade", ["descricao"] = "Descrição", ["tipoAtividadeId"] = 1, ["salaId"] = salaId,
            ["data"] = data, ["horaInicio"] = inicio, ["horaFim"] = fim, ["limiteParticipantes"] = limite,
        };

    private static Dictionary<string, object?> Com(Dictionary<string, object?> dados, string campo, object? valor)
    {
        dados[campo] = valor;
        return dados;
    }

    private static async Task<T> Ler<T>(HttpResponseMessage resposta)
    {
        Assert.True(resposta.IsSuccessStatusCode, $"{resposta.StatusCode}: {await resposta.Content.ReadAsStringAsync()}");
        return (await resposta.Content.ReadFromJsonAsync<T>(ApiFactory.Json))!;
    }

    private static async Task<ReservaResponse> Criar(HttpClient professor, object dados) =>
        await Ler<ReservaResponse>(await professor.PostAsJsonAsync("/api/reservas", dados));

    private static async Task<string> Erro(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        var texto = await resposta.Content.ReadAsStringAsync();
        Assert.True(esperado == resposta.StatusCode, $"{resposta.StatusCode}: {texto}");
        return JsonDocument.Parse(texto).RootElement.ToString();
    }

    private static Task<List<ReservaResponse>> Lista(HttpClient cliente, string url) =>
        cliente.GetFromJsonAsync<List<ReservaResponse>>(url, ApiFactory.Json)!;

    [Theory]
    [InlineData("GET", "/api/tipos-atividade")]
    [InlineData("GET", "/api/salas/disponibilidade?data=2030-05-10&horaInicio=10:00&horaFim=11:00")]
    [InlineData("GET", "/api/salas/1/agenda?data=2030-05-10")]
    [InlineData("GET", "/api/salas/1/desativacao")]
    [InlineData("GET", "/api/usuarios/1/desativacao")]
    [InlineData("GET", "/api/reservas/1")]
    [InlineData("GET", "/api/reservas/minhas")]
    [InlineData("POST", "/api/reservas")]
    [InlineData("PUT", "/api/reservas/1")]
    [InlineData("POST", "/api/reservas/1/cancelar")]
    public async Task Anonimo_recebe_401(string metodo, string url)
    {
        var resposta = await api.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(metodo), url));
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/salas/disponibilidade?data=2030-05-10&horaInicio=10:00&horaFim=11:00")]
    [InlineData("GET", "/api/salas/1/agenda?data=2030-05-10")]
    [InlineData("GET", "/api/salas/1/desativacao")]
    [InlineData("GET", "/api/usuarios/1/desativacao")]
    [InlineData("GET", "/api/reservas/1")]
    [InlineData("GET", "/api/reservas/minhas")]
    [InlineData("POST", "/api/reservas")]
    [InlineData("PUT", "/api/reservas/1")]
    [InlineData("POST", "/api/reservas/1/cancelar")]
    public async Task Aluno_recebe_403(string metodo, string url)
    {
        var usuario = await api.Aprovado("ALUNO");
        var aluno = api.ComToken((await api.Entrar(usuario.Email)).Token);
        var pedido = new HttpRequestMessage(new HttpMethod(metodo), url) { Content = JsonContent.Create(Dados(1)) };
        Assert.Equal(HttpStatusCode.Forbidden, (await aluno.SendAsync(pedido)).StatusCode);
    }

    [Fact]
    public async Task Professor_nao_ve_previas_e_admin_nao_tem_minhas()
    {
        var professor = await Professor();
        var admin = await api.Admin();
        Assert.Equal(HttpStatusCode.Forbidden, (await professor.GetAsync("/api/salas/1/desativacao")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await professor.GetAsync("/api/usuarios/1/desativacao")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/reservas/minhas")).StatusCode);
    }

    [Fact]
    public async Task Inexistentes_retornam_404()
    {
        var professor = await Professor();
        var admin = await api.Admin();
        var sala = await NovaSala();

        await Erro(await professor.GetAsync("/api/reservas/999999"), HttpStatusCode.NotFound);
        await Erro(await professor.PutAsJsonAsync("/api/reservas/999999", Dados(sala)), HttpStatusCode.NotFound);
        await Erro(await professor.PostAsync("/api/reservas/999999/cancelar", null), HttpStatusCode.NotFound);
        await Erro(await professor.GetAsync($"/api/salas/999999/agenda?data={Dia}"), HttpStatusCode.NotFound);
        await Erro(await admin.GetAsync("/api/salas/999999/desativacao"), HttpStatusCode.NotFound);
        await Erro(await admin.GetAsync("/api/usuarios/999999/desativacao"), HttpStatusCode.NotFound);

        await Ler<SalaResponse>(await admin.PostAsync($"/api/salas/{sala}/desativar", null));
        await Erro(await professor.GetAsync($"/api/salas/{sala}/agenda?data={Dia}"), HttpStatusCode.NotFound);
        Assert.Empty(await Lista(admin, $"/api/salas/{sala}/agenda?data={Dia}"));
    }

    [Theory]
    [InlineData("nome", null)]
    [InlineData("nome", "   ")]
    [InlineData("descricao", "")]
    [InlineData("descricao", "a\u0000b")]
    [InlineData("tipoAtividadeId", null)]
    [InlineData("salaId", null)]
    [InlineData("data", null)]
    [InlineData("data", "2030-02-30")]
    [InlineData("horaInicio", null)]
    [InlineData("horaInicio", "10:00:30")]
    [InlineData("horaFim", null)]
    [InlineData("horaFim", "24:00")]
    [InlineData("limiteParticipantes", null)]
    public async Task Campos_invalidos_retornam_400_sem_gravar(string campo, string? valor)
    {
        var professor = await Professor();
        var sala = await NovaSala();

        await Erro(await professor.PostAsJsonAsync("/api/reservas", Com(Dados(sala), campo, valor)), HttpStatusCode.BadRequest);

        Assert.Empty(await Lista(professor, "/api/reservas/minhas"));
    }

    [Fact]
    public async Task Textos_respeitam_limites_e_sao_aparados()
    {
        var professor = await Professor();
        var sala = await NovaSala();

        foreach (var (campo, maximo) in new[] { ("nome", 100), ("descricao", 1000) })
            await Erro(await professor.PostAsJsonAsync("/api/reservas",
                Com(Dados(sala), campo, new string('a', maximo + 1))), HttpStatusCode.BadRequest);

        var dados = Com(Com(Dados(sala, limite: 30), "nome", new string('n', 100)), "descricao", new string('d', 1000));
        var criada = await Criar(professor, dados);
        Assert.Equal((100, 1000, 30), (criada.Nome.Length, criada.Descricao.Length, criada.LimiteParticipantes));

        var aparada = await Criar(professor, Com(Dados(sala, "12:00", "13:00", limite: 1), "nome", "  Aula  "));
        Assert.Equal("Aula", aparada.Nome);
    }

    [Fact]
    public async Task Seis_horas_exatas_sao_aceitas_no_mesmo_dia()
    {
        var professor = await Professor();
        var sala = await NovaSala();
        Agora($"{Dia}T08:00");
        await Criar(professor, Dados(sala, "14:00", "15:00"));
    }

    [Fact]
    public async Task Data_passada_e_recusada_e_hoje_segue_o_fuso_de_sao_paulo()
    {
        var professor = await Professor();
        var sala = await NovaSala();
        // 22h em São Paulo já é o dia seguinte em UTC.
        Agora($"{Dia}T22:00");

        await Erro(await professor.PostAsJsonAsync("/api/reservas", Dados(sala, data: "2030-05-09")), HttpStatusCode.BadRequest);
        var detalhe = await Erro(await professor.PostAsJsonAsync("/api/reservas", Dados(sala, "23:00", "23:30")),
            HttpStatusCode.BadRequest);
        Assert.Contains("6 horas", detalhe);
        await Criar(professor, Dados(sala, "00:00", "01:00", data: "2030-05-11"));
    }

    [Fact]
    public async Task Alteracao_valida_conflitos_e_mensagens_sem_gravar()
    {
        var (ana, bia) = (await Professor(), await Professor());
        var (sala, outra) = (await NovaSala(), await NovaSala(capacidade: 10));
        await Criar(bia, Dados(sala));
        await Criar(ana, Dados(outra, "14:00", "15:00", limite: 5));
        var minha = await Criar(ana, Dados(sala, "12:00", "13:00"));
        var url = $"/api/reservas/{minha.Id}";

        Assert.Contains("A sala já está reservada", await Erro(
            await ana.PutAsJsonAsync(url, Dados(sala, "10:30", "11:30")), HttpStatusCode.Conflict));
        Assert.Contains("outra reserva nesse horário", await Erro(
            await ana.PutAsJsonAsync(url, Dados(sala, "14:30", "15:30")), HttpStatusCode.Conflict));
        Assert.Contains("entre 1 e 10", await Erro(
            await ana.PutAsJsonAsync(url, Dados(outra, "12:00", "13:00", limite: 11)), HttpStatusCode.BadRequest));

        var atual = await ana.GetFromJsonAsync<ReservaResponse>(url, ApiFactory.Json);
        Assert.Equal((sala, new TimeOnly(12, 0), 20), (atual!.SalaId, atual.HoraInicio, atual.LimiteParticipantes));

        // Encostar nas duas pontas é permitido.
        await Ler<ReservaResponse>(await ana.PutAsJsonAsync(url, Dados(sala, "11:00", "12:00")));
    }

    [Fact]
    public async Task Cancelada_libera_o_horario()
    {
        var (ana, bia) = (await Professor(), await Professor());
        var sala = await NovaSala();
        var reserva = await Criar(ana, Dados(sala));

        var cancelada = await Ler<ReservaResponse>(await ana.PostAsync($"/api/reservas/{reserva.Id}/cancelar", null));
        Assert.NotNull(cancelada.CanceladaEm);
        await Criar(bia, Dados(sala));
    }

    [Fact]
    public async Task Admin_cancela_reserva_de_qualquer_professor_inclusive_em_andamento()
    {
        var professor = await Professor();
        var sala = await NovaSala();
        var reserva = await Criar(professor, Dados(sala));
        Agora($"{Dia}T10:30");

        var cancelada = await Ler<ReservaResponse>(
            await (await api.Admin()).PostAsync($"/api/reservas/{reserva.Id}/cancelar", null));

        Assert.Equal((StatusReserva.CANCELADA, true, false), (cancelada.Status, cancelada.Iniciada, cancelada.Encerrada));
    }

    [Fact]
    public async Task Edicao_com_versao_antiga_retorna_409_e_simultaneas_aceitam_uma()
    {
        var professor = await Professor();
        var sala = await NovaSala();
        var reserva = await Criar(professor, Dados(sala));
        var url = $"/api/reservas/{reserva.Id}";

        Agora("2030-05-01T09:00");
        var status = await Task.WhenAll(Enumerable.Range(0, 6).Select(async i => (await professor.PutAsJsonAsync(url,
            Com(Com(Dados(sala), "nome", $"Edição {i}"), "atualizadoEm", reserva.AtualizadoEm))).StatusCode));

        Assert.Single(status, s => s == HttpStatusCode.OK);
        Assert.Equal(5, status.Count(s => s == HttpStatusCode.Conflict));
        Assert.Contains("alterada por outra pessoa", await Erro(await professor.PutAsJsonAsync(url,
            Com(Dados(sala), "atualizadoEm", reserva.AtualizadoEm)), HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Alteracoes_simultaneas_para_o_mesmo_horario_aceitam_uma()
    {
        var sala = await NovaSala();
        var pedidos = new List<(HttpClient Http, int Id)>();
        for (var i = 0; i < 5; i++)
        {
            var professor = await Professor();
            pedidos.Add((professor, (await Criar(professor, Dados(await NovaSala()))).Id));
        }

        var status = await Task.WhenAll(pedidos.Select(async p =>
            (await p.Http.PutAsJsonAsync($"/api/reservas/{p.Id}", Dados(sala))).StatusCode));

        Assert.Single(status, s => s == HttpStatusCode.OK);
        Assert.Equal(4, status.Count(s => s == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Minhas_filtra_por_periodo_inclusivo_status_e_sala_em_ordem()
    {
        var (ana, bia) = (await Professor(), await Professor());
        var (sala, outra) = (await NovaSala(), await NovaSala());
        var c = await Criar(ana, Dados(sala, data: "2030-05-12"));
        var b = await Criar(ana, Dados(outra, "14:00", "15:00"));
        var a = await Criar(ana, Dados(sala));
        await Criar(bia, Dados(sala, "16:00", "17:00"));
        await Ler<ReservaResponse>(await ana.PostAsync($"/api/reservas/{c.Id}/cancelar", null));

        async Task<int[]> Ids(string filtro) =>
            (await Lista(ana, $"/api/reservas/minhas{filtro}")).Select(r => r.Id).ToArray();

        Assert.Equal([a.Id, b.Id, c.Id], await Ids(""));
        Assert.Equal([a.Id, b.Id], await Ids($"?de={Dia}&ate={Dia}"));
        Assert.Equal([c.Id], await Ids("?de=2030-05-11"));
        Assert.Equal([a.Id, b.Id], await Ids("?ate=2030-05-11"));
        Assert.Equal([a.Id, c.Id], await Ids($"?salaId={sala}"));
        Assert.Equal([c.Id], await Ids($"?status=CANCELADA&salaId={sala}"));
        await Erro(await ana.GetAsync("/api/reservas/minhas?de=2030-05-12&ate=2030-05-10"), HttpStatusCode.BadRequest);
        await Erro(await ana.GetAsync("/api/reservas/minhas?status=XYZ"), HttpStatusCode.BadRequest);
        await Erro(await ana.GetAsync("/api/reservas/minhas?de=ontem"), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Agenda_ordena_por_inicio_e_exige_data()
    {
        var professor = await Professor();
        var sala = await NovaSala();
        await Criar(professor, Dados(sala, "14:00", "15:00"));
        await Criar(professor, Dados(sala, "08:00", "09:00"));
        await Criar(professor, Dados(sala, data: "2030-05-11"));

        var agenda = await Lista(await api.Admin(), $"/api/salas/{sala}/agenda?data={Dia}");

        Assert.Equal([new TimeOnly(8, 0), new TimeOnly(14, 0)], agenda.Select(r => r.HoraInicio));
        await Erro(await professor.GetAsync($"/api/salas/{sala}/agenda"), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Disponibilidade_respeita_filtros_bordas_e_reserva_ignorada()
    {
        var professor = await Professor();
        var admin = await api.Admin();
        var (pequena, grande, inativa) = (await NovaSala(10), await NovaSala(50), await NovaSala(50));
        var reserva = await Criar(professor, Dados(grande));
        await Ler<SalaResponse>(await admin.PostAsync($"/api/salas/{inativa}/desativar", null));

        async Task<List<int>> Livres(string inicio, string fim, string extra = "") =>
            (await professor.GetFromJsonAsync<List<SalaResponse>>(
                $"/api/salas/disponibilidade?data={Dia}&horaInicio={inicio}&horaFim={fim}{extra}", ApiFactory.Json))!
            .Select(s => s.Id).ToList();

        var livres = await Livres("11:00", "12:00");
        Assert.Contains(grande, livres);
        Assert.DoesNotContain(inativa, livres);
        Assert.Contains(grande, await Livres("09:00", "10:00"));
        Assert.DoesNotContain(grande, await Livres("09:00", "12:00"));
        Assert.Contains(grande, await Livres("10:00", "11:00", $"&ignorarReservaId={reserva.Id}"));
        Assert.DoesNotContain(pequena, await Livres("12:00", "13:00", "&capacidadeMinima=11"));
        Assert.Contains(pequena, await Livres("12:00", "13:00", "&capacidadeMinima=10&tipoSalaId=1"));
        Assert.Empty(await Livres("12:00", "13:00", "&tipoSalaId=999999"));

        await Erro(await professor.GetAsync($"/api/salas/disponibilidade?data={Dia}&horaInicio=11:00&horaFim=11:00"),
            HttpStatusCode.BadRequest);
        await Erro(await professor.GetAsync($"/api/salas/disponibilidade?data={Dia}&horaInicio=11:00"),
            HttpStatusCode.BadRequest);
        await Erro(await professor.GetAsync("/api/salas/disponibilidade?horaInicio=10:00&horaFim=11:00"),
            HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Capacidade_ignora_canceladas_e_resume_lista_longa()
    {
        var professor = await Professor();
        var admin = await api.Admin();
        var sala = await NovaSala(30);
        var ids = new List<int>();
        for (var h = 8; h < 15; h++)
            ids.Add((await Criar(professor, Dados(sala, $"{h:00}:00", $"{h + 1:00}:00"))).Id);
        Task<HttpResponseMessage> Capacidade(int capacidade) => admin.PutAsJsonAsync($"/api/salas/{sala}",
            new { nome = $"Sala {sala} {capacidade}", tipoSalaId = 1, capacidade, localizacao = "Bloco A" });

        var recusa = await Erro(await Capacidade(5), HttpStatusCode.Conflict);
        Assert.Contains("e mais 2", recusa);
        Assert.Equal(7, JsonDocument.Parse(recusa).RootElement.GetProperty("reservas").GetArrayLength());

        foreach (var id in ids)
            await Ler<ReservaResponse>(await professor.PostAsync($"/api/reservas/{id}/cancelar", null));
        await Ler<SalaResponse>(await Capacidade(5));
    }

    [Fact]
    public async Task Reducao_de_capacidade_simultanea_com_criacao_mantem_a_regra()
    {
        var admin = await api.Admin();
        var professores = new List<HttpClient>();
        for (var i = 0; i < 5; i++)
            professores.Add(await Professor());

        for (var rodada = 0; rodada < 3; rodada++)
        {
            var sala = await NovaSala(30);
            var data = $"2030-07-{rodada + 1:00}";
            var criacoes = professores.Select((p, i) =>
                p.PostAsJsonAsync("/api/reservas", Dados(sala, $"{10 + i}:00", $"{11 + i}:00", data))).ToList();
            var reducao = admin.PutAsJsonAsync($"/api/salas/{sala}",
                new { nome = $"Reduzida {sala}", tipoSalaId = 1, capacidade = 10, localizacao = "Bloco A" });

            var status = (await Task.WhenAll(criacoes)).Select(r => r.StatusCode).ToList();
            var resultado = (await reducao).StatusCode;

            var agenda = await Lista(admin, $"/api/salas/{sala}/agenda?data={data}");
            var capacidade = (await admin.GetFromJsonAsync<SalaResponse>($"/api/salas/{sala}", ApiFactory.Json))!.Capacidade;
            Assert.All(status, s => Assert.True(s is HttpStatusCode.Created or HttpStatusCode.BadRequest, s.ToString()));
            Assert.True(resultado is HttpStatusCode.OK or HttpStatusCode.Conflict, resultado.ToString());
            Assert.All(agenda, r => Assert.True(r.LimiteParticipantes <= capacidade));
        }
    }

    [Theory]
    [InlineData("ADMIN", "ATIVO", 1)]
    [InlineData("ALUNO", "INATIVO", 1)]
    [InlineData("PROFESSOR", "ATIVO", 0)]
    public async Task Edicao_de_professor_cancela_apenas_se_deixa_de_lecionar(string perfil, string status, int canceladas)
    {
        var professor = await NovoProfessor();
        var admin = await api.Admin();
        var sala = await NovaSala();
        await Criar(professor.Http, Dados(sala));

        var resposta = await Ler<UsuarioAtualizadoResponse>(await admin.PutAsJsonAsync($"/api/usuarios/{professor.Id}",
            new { nome = "Outro Nome", email = ApiFactory.NovoEmail(), perfil, status }));

        Assert.Equal(canceladas, resposta.ReservasCanceladas);
        Assert.Equal(1 - canceladas, (await Lista(admin, $"/api/salas/{sala}/agenda?data={Dia}")).Count);
    }

    [Fact]
    public async Task Inativar_professor_e_desativar_sala_ao_mesmo_tempo_nao_falha()
    {
        var admin = await api.Admin();
        for (var rodada = 0; rodada < 8; rodada++)
        {
            var professor = await NovoProfessor();
            var sala = await NovaSala();
            for (var h = 8; h < 18; h++)
                await Criar(professor.Http, Dados(sala, $"{h:00}:00", $"{h + 1:00}:00", $"2030-08-{rodada + 1:00}"));

            var respostas = await Task.WhenAll(
                admin.PostAsync($"/api/salas/{sala}/desativar", null),
                admin.PutAsJsonAsync($"/api/usuarios/{professor.Id}",
                    new { nome = "Pessoa", email = professor.Email, perfil = "PROFESSOR", status = "INATIVO" }));

            Assert.All(respostas, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        }
    }

    [Theory]
    [InlineData("hora_fim = hora_inicio", PostgresErrorCodes.CheckViolation)]
    [InlineData("limite_participantes = 0", PostgresErrorCodes.CheckViolation)]
    [InlineData("status = 'OUTRO'", PostgresErrorCodes.CheckViolation)]
    [InlineData("hora_inicio = '09:00', hora_fim = '10:30'", PostgresErrorCodes.ExclusionViolation)]
    public async Task Banco_garante_as_restricoes(string alteracao, string erro)
    {
        var professor = await Professor();
        var sala = await NovaSala();
        var data = $"2030-09-{Random.Shared.Next(1, 28):00}";
        // Salas e professores são únicos por teste: só as duas reservas abaixo podem colidir.
        await Criar(professor, Dados(sala, "08:00", "09:30", data));
        var segunda = await Criar(professor, Dados(sala, "10:00", "11:00", data));

#pragma warning disable EF1002 // texto fixo do próprio teste
        var excecao = await Assert.ThrowsAsync<PostgresException>(() => api.NoBanco(db =>
            db.Database.ExecuteSqlRawAsync($"UPDATE reserva SET {alteracao} WHERE id = {segunda.Id}")));
#pragma warning restore EF1002
        Assert.Equal(erro, excecao.SqlState);
    }
}
