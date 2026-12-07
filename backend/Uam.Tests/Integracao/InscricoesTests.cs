using System.Net;
using System.Net.Http.Json;
using Uam.Api.Contracts;
using Uam.Api.Domain;

namespace Uam.Tests.Integracao;

/// <summary>RF19–RF25 e RF33: inscrições. Cada teste usa usuários, salas e professores próprios.</summary>
public class InscricoesTests : IClassFixture<ApiFactory>
{
    private const string Dia = "2030-05-10";
    private readonly ApiFactory api;

    public InscricoesTests(ApiFactory api)
    {
        this.api = api;
        Agora("2030-05-01T08:00");
    }

    private void Agora(string local) => api.Tempo.Fixar(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture));

    private async Task<(UsuarioResponse Usuario, HttpClient Cliente)> Pessoa(string perfil)
    {
        var usuario = await api.Aprovado(perfil);
        return (usuario, api.ComToken((await api.Entrar(usuario.Email)).Token));
    }

    private async Task<int> NovaSala(int capacidade = 30)
    {
        var resposta = await (await api.Admin()).PostAsJsonAsync("/api/salas",
            new { nome = $"Sala {Guid.NewGuid():N}", tipoSalaId = 1, capacidade, localizacao = "Bloco A" });
        return (await Ler<SalaResponse>(resposta)).Id;
    }

    private static object Dados(int salaId, string inicio = "10:00", string fim = "11:00", string data = Dia,
        int limite = 20, int tipo = 1, string nome = "Atividade") => new
        {
            nome, descricao = "Descrição", tipoAtividadeId = tipo, salaId, data,
            horaInicio = inicio, horaFim = fim, limiteParticipantes = limite,
        };

    private static async Task<T> Ler<T>(HttpResponseMessage resposta)
    {
        Assert.True(resposta.IsSuccessStatusCode, $"{resposta.StatusCode}: {await resposta.Content.ReadAsStringAsync()}");
        return (await resposta.Content.ReadFromJsonAsync<T>(ApiFactory.Json))!;
    }

    private async Task<ReservaResponse> NovaReserva(HttpClient professor, string inicio = "10:00", string fim = "11:00",
        int limite = 20, string data = Dia, int tipo = 1, int? sala = null) =>
        await Ler<ReservaResponse>(await professor.PostAsJsonAsync("/api/reservas",
            Dados(sala ?? await NovaSala(), inicio, fim, data, limite, tipo)));

    private static Task<HttpResponseMessage> Inscrever(HttpClient c, int reservaId) =>
        c.PostAsync($"/api/reservas/{reservaId}/inscricoes", null);

    private static async Task<string> Detalhe(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("detail").GetString()!;

    private static async Task<InscricaoResponse> Inscrito(HttpClient c, int reservaId) =>
        await Ler<InscricaoResponse>(await Inscrever(c, reservaId));

    [Fact]
    public async Task Inscreve_lista_e_cancela_e_pode_reinscrever()
    {
        var (_, professor) = await Pessoa("PROFESSOR");
        var (_, aluno) = await Pessoa("ALUNO");
        var reserva = await NovaReserva(professor);

        var resposta = await Inscrever(aluno, reserva.Id);
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var inscricao = await Ler<InscricaoResponse>(resposta);
        Assert.Equal((StatusInscricao.ATIVA, true, reserva.Id), (inscricao.Status, inscricao.PodeCancelar, inscricao.ReservaId));

        Assert.Equal(HttpStatusCode.Conflict, (await Inscrever(aluno, reserva.Id)).StatusCode);
        var minhas = await aluno.GetFromJsonAsync<List<InscricaoResponse>>("/api/inscricoes/minhas?status=ATIVA", ApiFactory.Json);
        Assert.Contains(minhas!, i => i.Id == inscricao.Id);

        var cancelada = await Ler<InscricaoResponse>(await aluno.PostAsync($"/api/inscricoes/{inscricao.Id}/cancelar", null));
        Assert.Equal((StatusInscricao.CANCELADA, false), (cancelada.Status, cancelada.PodeCancelar));
        Assert.NotNull(cancelada.CanceladaEm);
        await Ler<InscricaoResponse>(await aluno.PostAsync($"/api/inscricoes/{inscricao.Id}/cancelar", null));

        var nova = await Inscrito(aluno, reserva.Id);
        Assert.NotEqual(inscricao.Id, nova.Id);
        Assert.Equal(2, (await aluno.GetFromJsonAsync<List<InscricaoResponse>>("/api/inscricoes/minhas", ApiFactory.Json))!
            .Count(i => i.ReservaId == reserva.Id));
    }

    [Fact]
    public async Task Quem_pode_se_inscrever()
    {
        var (_, professor) = await Pessoa("PROFESSOR");
        var (_, outro) = await Pessoa("PROFESSOR");
        var reserva = await NovaReserva(professor);

        var resposta = await Inscrever(professor, reserva.Id);
        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Contains("responsável", await Detalhe(resposta));
        Assert.Equal(HttpStatusCode.Created, (await Inscrever(outro, reserva.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Inscrever(await api.Admin(), reserva.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Inscrever(outro, 999_999)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Inscrever(api.CreateClient(), reserva.Id)).StatusCode);
    }

    [Fact]
    public async Task So_inscreve_em_reserva_confirmada_que_nao_comecou()
    {
        var (_, professor) = await Pessoa("PROFESSOR");
        var (_, aluno) = await Pessoa("ALUNO");
        var futura = await NovaReserva(professor);
        var cancelada = await NovaReserva(professor, "12:00", "13:00");
        await Ler<ReservaResponse>(await professor.PostAsync($"/api/reservas/{cancelada.Id}/cancelar", null));

        Assert.Equal(HttpStatusCode.Conflict, (await Inscrever(aluno, cancelada.Id)).StatusCode);
        Agora($"{Dia}T10:00");
        var resposta = await Inscrever(aluno, futura.Id);
        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Contains("já começou", await Detalhe(resposta));
    }

    [Fact]
    public async Task Lotacao_nao_conta_o_professor_e_libera_vaga_ao_cancelar()
    {
        var (_, professor) = await Pessoa("PROFESSOR");
        var (_, a) = await Pessoa("ALUNO");
        var (_, b) = await Pessoa("ALUNO");
        var reserva = await NovaReserva(professor, limite: 1);

        var primeira = await Inscrito(a, reserva.Id);
        var cheia = await Inscrever(b, reserva.Id);
        Assert.Equal(HttpStatusCode.Conflict, cheia.StatusCode);
        Assert.Contains("lotada", await Detalhe(cheia));

        await Ler<InscricaoResponse>(await a.PostAsync($"/api/inscricoes/{primeira.Id}/cancelar", null));
        Assert.Equal(HttpStatusCode.Created, (await Inscrever(b, reserva.Id)).StatusCode);
    }

    [Fact]
    public async Task Pedidos_simultaneos_nunca_passam_do_limite()
    {
        var (_, professor) = await Pessoa("PROFESSOR");
        var reserva = await NovaReserva(professor, limite: 3);
        var alunos = new List<HttpClient>();
        for (var i = 0; i < 10; i++)
            alunos.Add((await Pessoa("ALUNO")).Cliente);

        var respostas = await Task.WhenAll(alunos.Select(a => Inscrever(a, reserva.Id)));

        Assert.Equal(3, respostas.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.All(respostas.Where(r => r.StatusCode != HttpStatusCode.Created), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        var participantes = await Ler<ParticipantesResponse>(await professor.GetAsync($"/api/reservas/{reserva.Id}/participantes"));
        Assert.Equal((3, 0), (participantes.Total, participantes.Vagas));
    }

    [Fact]
    public async Task Inscricao_sobreposta_e_barrada_mas_encostar_pode()
    {
        var (_, p1) = await Pessoa("PROFESSOR");
        var (_, p2) = await Pessoa("PROFESSOR");
        var (_, aluno) = await Pessoa("ALUNO");
        var r1 = await NovaReserva(p1, "10:00", "11:00");
        var r2 = await NovaReserva(p2, "10:30", "11:30");
        var r3 = await NovaReserva(p1, "11:00", "12:00", sala: await NovaSala());
        await Inscrito(aluno, r1.Id);

        var resposta = await Inscrever(aluno, r2.Id);
        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Contains("Conflito de horário", await Detalhe(resposta));
        Assert.Equal(HttpStatusCode.Created, (await Inscrever(aluno, r3.Id)).StatusCode);
    }

    [Fact]
    public async Task Professor_nao_se_inscreve_sobre_reserva_propria_e_nao_cria_reserva_sobre_inscricao()
    {
        var (_, p1) = await Pessoa("PROFESSOR");
        var (_, p2) = await Pessoa("PROFESSOR");
        var minha = await NovaReserva(p2, "10:00", "11:00");
        var alheia = await NovaReserva(p1, "10:30", "11:30");
        var alheiaTarde = await NovaReserva(p1, "14:00", "15:00");

        var resposta = await Inscrever(p2, alheia.Id);
        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Contains("professor responsável", await Detalhe(resposta));

        await Inscrito(p2, alheiaTarde.Id);
        // Regra 5: criar ou alterar uma reserva sobre a inscrição ativa também é barrado.
        Assert.Equal(HttpStatusCode.Conflict, (await p2.PostAsJsonAsync("/api/reservas", Dados(await NovaSala(), "14:30", "15:30"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await p2.PutAsJsonAsync($"/api/reservas/{minha.Id}", Dados(minha.SalaId, "14:30", "15:30"))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await p2.PostAsJsonAsync("/api/reservas", Dados(await NovaSala(), "15:00", "16:00"))).StatusCode);
    }

    [Fact]
    public async Task Pedidos_simultaneos_do_mesmo_aluno_em_horarios_sobrepostos_aceitam_so_um()
    {
        var (_, aluno) = await Pessoa("ALUNO");
        var reservas = new List<ReservaResponse>();
        for (var i = 0; i < 4; i++)
        {
            var (_, p) = await Pessoa("PROFESSOR");
            reservas.Add(await NovaReserva(p, "10:00", "11:00"));
        }

        var respostas = await Task.WhenAll(reservas.Select(r => Inscrever(aluno, r.Id)));

        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.Created);
        Assert.All(respostas.Where(r => r.StatusCode != HttpStatusCode.Created), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
    }

    [Fact]
    public async Task Cancelar_so_ate_duas_horas_antes_e_so_o_proprio()
    {
        var (_, professor) = await Pessoa("PROFESSOR");
        var (_, aluno) = await Pessoa("ALUNO");
        var (_, outro) = await Pessoa("ALUNO");
        var reserva = await NovaReserva(professor, "10:00", "11:00");
        var inscricao = await Inscrito(aluno, reserva.Id);
        Assert.Equal(new DateTime(2030, 5, 10, 8, 0, 0), inscricao.CancelavelAte);

        Assert.Equal(HttpStatusCode.Forbidden, (await outro.PostAsync($"/api/inscricoes/{inscricao.Id}/cancelar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await aluno.PostAsync("/api/inscricoes/999999/cancelar", null)).StatusCode);

        Agora($"{Dia}T08:01");
        var atual = (await aluno.GetFromJsonAsync<List<InscricaoResponse>>("/api/inscricoes/minhas", ApiFactory.Json))!.Single(i => i.Id == inscricao.Id);
        Assert.False(atual.PodeCancelar);
        Assert.Equal(HttpStatusCode.Conflict, (await aluno.PostAsync($"/api/inscricoes/{inscricao.Id}/cancelar", null)).StatusCode);

        Agora($"{Dia}T08:00");
        Assert.Equal(HttpStatusCode.OK, (await aluno.PostAsync($"/api/inscricoes/{inscricao.Id}/cancelar", null)).StatusCode);
    }

    [Fact]
    public async Task Cancelar_reserva_ou_desativar_sala_cancela_as_inscricoes()
    {
        var (_, professor) = await Pessoa("PROFESSOR");
        var (_, aluno) = await Pessoa("ALUNO");
        var admin = await api.Admin();
        var porProfessor = await NovaReserva(professor, "08:00", "09:00");
        var sala = await NovaSala();
        var porSala = await NovaReserva(professor, "10:00", "11:00", sala: sala);
        var i1 = await Inscrito(aluno, porProfessor.Id);
        var i2 = await Inscrito(aluno, porSala.Id);

        await Ler<ReservaResponse>(await professor.PostAsync($"/api/reservas/{porProfessor.Id}/cancelar", null));
        Assert.Equal(StatusInscricao.CANCELADA, (await Minha(aluno, i1.Id)).Status);
        Assert.Equal(StatusInscricao.ATIVA, (await Minha(aluno, i2.Id)).Status);

        Assert.True((await admin.PostAsync($"/api/salas/{sala}/desativar", null)).IsSuccessStatusCode);
        var depois = await Minha(aluno, i2.Id);
        Assert.Equal((StatusInscricao.CANCELADA, StatusReserva.CANCELADA), (depois.Status, depois.ReservaStatus));
        Assert.NotNull(depois.CanceladaEm);
    }

    private static async Task<InscricaoResponse> Minha(HttpClient c, int id) =>
        (await c.GetFromJsonAsync<List<InscricaoResponse>>("/api/inscricoes/minhas", ApiFactory.Json))!.Single(i => i.Id == id);

    [Fact]
    public async Task Inativar_professor_ou_aluno_cancela_as_inscricoes()
    {
        var (prof, professor) = await Pessoa("PROFESSOR");
        var (alu, aluno) = await Pessoa("ALUNO");
        var (_, outro) = await Pessoa("ALUNO");
        var (_, outroProf) = await Pessoa("PROFESSOR");
        var admin = await api.Admin();
        var reserva = await NovaReserva(professor, "10:00", "11:00");
        var alheia = await NovaReserva(outroProf, "13:00", "14:00");
        var doAluno = await Inscrito(aluno, alheia.Id);
        var doOutro = await Inscrito(outro, reserva.Id);

        async Task Atualizar(UsuarioResponse u, Perfil perfil, StatusUsuario status) =>
            Assert.True((await admin.PutAsJsonAsync($"/api/usuarios/{u.Id}", new { u.Nome, u.Email, perfil = perfil.ToString(), status = status.ToString() })).IsSuccessStatusCode);

        await Atualizar(prof, Perfil.PROFESSOR, StatusUsuario.INATIVO);
        Assert.Equal(StatusInscricao.CANCELADA, (await Minha(outro, doOutro.Id)).Status);

        await Atualizar(alu, Perfil.ALUNO, StatusUsuario.INATIVO);
        await Atualizar(alu, Perfil.ALUNO, StatusUsuario.ATIVO);
        Assert.Equal(StatusInscricao.CANCELADA, (await Minha(api.ComToken((await api.Entrar(alu.Email)).Token), doAluno.Id)).Status);
    }

    [Fact]
    public async Task Alterar_reserva_com_inscricoes_ativas()
    {
        var (_, professor) = await Pessoa("PROFESSOR");
        var (_, a) = await Pessoa("ALUNO");
        var (_, b) = await Pessoa("ALUNO");
        var reserva = await NovaReserva(professor, "10:00", "11:00", limite: 5);
        await Inscrito(a, reserva.Id);
        await Inscrito(b, reserva.Id);
        var url = $"/api/reservas/{reserva.Id}";

        Assert.Equal(HttpStatusCode.Conflict, (await professor.PutAsJsonAsync(url, Dados(reserva.SalaId, "10:00", "12:00", limite: 5))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await professor.PutAsJsonAsync(url, Dados(reserva.SalaId, "10:00", "11:00", "2030-05-11", 5))).StatusCode);
        var abaixo = await professor.PutAsJsonAsync(url, Dados(reserva.SalaId, "10:00", "11:00", limite: 1));
        Assert.Equal(HttpStatusCode.Conflict, abaixo.StatusCode);
        Assert.Contains("(2)", await Detalhe(abaixo));

        var alterada = await Ler<ReservaResponse>(
            await professor.PutAsJsonAsync(url, Dados(reserva.SalaId, "10:00", "11:00", limite: 2, nome: "Novo nome")));
        Assert.Equal(("Novo nome", 2, 2), (alterada.Nome, alterada.LimiteParticipantes, alterada.Inscritos));
        Assert.Equal(2, (await professor.GetFromJsonAsync<ReservaResponse>(url, ApiFactory.Json))!.Inscritos);
        Assert.Equal(2, (await professor.GetFromJsonAsync<List<ReservaResponse>>($"/api/salas/{reserva.SalaId}/agenda?data={Dia}", ApiFactory.Json))!.Single().Inscritos);
        Assert.Equal(2, (await professor.GetFromJsonAsync<List<ReservaResponse>>($"/api/reservas/minhas?salaId={reserva.SalaId}", ApiFactory.Json))!.Single().Inscritos);
    }

    [Fact]
    public async Task Reservas_disponiveis_com_filtros_paginacao_e_marcas()
    {
        var (prof, professor) = await Pessoa("PROFESSOR");
        var (_, aluno) = await Pessoa("ALUNO");
        var (_, outro) = await Pessoa("ALUNO");
        const string dia = "2031-03-03";
        var aula = await NovaReserva(professor, "08:00", "09:00", limite: 1, data: dia, tipo: 1);
        var oficina = await NovaReserva(professor, "10:00", "11:00", limite: 5, data: dia, tipo: 2);
        var passada = await NovaReserva(professor, "12:00", "13:00", data: "2031-03-04");
        var inscricao = await Inscrito(outro, aula.Id);
        var url = $"/api/reservas/disponiveis?professorId={prof.Id}&de={dia}&ate=2031-03-04";

        var todas = await Ler<PaginaResponse<ReservaDisponivelResponse>>(await aluno.GetAsync(url));
        Assert.Equal([aula.Id, oficina.Id, passada.Id], todas.Itens.Select(i => i.Id));
        Assert.Equal(3, todas.Total);
        var lotada = todas.Itens[0];
        Assert.Equal((0, true, 1, false, false), (lotada.Vagas, lotada.Lotada, lotada.Inscritos, lotada.Inscrito, lotada.Responsavel));

        Assert.Equal([oficina.Id, passada.Id],
            (await Ler<PaginaResponse<ReservaDisponivelResponse>>(await aluno.GetAsync(url + "&somenteComVagas=true"))).Itens.Select(i => i.Id));
        Assert.Equal([oficina.Id],
            (await Ler<PaginaResponse<ReservaDisponivelResponse>>(await aluno.GetAsync(url + "&tipoAtividadeId=2"))).Itens.Select(i => i.Id));
        var pagina = await Ler<PaginaResponse<ReservaDisponivelResponse>>(await aluno.GetAsync(url + "&pagina=2&tamanho=2"));
        Assert.Equal((passada.Id, 3, 2), (pagina.Itens.Single().Id, pagina.Total, pagina.Pagina));

        var meu = (await Ler<PaginaResponse<ReservaDisponivelResponse>>(await outro.GetAsync(url))).Itens[0];
        Assert.Equal((true, inscricao.Id), (meu.Inscrito, meu.InscricaoId));
        Assert.True((await Ler<PaginaResponse<ReservaDisponivelResponse>>(await professor.GetAsync(url))).Itens.All(i => i.Responsavel));

        Agora($"{dia}T08:30");
        Assert.DoesNotContain(aula.Id, (await Ler<PaginaResponse<ReservaDisponivelResponse>>(await aluno.GetAsync(url))).Itens.Select(i => i.Id));
        Assert.Equal(HttpStatusCode.BadRequest, (await aluno.GetAsync($"/api/reservas/disponiveis?de={dia}&ate=2031-01-01")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await aluno.GetAsync("/api/reservas/disponiveis?tamanho=101")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await api.Admin()).GetAsync("/api/reservas/disponiveis")).StatusCode);
    }

    [Fact]
    public async Task Participantes_so_para_o_responsavel_e_o_admin()
    {
        var (_, professor) = await Pessoa("PROFESSOR");
        var (_, outro) = await Pessoa("PROFESSOR");
        var (alu, aluno) = await Pessoa("ALUNO");
        var reserva = await NovaReserva(professor, limite: 4);
        await Inscrito(aluno, reserva.Id);
        var url = $"/api/reservas/{reserva.Id}/participantes";

        foreach (var cliente in new[] { professor, await api.Admin() })
        {
            var lista = await Ler<ParticipantesResponse>(await cliente.GetAsync(url));
            Assert.Equal((4, 1, 3), (lista.LimiteParticipantes, lista.Total, lista.Vagas));
            Assert.Equal((alu.Email, Perfil.ALUNO), (lista.Participantes.Single().Email, lista.Participantes.Single().Perfil));
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await outro.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await aluno.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await professor.GetAsync("/api/reservas/999999/participantes")).StatusCode);
    }

    [Fact]
    public async Task Participantes_para_aluno_traz_a_mensagem_do_contrato()
    {
        var (_, professor) = await Pessoa("PROFESSOR");
        var (_, aluno) = await Pessoa("ALUNO");
        var reserva = await NovaReserva(professor, limite: 2);

        var resposta = await aluno.GetAsync($"/api/reservas/{reserva.Id}/participantes");

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        Assert.Contains("Você só pode ver os participantes das suas reservas.", await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Lista_leve_de_professores_para_qualquer_usuario_logado()
    {
        var (prof, _) = await Pessoa("PROFESSOR");
        var (_, aluno) = await Pessoa("ALUNO");

        var lista = await aluno.GetFromJsonAsync<List<ProfessorResumoResponse>>("/api/professores", ApiFactory.Json);
        Assert.Contains(lista!, p => p.Id == prof.Id);
        Assert.DoesNotContain("email", await (await aluno.GetAsync("/api/professores")).Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/professores")).StatusCode);
    }
}
