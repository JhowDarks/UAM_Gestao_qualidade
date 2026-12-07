using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Uam.Api.Contracts;
using Uam.Api.Domain;
using Uam.Api.Domain.Service;

namespace Uam.Tests.Integracao;

/// <summary>RF29–RF31: avisos, lembretes e o processador (relógio fixo e processamento manual).</summary>
public class NotificacoesTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory api;

    public NotificacoesTests(ApiFactory api)
    {
        this.api = api;
        api.Tempo.Fixar(new DateTime(2030, 5, 1, 8, 0, 0));
    }

    private async Task<(UsuarioResponse Usuario, HttpClient Cliente)> Pessoa(string perfil)
    {
        var usuario = await api.Aprovado(perfil);
        return (usuario, api.ComToken((await api.Entrar(usuario.Email)).Token));
    }

    private async Task<SalaResponse> NovaSala(HttpClient admin)
    {
        var resposta = await admin.PostAsJsonAsync("/api/salas",
            new { nome = $"Sala {Guid.NewGuid():N}", tipoSalaId = 1, capacidade = 30, localizacao = "Bloco A" });
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<SalaResponse>(ApiFactory.Json))!;
    }

    private static async Task<ReservaResponse> NovaReserva(HttpClient professor, int salaId, string data, string inicio = "09:00", string fim = "10:00")
    {
        var resposta = await professor.PostAsJsonAsync("/api/reservas", new
        {
            nome = "Cálculo", descricao = "Descrição", tipoAtividadeId = 1, salaId, data, horaInicio = inicio, horaFim = fim,
            limiteParticipantes = 20,
        });
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<ReservaResponse>(ApiFactory.Json))!;
    }

    private static async Task<InscricaoResponse> Inscrever(HttpClient cliente, int reservaId)
    {
        var resposta = await cliente.PostAsync($"/api/reservas/{reservaId}/inscricoes", null);
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<InscricaoResponse>(ApiFactory.Json))!;
    }

    private static async Task<List<NotificacaoResponse>> Lista(HttpClient cliente, bool somenteNaoLidas = false) =>
        (await cliente.GetFromJsonAsync<PaginaResponse<NotificacaoResponse>>(
            $"/api/notificacoes?somenteNaoLidas={somenteNaoLidas}&tamanho=100", ApiFactory.Json))!.Itens;

    private async Task<int> Processar()
    {
        using var escopo = api.Services.CreateScope();
        return await escopo.ServiceProvider.GetRequiredService<INotificacaoService>().ProcessarLembretesAsync();
    }

    private Task<int> Pendentes(int usuarioId) =>
        api.NoBanco(db => db.Notificacoes.CountAsync(n => n.UsuarioId == usuarioId && n.EnviadaEm == null));

    [Fact]
    public async Task Inscricao_confirma_na_hora_e_agenda_os_dois_lembretes_que_ficam_ocultos()
    {
        var admin = await api.Admin();
        var sala = await NovaSala(admin);
        var (_, professor) = await Pessoa("PROFESSOR");
        var reserva = await NovaReserva(professor, sala.Id, "2030-05-10");
        var (aluno, cliente) = await Pessoa("ALUNO");

        var inscricao = await Inscrever(cliente, reserva.Id);

        var lista = await Lista(cliente);
        var confirmacao = Assert.Single(lista);
        Assert.Equal(TipoNotificacao.CONFIRMACAO_INSCRICAO, confirmacao.Tipo);
        Assert.Equal(inscricao.Id, confirmacao.InscricaoId);
        Assert.Contains("Cálculo", confirmacao.Mensagem);
        Assert.Contains("10/05/2030 às 09:00", confirmacao.Mensagem);
        Assert.Contains(sala.Nome, confirmacao.Mensagem);
        Assert.Equal(2, await Pendentes(aluno.Id));
        Assert.Equal(1, (await cliente.GetFromJsonAsync<ContagemNaoLidasResponse>("/api/notificacoes/contagem", ApiFactory.Json))!.NaoLidas);
    }

    [Fact]
    public async Task Processador_envia_cada_lembrete_na_hora_certa_no_fuso_da_instituicao_e_so_uma_vez()
    {
        var admin = await api.Admin();
        var (_, professor) = await Pessoa("PROFESSOR");
        var reserva = await NovaReserva(professor, (await NovaSala(admin)).Id, "2030-05-10");
        var (_, cliente) = await Pessoa("ALUNO");
        await Inscrever(cliente, reserva.Id);

        // O banco é compartilhado pela classe: confere só as notificações deste usuário.
        api.Tempo.Fixar(new DateTime(2030, 5, 9, 8, 59, 0));
        await Processar();
        Assert.Single(await Lista(cliente));
        api.Tempo.Fixar(new DateTime(2030, 5, 9, 9, 0, 0));
        await Processar();
        Assert.Equal(0, await Processar());
        Assert.Contains(await Lista(cliente), n => n.Tipo == TipoNotificacao.LEMBRETE_24H && n.Mensagem.Contains("24 horas"));
        Assert.Equal(2, (await Lista(cliente)).Count);

        api.Tempo.Fixar(new DateTime(2030, 5, 10, 8, 0, 0));
        await Processar();
        Assert.Contains(await Lista(cliente), n => n.Tipo == TipoNotificacao.LEMBRETE_1H);
        Assert.Equal(3, (await Lista(cliente)).Count);
    }

    [Fact]
    public async Task Inscricao_perto_do_inicio_nao_cria_lembrete_vencido_e_atividade_iniciada_descarta_o_pendente()
    {
        var admin = await api.Admin();
        var (_, professor) = await Pessoa("PROFESSOR");
        var reserva = await NovaReserva(professor, (await NovaSala(admin)).Id, "2030-05-01", "15:00", "16:00");
        var (aluno, cliente) = await Pessoa("ALUNO");
        await Inscrever(cliente, reserva.Id);

        // Faltam 7h: o de 24h já venceu e não é criado; só o de 1h.
        Assert.Equal(1, await Pendentes(aluno.Id));

        // Sistema parado até depois do início: o lembrete é descartado, não enviado.
        api.Tempo.Fixar(new DateTime(2030, 5, 1, 15, 30, 0));
        Assert.Equal(0, await Processar());
        Assert.Equal(0, await Pendentes(aluno.Id));
        Assert.Single(await Lista(cliente));
    }

    [Fact]
    public async Task Cancelar_a_inscricao_apaga_os_lembretes_pendentes_sem_avisar()
    {
        var admin = await api.Admin();
        var (_, professor) = await Pessoa("PROFESSOR");
        var reserva = await NovaReserva(professor, (await NovaSala(admin)).Id, "2030-05-10");
        var (aluno, cliente) = await Pessoa("ALUNO");
        var inscricao = await Inscrever(cliente, reserva.Id);

        (await cliente.PostAsync($"/api/inscricoes/{inscricao.Id}/cancelar", null)).EnsureSuccessStatusCode();
        (await cliente.PostAsync($"/api/inscricoes/{inscricao.Id}/cancelar", null)).EnsureSuccessStatusCode();

        Assert.Equal(0, await Pendentes(aluno.Id));
        Assert.Single(await Lista(cliente));
        Assert.Empty(await Lista(await ProfessorToken(reserva)));
    }

    private async Task<HttpClient> ProfessorToken(ReservaResponse r) =>
        api.ComToken((await api.Entrar(await api.NoBanco(db => db.Usuarios.Where(u => u.Id == r.ProfessorId).Select(u => u.Email).SingleAsync()))).Token);

    [Fact]
    public async Task Professor_cancela_avisa_os_inscritos_e_ele_nao_recebe_aviso()
    {
        var admin = await api.Admin();
        var (_, professor) = await Pessoa("PROFESSOR");
        var reserva = await NovaReserva(professor, (await NovaSala(admin)).Id, "2030-05-10");
        var (aluno1, c1) = await Pessoa("ALUNO");
        var (_, c2) = await Pessoa("ALUNO");
        await Inscrever(c1, reserva.Id);
        await Inscrever(c2, reserva.Id);

        (await professor.PostAsync($"/api/reservas/{reserva.Id}/cancelar", null)).EnsureSuccessStatusCode();
        (await professor.PostAsync($"/api/reservas/{reserva.Id}/cancelar", null)).EnsureSuccessStatusCode();

        foreach (var c in new[] { c1, c2 })
        {
            var cancelamentos = (await Lista(c)).Where(n => n.Tipo == TipoNotificacao.CANCELAMENTO_RESERVA).ToList();
            var aviso = Assert.Single(cancelamentos);
            Assert.DoesNotContain("Motivo", aviso.Mensagem);
        }
        Assert.Empty(await Lista(professor));
        Assert.Equal(0, await Pendentes(aluno1.Id));
    }

    [Fact]
    public async Task Admin_cancela_com_motivo_avisa_inscritos_e_o_professor()
    {
        var admin = await api.Admin();
        var (_, professor) = await Pessoa("PROFESSOR");
        var reserva = await NovaReserva(professor, (await NovaSala(admin)).Id, "2030-05-10");
        var (_, cliente) = await Pessoa("ALUNO");
        await Inscrever(cliente, reserva.Id);

        (await admin.PostAsJsonAsync($"/api/reservas/{reserva.Id}/cancelar", new { motivo = "Manutenção elétrica" })).EnsureSuccessStatusCode();

        Assert.Contains("Motivo: Manutenção elétrica.", Assert.Single(await Lista(cliente), n => n.Tipo == TipoNotificacao.CANCELAMENTO_RESERVA).Mensagem);
        var doProfessor = Assert.Single(await Lista(professor));
        Assert.Contains("pela administração", doProfessor.Mensagem);
        Assert.Contains("Manutenção elétrica", doProfessor.Mensagem);
    }

    [Fact]
    public async Task Motivo_com_caractere_nulo_e_400_e_nada_muda()
    {
        var admin = await api.Admin();
        var (_, professor) = await Pessoa("PROFESSOR");
        var sala = await NovaSala(admin);
        var reserva = await NovaReserva(professor, sala.Id, "2030-05-10");

        var cancelar = await admin.PostAsJsonAsync($"/api/reservas/{reserva.Id}/cancelar", new { motivo = "ab\u0000cd" });
        var desativar = await admin.PostAsJsonAsync($"/api/salas/{sala.Id}/desativar", new { motivo = "ab\u0000cd" });

        Assert.Equal(HttpStatusCode.BadRequest, cancelar.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, desativar.StatusCode);
        Assert.Equal(StatusReserva.CONFIRMADA, (await admin.GetFromJsonAsync<ReservaResponse>($"/api/reservas/{reserva.Id}", ApiFactory.Json))!.Status);
    }

    [Fact]
    public async Task Motivo_so_com_pontos_nao_deixa_motivo_vazio_na_mensagem()
    {
        var admin = await api.Admin();
        var (_, professor) = await Pessoa("PROFESSOR");
        var reserva = await NovaReserva(professor, (await NovaSala(admin)).Id, "2030-05-10");
        var (_, cliente) = await Pessoa("ALUNO");
        await Inscrever(cliente, reserva.Id);

        (await admin.PostAsJsonAsync($"/api/reservas/{reserva.Id}/cancelar", new { motivo = " ... " })).EnsureSuccessStatusCode();

        Assert.DoesNotContain("Motivo", Assert.Single(await Lista(cliente), n => n.Tipo == TipoNotificacao.CANCELAMENTO_RESERVA).Mensagem);
    }

    [Fact]
    public async Task Professor_que_manda_motivo_ao_cancelar_tem_o_motivo_ignorado_sem_erro()
    {
        var admin = await api.Admin();
        var (_, professor) = await Pessoa("PROFESSOR");
        var reserva = await NovaReserva(professor, (await NovaSala(admin)).Id, "2030-05-10");
        var (_, cliente) = await Pessoa("ALUNO");
        await Inscrever(cliente, reserva.Id);

        var resposta = await professor.PostAsJsonAsync($"/api/reservas/{reserva.Id}/cancelar", new { motivo = new string('x', 300) });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.DoesNotContain("Motivo", Assert.Single(await Lista(cliente), n => n.Tipo == TipoNotificacao.CANCELAMENTO_RESERVA).Mensagem);
    }

    [Fact]
    public async Task Professor_cancela_e_os_lembretes_de_todos_os_inscritos_somem()
    {
        var admin = await api.Admin();
        var (_, professor) = await Pessoa("PROFESSOR");
        var reserva = await NovaReserva(professor, (await NovaSala(admin)).Id, "2030-05-10");
        var (a1, c1) = await Pessoa("ALUNO");
        var (a2, c2) = await Pessoa("ALUNO");
        await Inscrever(c1, reserva.Id);
        await Inscrever(c2, reserva.Id);
        Assert.Equal(2, await Pendentes(a1.Id));
        Assert.Equal(2, await Pendentes(a2.Id));

        (await professor.PostAsync($"/api/reservas/{reserva.Id}/cancelar", null)).EnsureSuccessStatusCode();

        Assert.Equal(0, await Pendentes(a1.Id));
        Assert.Equal(0, await Pendentes(a2.Id));
        api.Tempo.Fixar(new DateTime(2030, 5, 10, 11, 0, 0));
        await Processar();
        foreach (var c in new[] { c1, c2 })
            Assert.DoesNotContain(await Lista(c), n => n.Tipo is TipoNotificacao.LEMBRETE_24H or TipoNotificacao.LEMBRETE_1H);
    }

    [Fact]
    public async Task Motivo_acima_de_200_caracteres_e_recusado_e_nada_muda()
    {
        var admin = await api.Admin();
        var (_, professor) = await Pessoa("PROFESSOR");
        var sala = await NovaSala(admin);
        var reserva = await NovaReserva(professor, sala.Id, "2030-05-10");
        var longo = new string('x', 201);

        var cancelar = await admin.PostAsJsonAsync($"/api/reservas/{reserva.Id}/cancelar", new { motivo = longo });
        var desativar = await admin.PostAsJsonAsync($"/api/salas/{sala.Id}/desativar", new { motivo = longo });

        Assert.Equal(HttpStatusCode.BadRequest, cancelar.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, desativar.StatusCode);
        Assert.Equal(StatusReserva.CONFIRMADA, (await admin.GetFromJsonAsync<ReservaResponse>($"/api/reservas/{reserva.Id}", ApiFactory.Json))!.Status);
    }

    [Fact]
    public async Task Desativar_sala_cancela_avisa_inscritos_e_professor_e_a_previa_traz_as_contagens()
    {
        var admin = await api.Admin();
        var sala = await NovaSala(admin);
        var (_, professor) = await Pessoa("PROFESSOR");
        var r1 = await NovaReserva(professor, sala.Id, "2030-05-10", "09:00", "10:00");
        var r2 = await NovaReserva(professor, sala.Id, "2030-05-11", "09:00", "10:00");
        var (_, c1) = await Pessoa("ALUNO");
        var (_, c2) = await Pessoa("ALUNO");
        await Inscrever(c1, r1.Id);
        await Inscrever(c1, r2.Id);
        await Inscrever(c2, r1.Id);

        var previa = await admin.GetFromJsonAsync<DesativacaoResponse>($"/api/salas/{sala.Id}/desativacao", ApiFactory.Json);
        Assert.Equal(new DesativacaoResponse(2, 3, 1), previa);

        var resposta = await admin.PostAsJsonAsync($"/api/salas/{sala.Id}/desativar", new { motivo = "Reforma" });
        var corpo = await resposta.Content.ReadFromJsonAsync<SalaDesativadaResponse>(ApiFactory.Json);
        Assert.Equal(2, corpo!.ReservasCanceladas);
        Assert.Equal(3, corpo.InscricoesCanceladas);

        Assert.Equal(2, (await Lista(c1)).Count(n => n.Tipo == TipoNotificacao.CANCELAMENTO_RESERVA && n.Mensagem.Contains("Reforma")));
        Assert.Equal(1, (await Lista(c2)).Count(n => n.Tipo == TipoNotificacao.CANCELAMENTO_RESERVA));
        Assert.Equal(2, (await Lista(professor)).Count(n => n.Tipo == TipoNotificacao.CANCELAMENTO_RESERVA));

        // Repetir não duplica nada.
        (await admin.PostAsJsonAsync($"/api/salas/{sala.Id}/desativar", new { })).EnsureSuccessStatusCode();
        Assert.Equal(2, (await Lista(professor)).Count);
        Assert.Equal(0, await api.NoBanco(db => db.Notificacoes.CountAsync(n => n.EnviadaEm == null && n.ReservaId == r1.Id)));
    }

    [Fact]
    public async Task Inativar_professor_avisa_os_inscritos_e_a_previa_conta_os_inscritos()
    {
        var admin = await api.Admin();
        var (usuario, professor) = await Pessoa("PROFESSOR");
        var reserva = await NovaReserva(professor, (await NovaSala(admin)).Id, "2030-05-10");
        var (_, cliente) = await Pessoa("ALUNO");
        await Inscrever(cliente, reserva.Id);

        var previa = await admin.GetFromJsonAsync<DesativacaoResponse>($"/api/usuarios/{usuario.Id}/desativacao", ApiFactory.Json);
        Assert.Equal(1, previa!.ReservasFuturas);
        Assert.Equal(1, previa.InscritosAtivos);

        var resposta = await admin.PutAsJsonAsync($"/api/usuarios/{usuario.Id}",
            new { usuario.Nome, usuario.Email, perfil = "PROFESSOR", status = "INATIVO" });
        var corpo = await resposta.Content.ReadFromJsonAsync<UsuarioAtualizadoResponse>(ApiFactory.Json);
        Assert.Equal(1, corpo!.InscricoesCanceladas);
        Assert.Contains(await Lista(cliente), n => n.Tipo == TipoNotificacao.CANCELAMENTO_RESERVA);
    }

    [Fact]
    public async Task Inativar_aluno_nao_avisa_ninguem_e_remove_os_lembretes()
    {
        var admin = await api.Admin();
        var (_, professor) = await Pessoa("PROFESSOR");
        var reserva = await NovaReserva(professor, (await NovaSala(admin)).Id, "2030-05-10");
        var (aluno, cliente) = await Pessoa("ALUNO");
        await Inscrever(cliente, reserva.Id);

        (await admin.PutAsJsonAsync($"/api/usuarios/{aluno.Id}", new { aluno.Nome, aluno.Email, perfil = "ALUNO", status = "INATIVO" }))
            .EnsureSuccessStatusCode();

        Assert.Equal(0, await Pendentes(aluno.Id));
        Assert.Empty(await Lista(professor));
    }

    [Fact]
    public async Task Mudar_de_sala_avisa_os_inscritos_e_o_lembrete_traz_a_sala_nova()
    {
        var admin = await api.Admin();
        var antiga = await NovaSala(admin);
        var nova = await NovaSala(admin);
        var (_, professor) = await Pessoa("PROFESSOR");
        var reserva = await NovaReserva(professor, antiga.Id, "2030-05-10");
        var (_, cliente) = await Pessoa("ALUNO");
        await Inscrever(cliente, reserva.Id);

        var alterada = await professor.PutAsJsonAsync($"/api/reservas/{reserva.Id}", new
        {
            nome = reserva.Nome, descricao = reserva.Descricao, tipoAtividadeId = 1, salaId = nova.Id, data = "2030-05-10",
            horaInicio = "09:00", horaFim = "10:00", limiteParticipantes = 20, atualizadoEm = reserva.AtualizadoEm,
        });
        alterada.EnsureSuccessStatusCode();

        var aviso = Assert.Single(await Lista(cliente), n => n.Tipo == TipoNotificacao.ALTERACAO_RESERVA);
        Assert.Contains(antiga.Nome, aviso.Mensagem);
        Assert.Contains(nova.Nome, aviso.Mensagem);

        api.Tempo.Fixar(new DateTime(2030, 5, 9, 9, 0, 0));
        await Processar();
        Assert.Contains(await Lista(cliente), n => n.Tipo == TipoNotificacao.LEMBRETE_24H && n.Mensagem.Contains(nova.Nome));
    }

    [Fact]
    public async Task Marcar_lida_so_vale_para_o_dono_e_marcar_todas_conta_as_que_mudaram()
    {
        var admin = await api.Admin();
        var (_, professor) = await Pessoa("PROFESSOR");
        var r1 = await NovaReserva(professor, (await NovaSala(admin)).Id, "2030-05-10", "09:00", "10:00");
        var r2 = await NovaReserva(professor, (await NovaSala(admin)).Id, "2030-05-10", "11:00", "12:00");
        var (_, cliente) = await Pessoa("ALUNO");
        var (_, outro) = await Pessoa("ALUNO");
        await Inscrever(cliente, r1.Id);
        await Inscrever(cliente, r2.Id);
        var minhas = await Lista(cliente);

        Assert.Equal(HttpStatusCode.NotFound, (await outro.PostAsync($"/api/notificacoes/{minhas[0].Id}/lida", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.PostAsync("/api/notificacoes/999999/lida", null)).StatusCode);

        var lida = await (await cliente.PostAsync($"/api/notificacoes/{minhas[0].Id}/lida", null)).Content.ReadFromJsonAsync<NotificacaoResponse>(ApiFactory.Json);
        Assert.True(lida!.Lida);
        Assert.NotNull(lida.LidaEm);
        Assert.Single(await Lista(cliente, somenteNaoLidas: true));

        var todas = await (await cliente.PostAsync("/api/notificacoes/lidas", null)).Content.ReadFromJsonAsync<MarcadasResponse>(ApiFactory.Json);
        Assert.Equal(1, todas!.Marcadas);
        Assert.Empty(await Lista(cliente, somenteNaoLidas: true));
        Assert.Empty(await Lista(outro));
    }

    [Fact]
    public async Task Listagem_valida_paginacao_e_exige_login()
    {
        var (_, cliente) = await Pessoa("ALUNO");
        Assert.Equal(HttpStatusCode.BadRequest, (await cliente.GetAsync("/api/notificacoes?pagina=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await cliente.GetAsync("/api/notificacoes?tamanho=101")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/notificacoes")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await api.Admin()).GetAsync("/api/notificacoes/contagem")).StatusCode);
    }

    [Fact]
    public async Task Dois_processadores_em_paralelo_enviam_cada_lembrete_uma_vez()
    {
        var admin = await api.Admin();
        var (_, professor) = await Pessoa("PROFESSOR");
        var sala = await NovaSala(admin);
        var reservas = new List<ReservaResponse>();
        for (var h = 8; h < 14; h++)
            reservas.Add(await NovaReserva(professor, sala.Id, "2030-05-10", $"{h:00}:00", $"{h:00}:30"));
        var clientes = new List<HttpClient>();
        for (var i = 0; i < 4; i++)
        {
            var (_, c) = await Pessoa("ALUNO");
            clientes.Add(c);
            foreach (var r in reservas)
                await Inscrever(c, r.Id);
        }

        api.Tempo.Fixar(new DateTime(2030, 5, 9, 14, 0, 0));
        var antes = await api.NoBanco(db => db.Notificacoes.CountAsync(n => n.EnviadaEm != null));
        var enviados = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(Processar)));
        var depois = await api.NoBanco(db => db.Notificacoes.CountAsync(n => n.EnviadaEm != null));

        // Cada linha é enviada por um único processador (a soma dos retornos bate com as linhas que mudaram).
        Assert.Equal(depois - antes, enviados.Sum());
        foreach (var c in clientes)
            Assert.Equal(6, (await Lista(c)).Count(n => n.Tipo == TipoNotificacao.LEMBRETE_24H));
    }
}
