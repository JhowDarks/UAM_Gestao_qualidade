using System.Net;
using System.Net.Http.Json;
using Uam.Api.Contracts;
using Uam.Api.Domain;

namespace Uam.Tests.Integracao;

/// <summary>RF10–RF18 e RF34: reservas. Cada teste usa professores e salas próprios.</summary>
public class ReservasTests : IClassFixture<ApiFactory>
{
    private const string Dia = "2030-05-10";
    private readonly ApiFactory api;

    public ReservasTests(ApiFactory api)
    {
        this.api = api;
        Agora("2030-05-01T08:00");
    }

    private void Agora(string local) => api.Tempo.Fixar(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture));

    private async Task<HttpClient> Professor() =>
        api.ComToken((await api.Entrar((await api.Aprovado("PROFESSOR")).Email)).Token);

    private async Task<int> NovaSala(int capacidade = 30)
    {
        var resposta = await (await api.Admin()).PostAsJsonAsync("/api/salas",
            new { nome = $"Sala {Guid.NewGuid():N}", tipoSalaId = 1, capacidade, localizacao = "Bloco A" });
        return (await Ler<SalaResponse>(resposta)).Id;
    }

    private static object Dados(int salaId, string inicio = "10:00", string fim = "11:00", string data = Dia,
        int limite = 20, int tipo = 1) => new
        {
            nome = "Atividade", descricao = "Descrição", tipoAtividadeId = tipo, salaId, data,
            horaInicio = inicio, horaFim = fim, limiteParticipantes = limite,
        };

    private static async Task<T> Ler<T>(HttpResponseMessage resposta)
    {
        Assert.True(resposta.IsSuccessStatusCode, $"{resposta.StatusCode}: {await resposta.Content.ReadAsStringAsync()}");
        return (await resposta.Content.ReadFromJsonAsync<T>(ApiFactory.Json))!;
    }

    private static async Task<ReservaResponse> Criar(HttpClient professor, object dados) =>
        await Ler<ReservaResponse>(await professor.PostAsJsonAsync("/api/reservas", dados));

    private static async Task<HttpStatusCode> Status(HttpClient professor, object dados) =>
        (await professor.PostAsJsonAsync("/api/reservas", dados)).StatusCode;

    private static Task<List<ReservaResponse>> Lista(HttpClient cliente, string url) =>
        cliente.GetFromJsonAsync<List<ReservaResponse>>(url, ApiFactory.Json)!;

    [Fact]
    public async Task Cria_consulta_altera_e_cancela()
    {
        var professor = await Professor();
        var sala = await NovaSala();
        var tipos = await professor.GetFromJsonAsync<List<TipoAtividadeResponse>>("/api/tipos-atividade", ApiFactory.Json);
        Assert.Equal(["Aula", "Monitoria", "Workshop"], tipos!.Select(t => t.Nome));

        var criada = await Criar(professor, Dados(sala));
        var url = $"/api/reservas/{criada.Id}";
        Assert.Equal((new TimeOnly(10, 0), StatusReserva.CONFIRMADA, false), (criada.HoraInicio, criada.Status, criada.Encerrada));

        // A própria reserva não conflita consigo mesma.
        var alterada = await Ler<ReservaResponse>(await professor.PutAsJsonAsync(url, Dados(sala, "10:30", "11:30")));
        Assert.Equal(new TimeOnly(10, 30), alterada.HoraInicio);

        var minhas = $"/api/reservas/minhas?de={Dia}&ate={Dia}&salaId={sala}";
        Assert.Single(await Lista(professor, $"{minhas}&status=CONFIRMADA"));
        Assert.Single(await Lista(professor, $"/api/salas/{sala}/agenda?data={Dia}"));

        var cancelada = await Ler<ReservaResponse>(await professor.PostAsync($"{url}/cancelar", null));
        Assert.Equal(StatusReserva.CANCELADA, cancelada.Status);
        await Ler<ReservaResponse>(await professor.PostAsync($"{url}/cancelar", null));
        Assert.Equal(HttpStatusCode.Conflict, (await professor.PutAsJsonAsync(url, Dados(sala))).StatusCode);
        Assert.Single(await Lista(professor, $"{minhas}&status=CANCELADA"));
        Assert.Empty(await Lista(professor, $"/api/salas/{sala}/agenda?data={Dia}"));
    }

    [Fact]
    public async Task Impede_sobreposicao_de_sala_e_de_professor_mas_permite_encostar()
    {
        var (ana, bia) = (await Professor(), await Professor());
        var (sala, outra) = (await NovaSala(), await NovaSala());
        await Criar(ana, Dados(sala));

        Assert.Equal(HttpStatusCode.Conflict, await Status(bia, Dados(sala, "10:59", "12:00")));
        Assert.Equal(HttpStatusCode.Conflict, await Status(ana, Dados(outra, "09:00", "10:01")));
        await Criar(bia, Dados(sala, "11:00", "12:00"));
        await Criar(ana, Dados(outra, "09:00", "10:00"));

        var livres = await ana.GetFromJsonAsync<List<SalaResponse>>(
            $"/api/salas/disponibilidade?data={Dia}&horaInicio=10:30&horaFim=10:45", ApiFactory.Json);
        Assert.DoesNotContain(livres!, s => s.Id == sala);
        Assert.Contains(livres!, s => s.Id == outra);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Pedidos_simultaneos_criam_uma_so_reserva(bool mesmaSala)
    {
        var salas = new List<int>();
        var professores = new List<HttpClient>();
        var unico = await Professor();
        var salaUnica = await NovaSala();
        for (var i = 0; i < 6; i++)
        {
            professores.Add(mesmaSala ? await Professor() : unico);
            salas.Add(mesmaSala ? salaUnica : await NovaSala());
        }

        var status = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => Status(professores[i], Dados(salas[i], data: "2030-06-01"))));

        Assert.Single(status, s => s == HttpStatusCode.Created);
        Assert.Equal(5, status.Count(s => s == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Valida_horario_futuro_limite_sala_e_tipo()
    {
        var professor = await Professor();
        var sala = await NovaSala(capacidade: 10);
        Agora($"{Dia}T09:00");

        foreach (var dados in new[]
        {
            Dados(sala, "09:00", "10:00", limite: 5), // começa agora: não é futura
            Dados(sala, "11:00", "11:00", limite: 5),
            Dados(sala, limite: 0),
            Dados(sala, limite: 11),
            Dados(sala, limite: 5, tipo: 99),
            Dados(999_999, limite: 5),
        })
            Assert.Equal(HttpStatusCode.BadRequest, await Status(professor, dados));

        await Criar(professor, Dados(sala, "15:00", "16:00", limite: 10));
    }

    [Fact]
    public async Task Permissoes_e_reserva_em_andamento_ou_encerrada()
    {
        var (dona, outro) = (await Professor(), await Professor());
        var admin = await api.Admin();
        var sala = await NovaSala();
        var reserva = await Criar(dona, Dados(sala));
        var url = $"/api/reservas/{reserva.Id}";

        Assert.Equal(HttpStatusCode.Forbidden, await Status(admin, Dados(sala)));
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsJsonAsync(url, Dados(sala))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outro.PutAsJsonAsync(url, Dados(sala))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outro.PostAsync($"{url}/cancelar", null)).StatusCode);

        Agora($"{Dia}T10:30");
        Assert.Equal(HttpStatusCode.BadRequest, (await dona.PutAsJsonAsync(url, Dados(sala, "10:15", "11:00"))).StatusCode);
        await Ler<ReservaResponse>(await dona.PutAsJsonAsync(url, Dados(sala, "10:00", "11:30")));

        Agora($"{Dia}T11:30");
        Assert.Equal(HttpStatusCode.Conflict, (await dona.PutAsJsonAsync(url, Dados(sala, "10:00", "12:00"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await dona.PostAsync($"{url}/cancelar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"{url}/cancelar", null)).StatusCode);
    }

    [Fact]
    public async Task Desativar_sala_cancela_somente_as_futuras()
    {
        var professor = await Professor();
        var admin = await api.Admin();
        var sala = await NovaSala();
        var passada = await Criar(professor, Dados(sala, "07:00", "08:00"));
        var emAndamento = await Criar(professor, Dados(sala, "09:00", "11:00"));
        var futura = await Criar(professor, Dados(sala, "14:00", "15:00"));
        Agora($"{Dia}T10:00");

        var previa = await admin.GetFromJsonAsync<DesativacaoResponse>($"/api/salas/{sala}/desativacao", ApiFactory.Json);
        Assert.Equal(1, previa!.ReservasFuturas);
        var desativada = await Ler<SalaDesativadaResponse>(await admin.PostAsync($"/api/salas/{sala}/desativar", null));
        Assert.Equal((false, 1), (desativada.Ativa, desativada.ReservasCanceladas));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(professor, Dados(sala, "16:00", "17:00")));
        await Ler<SalaResponse>(await admin.PostAsync($"/api/salas/{sala}/reativar", null));

        var status = (await Lista(professor, $"/api/reservas/minhas?salaId={sala}")).ToDictionary(r => r.Id, r => r.Status);
        Assert.Equal(StatusReserva.CONFIRMADA, status[passada.Id]);
        Assert.Equal(StatusReserva.CONFIRMADA, status[emAndamento.Id]);
        Assert.Equal(StatusReserva.CANCELADA, status[futura.Id]);
    }

    [Fact]
    public async Task Desativacao_simultanea_nao_deixa_reserva_confirmada()
    {
        var admin = await api.Admin();
        var sala = await NovaSala();
        var professores = new List<HttpClient>();
        for (var i = 0; i < 5; i++)
            professores.Add(await Professor());

        var criacoes = professores.Select((p, i) => Status(p, Dados(sala, $"{10 + i}:00", $"{11 + i}:00"))).ToList();
        var desativacao = admin.PostAsync($"/api/salas/{sala}/desativar", null);
        var status = await Task.WhenAll(criacoes);
        (await desativacao).EnsureSuccessStatusCode();

        Assert.All(status, s => Assert.True(s is HttpStatusCode.Created or HttpStatusCode.BadRequest, s.ToString()));
        Assert.Empty(await Lista(admin, $"/api/salas/{sala}/agenda?data={Dia}"));
    }

    [Fact]
    public async Task Criacao_no_mesmo_dia_exige_seis_horas_de_antecedencia()
    {
        var professor = await Professor();
        var sala = await NovaSala();
        Agora($"{Dia}T08:00");

        Assert.Equal(HttpStatusCode.BadRequest, await Status(professor, Dados(sala, "13:59", "15:00")));
        var reserva = await Criar(professor, Dados(sala, "14:00", "15:00"));
        var url = $"/api/reservas/{reserva.Id}";

        Agora($"{Dia}T12:00");
        // A antecedência não vale na alteração: só o novo início precisa ser futuro.
        await Ler<ReservaResponse>(await professor.PutAsJsonAsync(url, Dados(sala, "14:00", "16:00", limite: 5)));
        Assert.Equal(HttpStatusCode.BadRequest, (await professor.PutAsJsonAsync(url, Dados(sala, "12:00", "13:00"))).StatusCode);
        await Ler<ReservaResponse>(await professor.PutAsJsonAsync(url, Dados(sala, "12:01", "13:00")));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(professor, Dados(sala, "17:59", "19:00")));

        // Outro dia não exige antecedência.
        Agora($"{Dia}T23:00");
        await Criar(professor, Dados(sala, "00:30", "01:00", data: "2030-05-11"));
    }

    [Fact]
    public async Task Reduzir_capacidade_abaixo_do_limite_de_reserva_futura_retorna_409()
    {
        var professor = await Professor();
        var admin = await api.Admin();
        var sala = await NovaSala(capacidade: 30);
        await Criar(professor, Dados(sala, "07:00", "08:00", limite: 30)); // já terá passado
        var futura = await Criar(professor, Dados(sala, "14:00", "15:00", limite: 20));
        Agora($"{Dia}T10:00");
        Task<HttpResponseMessage> Capacidade(int capacidade) => admin.PutAsJsonAsync($"/api/salas/{sala}",
            new { nome = $"Sala {sala} {capacidade}", tipoSalaId = 1, capacidade, localizacao = "Bloco A" });

        var recusa = await Capacidade(19);

        Assert.Equal(HttpStatusCode.Conflict, recusa.StatusCode);
        var corpo = await recusa.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal(futura.Id, Assert.Single(corpo.GetProperty("reservas").EnumerateArray()).GetProperty("id").GetInt32());
        Assert.Contains("10/05/2030 às 14:00", corpo.GetProperty("detail").GetString());
        Assert.Equal(30, (await admin.GetFromJsonAsync<SalaResponse>($"/api/salas/{sala}", ApiFactory.Json))!.Capacidade);
        Assert.Equal(20, (await Ler<SalaResponse>(await Capacidade(20))).Capacidade);
    }

    [Theory]
    [InlineData("PROFESSOR", "INATIVO")]
    [InlineData("ALUNO", "ATIVO")]
    public async Task Inativar_ou_rebaixar_professor_cancela_so_as_futuras(string perfil, string status)
    {
        var usuario = await api.Aprovado("PROFESSOR");
        var professor = api.ComToken((await api.Entrar(usuario.Email)).Token);
        var admin = await api.Admin();
        var sala = await NovaSala();
        var emAndamento = await Criar(professor, Dados(sala, "09:00", "11:00"));
        var futura = await Criar(professor, Dados(sala, "14:00", "15:00"));
        Agora($"{Dia}T10:00");
        var url = $"/api/usuarios/{usuario.Id}";
        object Edicao(string p, string s) => new { nome = "Pessoa", email = usuario.Email, perfil = p, status = s };

        Assert.Equal(0, (await Ler<UsuarioAtualizadoResponse>(
            await admin.PutAsJsonAsync(url, Edicao("PROFESSOR", "ATIVO")))).ReservasCanceladas);
        Assert.Equal(1, (await admin.GetFromJsonAsync<DesativacaoResponse>($"{url}/desativacao", ApiFactory.Json))!.ReservasFuturas);
        Assert.Equal(1, (await Ler<UsuarioAtualizadoResponse>(
            await admin.PutAsJsonAsync(url, Edicao(perfil, status)))).ReservasCanceladas);

        var agenda = await Lista(admin, $"/api/salas/{sala}/agenda?data={Dia}");
        Assert.Equal(emAndamento.Id, Assert.Single(agenda).Id);
        var cancelada = await admin.GetFromJsonAsync<ReservaResponse>($"/api/reservas/{futura.Id}", ApiFactory.Json);
        Assert.Equal(StatusReserva.CANCELADA, cancelada!.Status);
    }

    [Fact]
    public async Task Inativacao_simultanea_nao_deixa_reserva_futura_confirmada()
    {
        var usuario = await api.Aprovado("PROFESSOR");
        var professor = api.ComToken((await api.Entrar(usuario.Email)).Token);
        var admin = await api.Admin();
        var sala = await NovaSala();

        var criacoes = Enumerable.Range(10, 6).Select(h => Status(professor, Dados(sala, $"{h}:00", $"{h + 1}:00"))).ToList();
        var inativacao = admin.PutAsJsonAsync($"/api/usuarios/{usuario.Id}",
            new { nome = "Pessoa", email = usuario.Email, perfil = "PROFESSOR", status = "INATIVO" });
        var status = await Task.WhenAll(criacoes);
        (await inativacao).EnsureSuccessStatusCode();

        // 401: já inativo na autenticação; 403: inativado enquanto esperava a trava.
        Assert.All(status, s => Assert.True(
            s is HttpStatusCode.Created or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, s.ToString()));
        Assert.Empty(await Lista(admin, $"/api/salas/{sala}/agenda?data={Dia}"));
    }

    [Fact]
    public async Task Em_andamento_em_sala_desativada_so_pode_ser_cancelada()
    {
        var professor = await Professor();
        var (sala, outra) = (await NovaSala(), await NovaSala());
        var reserva = await Criar(professor, Dados(sala));
        var url = $"/api/reservas/{reserva.Id}";
        Agora($"{Dia}T10:30");
        (await (await api.Admin()).PostAsync($"/api/salas/{sala}/desativar", null)).EnsureSuccessStatusCode();

        // Nem mudando para uma sala ativa.
        foreach (var salaId in new[] { sala, outra })
        {
            var recusa = await professor.PutAsJsonAsync(url, Dados(salaId));
            Assert.Equal(HttpStatusCode.Conflict, recusa.StatusCode);
            Assert.Contains("somente cancelada", await recusa.Content.ReadAsStringAsync());
        }
        Assert.False((await professor.GetFromJsonAsync<ReservaResponse>(url, ApiFactory.Json))!.SalaAtiva);
        await Ler<ReservaResponse>(await professor.PostAsync($"{url}/cancelar", null));
    }

    [Fact]
    public async Task Trocas_cruzadas_de_sala_simultaneas_retornam_409()
    {
        var (ana, bia) = (await Professor(), await Professor());
        var (um, dois) = (await NovaSala(), await NovaSala());
        var deAna = await Criar(ana, Dados(um));
        var deBia = await Criar(bia, Dados(dois));

        // O deadlock depende do entrelaçamento; várias rodadas tornam a ocorrência provável.
        for (var rodada = 0; rodada < 5; rodada++)
        {
            var respostas = await Task.WhenAll(
                ana.PutAsJsonAsync($"/api/reservas/{deAna.Id}", Dados(dois)),
                bia.PutAsJsonAsync($"/api/reservas/{deBia.Id}", Dados(um)));

            Assert.All(respostas, r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        }
    }
}
