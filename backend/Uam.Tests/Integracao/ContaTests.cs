using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Uam.Api.Contracts;
using Uam.Api.Domain;

namespace Uam.Tests.Integracao;

/// <summary>RF26–RF28: nova senha pelo administrador e exclusão lógica da conta.</summary>
public class ContaTests : IClassFixture<ApiFactory>
{
    private const string Nova = "OutraSenha@456";
    private readonly ApiFactory api;

    public ContaTests(ApiFactory api)
    {
        this.api = api;
        api.Tempo.Fixar(new DateTime(2030, 5, 1, 8, 0, 0));
    }

    private async Task<(UsuarioResponse Usuario, HttpClient Cliente)> Pessoa(string perfil = "ALUNO")
    {
        var usuario = await api.Aprovado(perfil);
        return (usuario, api.ComToken((await api.Entrar(usuario.Email)).Token));
    }

    private async Task<(UsuarioResponse Usuario, HttpClient Cliente)> OutroAdmin()
    {
        var usuario = await api.Aprovado();
        (await (await api.Admin()).PutAsJsonAsync($"/api/usuarios/{usuario.Id}",
            new { usuario.Nome, usuario.Email, perfil = "ADMIN", status = "ATIVO" })).EnsureSuccessStatusCode();
        return (usuario, api.ComToken((await api.Entrar(usuario.Email)).Token));
    }

    private async Task<ReservaResponse> Reserva(HttpClient professor, string inicio = "10:00", string fim = "11:00")
    {
        var sala = await (await (await api.Admin()).PostAsJsonAsync("/api/salas",
            new { nome = $"Sala {Guid.NewGuid():N}", tipoSalaId = 1, capacidade = 30, localizacao = "Bloco A" }))
            .Content.ReadFromJsonAsync<SalaResponse>(ApiFactory.Json);
        var resposta = await professor.PostAsJsonAsync("/api/reservas", new
        {
            nome = "Atividade", descricao = "Descrição", tipoAtividadeId = 1, salaId = sala!.Id, data = "2030-05-10",
            horaInicio = inicio, horaFim = fim, limiteParticipantes = 20,
        });
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<ReservaResponse>(ApiFactory.Json))!;
    }

    private static async Task Inscrever(HttpClient cliente, ReservaResponse reserva) =>
        (await cliente.PostAsync($"/api/reservas/{reserva.Id}/inscricoes", null)).EnsureSuccessStatusCode();

    private Task<HttpResponseMessage> Pedir(string email) =>
        api.CreateClient().PostAsJsonAsync("/api/auth/recuperar-senha", new { email });

    private Task<HttpResponseMessage> Login(string email, string senha) =>
        api.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, senha });

    private static Task<HttpResponseMessage> ExcluirPropria(HttpClient cliente, string senha = ApiFactory.Senha) =>
        cliente.PostAsJsonAsync("/api/conta/excluir", new { senha });

    private Task<int> Pendentes(int usuarioId) =>
        api.NoBanco(db => db.PedidosRecuperacaoSenha.CountAsync(p => p.UsuarioId == usuarioId && p.AtendidoEm == null));

    private Task<Usuario> NoBanco(int id) => api.NoBanco(db => db.Usuarios.AsNoTracking().SingleAsync(u => u.Id == id));

    private const string NaoEhMaisAdmin = "Você não é mais um administrador ativo.";
    private const int ChaveEdicao = 0x55414D01;

    /// <summary>Segura a trava de edição de usuários em outra conexão enquanto a ação roda.</summary>
    private Task ComEdicaoTravada(Func<Task> acao) => api.NoBanco(async db =>
    {
        await using var transacao = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({(long)ChaveEdicao})");
        await acao();
        await transacao.CommitAsync();
    });

    /// <summary>Espera até haver exatamente essa quantidade de pedidos parados na trava de edição.</summary>
    private async Task NaFila(int quantidade)
    {
        for (var tentativa = 0; tentativa < 200; tentativa++)
        {
            var parados = await api.NoBanco(db => db.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value" FROM pg_locks
                WHERE locktype = 'advisory' AND NOT granted AND objid = {ChaveEdicao}
                  AND database = (SELECT oid FROM pg_database WHERE datname = current_database())
                """).SingleAsync());
            if (parados == quantidade)
                return;
            await Task.Delay(50);
        }
        Assert.Fail($"Esperava {quantidade} pedido(s) na fila da trava de edição.");
    }

    [Fact]
    public async Task Senha_errada_responde_sem_esperar_a_trava_de_edicao()
    {
        var (usuario, cliente) = await Pessoa();

        await ComEdicaoTravada(async () =>
        {
            var resposta = await ExcluirPropria(cliente, "errada-123").WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        });

        Assert.Equal(StatusUsuario.ATIVO, (await NoBanco(usuario.Id)).Status);
    }

    [Fact]
    public async Task Senha_trocada_enquanto_a_exclusao_esperava_e_conferida_de_novo()
    {
        var (usuario, cliente) = await Pessoa();
        var (outro, _) = await Pessoa();
        await (await api.Admin()).PutAsJsonAsync($"/api/usuarios/{outro.Id}/senha", new { novaSenha = Nova });
        var outroHash = (await NoBanco(outro.Id)).SenhaHash;

        Task<HttpResponseMessage> pedido = null!;
        await ComEdicaoTravada(async () =>
        {
            pedido = ExcluirPropria(cliente);
            await NaFila(1);
            await api.NoBanco(db => db.Usuarios.Where(u => u.Id == usuario.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.SenhaHash, outroHash)));
        });
        var resposta = await pedido;

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Contains("Senha atual incorreta.", await resposta.Content.ReadAsStringAsync());
        Assert.Equal(StatusUsuario.ATIVO, (await NoBanco(usuario.Id)).Status);
    }

    [Fact]
    public async Task Admin_desativado_enquanto_esperava_nao_define_a_senha()
    {
        var (admin, cliente) = await OutroAdmin();
        var usuario = await api.Aprovado();
        var hash = (await NoBanco(usuario.Id)).SenhaHash;

        Task<HttpResponseMessage> pedido = null!;
        await ComEdicaoTravada(async () =>
        {
            pedido = cliente.PutAsJsonAsync($"/api/usuarios/{usuario.Id}/senha", new { novaSenha = Nova });
            await NaFila(1);
            await api.NoBanco(db => db.Usuarios.Where(u => u.Id == admin.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, StatusUsuario.INATIVO)));
        });
        var resposta = await pedido;

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        Assert.Contains(NaoEhMaisAdmin, await resposta.Content.ReadAsStringAsync());
        Assert.Equal(hash, (await NoBanco(usuario.Id)).SenhaHash);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Aprovacao_e_exclusao_simultaneas_seguem_a_ordem_da_trava(bool exclusaoPrimeiro)
    {
        var pendente = await api.Registrar();
        var solicitacao = await api.SolicitacaoDe(pendente.Id);
        var admin = await api.Admin();
        Task<HttpResponseMessage> Excluir() => admin.DeleteAsync($"/api/usuarios/{pendente.Id}");
        Task<HttpResponseMessage> Aprovar() => admin.PostAsJsonAsync($"/api/solicitacoes/{solicitacao}/aprovar", new { });

        Task<HttpResponseMessage> primeiro = null!, segundo = null!;
        await ComEdicaoTravada(async () =>
        {
            primeiro = exclusaoPrimeiro ? Excluir() : Aprovar();
            await NaFila(1);
            segundo = exclusaoPrimeiro ? Aprovar() : Excluir();
            await NaFila(2);
        });
        var exclusao = await (exclusaoPrimeiro ? primeiro : segundo);
        var aprovacao = await (exclusaoPrimeiro ? segundo : primeiro);

        Assert.Equal(HttpStatusCode.OK, exclusao.StatusCode);
        Assert.Equal(exclusaoPrimeiro ? HttpStatusCode.Conflict : HttpStatusCode.NoContent, aprovacao.StatusCode);
        var depois = await NoBanco(pendente.Id);
        Assert.Equal(StatusUsuario.EXCLUIDO, depois.Status);
        Assert.Equal(exclusaoPrimeiro ? Perfil.PENDENTE : Perfil.ALUNO, depois.Perfil);
    }

    [Fact]
    public async Task Pedido_de_senha_responde_sempre_igual_e_nao_duplica()
    {
        var ativo = await api.Aprovado();
        var pendente = await api.Registrar();
        var (inativo, _) = await Pessoa();
        await (await api.Admin()).PutAsJsonAsync($"/api/usuarios/{inativo.Id}",
            new { inativo.Nome, inativo.Email, perfil = "ALUNO", status = "INATIVO" });

        var respostas = await Task.WhenAll(
            Pedir(ativo.Email), Pedir(ativo.Email.ToUpperInvariant()), Pedir(ativo.Email), Pedir(ativo.Email),
            Pedir(pendente.Email), Pedir(inativo.Email), Pedir(ApiFactory.NovoEmail()));

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.Accepted, r.StatusCode));
        var corpos = await Task.WhenAll(respostas.Select(r => r.Content.ReadAsStringAsync()));
        Assert.Single(corpos.Distinct());
        Assert.Equal(1, await Pendentes(ativo.Id));
        Assert.Equal(0, await Pendentes(pendente.Id));
        Assert.Equal(0, await Pendentes(inativo.Id));
        Assert.Equal(HttpStatusCode.BadRequest, (await Pedir("invalido")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Pedir("")).StatusCode);
    }

    [Fact]
    public async Task Admin_ve_o_pedido_e_define_a_nova_senha()
    {
        var usuario = await api.Aprovado();
        await Pedir(usuario.Email);
        var admin = await api.Admin();
        var atualizadoEm = (await NoBanco(usuario.Id)).AtualizadoEm;

        var lista = await admin.GetFromJsonAsync<List<PedidoSenhaResponse>>("/api/usuarios/pedidos-senha", ApiFactory.Json);
        Assert.Contains(lista!, p => p.UsuarioId == usuario.Id && p.Email == usuario.Email);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PutAsJsonAsync($"/api/usuarios/{usuario.Id}/senha", new { novaSenha = "curta" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await admin.PutAsJsonAsync($"/api/usuarios/{usuario.Id}/senha", new { novaSenha = Nova })).StatusCode);

        Assert.Equal(0, await Pendentes(usuario.Id));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(usuario.Email, ApiFactory.Senha)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(usuario.Email, Nova)).StatusCode);
        Assert.Equal(atualizadoEm, (await NoBanco(usuario.Id)).AtualizadoEm);
        Assert.Equal(HttpStatusCode.NotFound,
            (await admin.PutAsJsonAsync("/api/usuarios/999999/senha", new { novaSenha = Nova })).StatusCode);
    }

    [Theory]
    [InlineData("ALUNO")]
    [InlineData("PROFESSOR")]
    public async Task Rotas_de_administrador_recusam_os_demais(string perfil)
    {
        var (usuario, cliente) = await Pessoa(perfil);
        var anonimo = api.CreateClient();

        foreach (var (c, esperado) in new[] { (cliente, HttpStatusCode.Forbidden), (anonimo, HttpStatusCode.Unauthorized) })
        {
            Assert.Equal(esperado, (await c.GetAsync("/api/usuarios/pedidos-senha")).StatusCode);
            Assert.Equal(esperado, (await c.PutAsJsonAsync($"/api/usuarios/{usuario.Id}/senha", new { novaSenha = Nova })).StatusCode);
            Assert.Equal(esperado, (await c.GetAsync($"/api/usuarios/{usuario.Id}/exclusao")).StatusCode);
            Assert.Equal(esperado, (await c.DeleteAsync($"/api/usuarios/{usuario.Id}")).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await ExcluirPropria(anonimo)).StatusCode);
    }

    [Fact]
    public async Task Senha_errada_nao_exclui_e_admin_nao_usa_a_rota_propria()
    {
        var (usuario, cliente) = await Pessoa();
        var resposta = await ExcluirPropria(cliente, "errada-123");
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Contains("Senha atual incorreta.", await resposta.Content.ReadAsStringAsync());
        Assert.Equal(StatusUsuario.ATIVO, (await NoBanco(usuario.Id)).Status);

        var admin = await api.Admin();
        Assert.Equal(HttpStatusCode.Forbidden, (await ExcluirPropria(admin, ApiFactory.AdminSenha)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/conta/exclusao")).StatusCode);
    }

    [Fact]
    public async Task Professor_exclui_a_conta_com_cascata_e_so_a_flag()
    {
        var (professor, cliente) = await Pessoa("PROFESSOR");
        var (outro, clienteOutro) = await Pessoa("PROFESSOR");
        var (aluno, clienteAluno) = await Pessoa();
        var propria = await Reserva(cliente);
        var alheia = await Reserva(clienteOutro, "14:00", "15:00");
        await Inscrever(clienteAluno, propria);
        await Inscrever(cliente, alheia);
        var antes = await NoBanco(professor.Id);

        var previa = await cliente.GetFromJsonAsync<ExclusaoResponse>("/api/conta/exclusao", ApiFactory.Json);
        Assert.Equal(new ExclusaoResponse(1, 1, 1), previa);
        Assert.Equal(HttpStatusCode.NoContent, (await ExcluirPropria(cliente)).StatusCode);

        var depois = await NoBanco(professor.Id);
        Assert.Equal(StatusUsuario.EXCLUIDO, depois.Status);
        Assert.NotNull(depois.ExcluidoEm);
        Assert.Equal((antes.Nome, antes.Email, antes.SenhaHash), (depois.Nome, depois.Email, depois.SenhaHash));
        await api.NoBanco(async db =>
        {
            Assert.Equal(StatusReserva.CANCELADA, (await db.Reservas.SingleAsync(r => r.Id == propria.Id)).Status);
            Assert.Equal(StatusReserva.CONFIRMADA, (await db.Reservas.SingleAsync(r => r.Id == alheia.Id)).Status);
            Assert.False(await db.Inscricoes.AnyAsync(i => (i.UsuarioId == professor.Id || i.ReservaId == propria.Id)
                && i.Status == StatusInscricao.ATIVA));
            Assert.True(await db.Notificacoes.AnyAsync(n => n.UsuarioId == aluno.Id && n.Tipo == TipoNotificacao.CANCELAMENTO_RESERVA));
            Assert.False(await db.Notificacoes.AnyAsync(n => n.UsuarioId == professor.Id && n.Tipo == TipoNotificacao.CANCELAMENTO_RESERVA));
        });

        // Sem acesso, fora das listas e com o e-mail ainda ocupado.
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/auth/me")).StatusCode);
        var login = await Login(professor.Email, ApiFactory.Senha);
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Contains("E-mail ou senha inválidos.", await login.Content.ReadAsStringAsync());
        var admin = await api.Admin();
        foreach (var rota in new[] { "/api/usuarios", "/api/usuarios?status=EXCLUIDO" })
            Assert.DoesNotContain((await admin.GetFromJsonAsync<List<UsuarioResponse>>(rota, ApiFactory.Json))!, u => u.Id == professor.Id);
        Assert.DoesNotContain(
            (await admin.GetFromJsonAsync<List<ProfessorResumoResponse>>("/api/professores", ApiFactory.Json))!, p => p.Id == professor.Id);
        var cadastro = await api.CreateClient().PostAsJsonAsync("/api/auth/registro",
            new { nome = "Outro", email = professor.Email, senha = ApiFactory.Senha, perfil = "ALUNO" });
        Assert.Equal(HttpStatusCode.Conflict, cadastro.StatusCode);
        Assert.Contains("E-mail já cadastrado.", await cadastro.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Conta_excluida_nao_pode_ser_alterada_nem_excluida_de_novo()
    {
        var usuario = await api.Aprovado();
        await Pedir(usuario.Email);
        var admin = await api.Admin();
        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync($"/api/usuarios/{usuario.Id}")).StatusCode);
        var excluidoEm = (await NoBanco(usuario.Id)).ExcluidoEm;

        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/usuarios/{usuario.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.GetAsync($"/api/usuarios/{usuario.Id}/exclusao")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PutAsJsonAsync($"/api/usuarios/{usuario.Id}/senha", new { novaSenha = Nova })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync($"/api/usuarios/{usuario.Id}",
            new { usuario.Nome, usuario.Email, perfil = "ALUNO", status = "ATIVO" })).StatusCode);
        Assert.Equal(excluidoEm, (await NoBanco(usuario.Id)).ExcluidoEm);
        var pedidos = await admin.GetFromJsonAsync<List<PedidoSenhaResponse>>("/api/usuarios/pedidos-senha", ApiFactory.Json);
        Assert.DoesNotContain(pedidos!, p => p.UsuarioId == usuario.Id);
        Assert.Equal(HttpStatusCode.Accepted, (await Pedir(usuario.Email)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync("/api/usuarios/999999")).StatusCode);
    }

    [Fact]
    public async Task Admin_exclui_pendente_e_inativo_e_a_solicitacao_deixa_de_valer()
    {
        var pendente = await api.Registrar();
        var solicitacao = await api.SolicitacaoDe(pendente.Id);
        var (inativo, _) = await Pessoa();
        var admin = await api.Admin();
        await admin.PutAsJsonAsync($"/api/usuarios/{inativo.Id}",
            new { inativo.Nome, inativo.Email, perfil = "ALUNO", status = "INATIVO" });

        foreach (var id in new[] { pendente.Id, inativo.Id })
            Assert.Equal(new ExclusaoResponse(0, 0, 0), await (await admin.DeleteAsync($"/api/usuarios/{id}"))
                .Content.ReadFromJsonAsync<ExclusaoResponse>(ApiFactory.Json));

        var lista = await admin.GetFromJsonAsync<List<SolicitacaoResponse>>("/api/solicitacoes", ApiFactory.Json);
        Assert.DoesNotContain(lista!, s => s.UsuarioId == pendente.Id);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync($"/api/solicitacoes/{solicitacao}/aprovar", new { })).StatusCode);
        Assert.Equal(Perfil.PENDENTE, (await NoBanco(pendente.Id)).Perfil);
    }

    [Fact]
    public async Task Admin_nao_exclui_a_si_mesmo_e_dois_admins_nao_se_excluem_juntos()
    {
        var (a, clienteA) = await OutroAdmin();
        var (b, clienteB) = await OutroAdmin();

        var propria = await clienteA.DeleteAsync($"/api/usuarios/{a.Id}");
        Assert.Equal(HttpStatusCode.Conflict, propria.StatusCode);
        Assert.Contains("própria conta", await propria.Content.ReadAsStringAsync());

        // Os dois passam pela autenticação e ficam na fila da trava; só então ela é solta.
        Task<HttpResponseMessage> primeiro = null!, segundo = null!;
        await ComEdicaoTravada(async () =>
        {
            primeiro = clienteA.DeleteAsync($"/api/usuarios/{b.Id}");
            segundo = clienteB.DeleteAsync($"/api/usuarios/{a.Id}");
            await NaFila(2);
        });
        var respostas = await Task.WhenAll(primeiro, segundo);

        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.OK);
        var recusada = Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.Forbidden);
        Assert.Contains(NaoEhMaisAdmin, await recusada.Content.ReadAsStringAsync());
        Assert.Equal(1, await api.NoBanco(db => db.Usuarios.CountAsync(
            u => (u.Id == a.Id || u.Id == b.Id) && u.Status == StatusUsuario.ATIVO)));
    }

    [Fact]
    public async Task Exclusoes_concorrentes_com_cancelamentos_e_inscricoes_nao_deixam_nada_ativo()
    {
        var admin = await api.Admin();
        var (professor, clienteProfessor) = await Pessoa("PROFESSOR");
        var reservas = new[]
        {
            await Reserva(clienteProfessor, "08:00", "09:00"),
            await Reserva(clienteProfessor, "10:00", "11:00"),
            await Reserva(clienteProfessor, "12:00", "13:00"),
        };
        var alunos = new List<(UsuarioResponse Usuario, HttpClient Cliente)>();
        for (var i = 0; i < 6; i++)
        {
            alunos.Add(await Pessoa());
            await Inscrever(alunos[i].Cliente, reservas[0]);
            await Inscrever(alunos[i].Cliente, reservas[1]);
        }

        var pedidos = new List<Task<HttpResponseMessage>>
        {
            clienteProfessor.PostAsync($"/api/reservas/{reservas[0].Id}/cancelar", null),
            ExcluirPropria(clienteProfessor),
            admin.DeleteAsync($"/api/usuarios/{professor.Id}"),
        };
        pedidos.AddRange(alunos.Take(3).Select(a => ExcluirPropria(a.Cliente)));
        pedidos.AddRange(alunos.Select(a => a.Cliente.PostAsync($"/api/reservas/{reservas[2].Id}/inscricoes", null)));

        var respostas = await Task.WhenAll(pedidos);

        Assert.All(respostas, r => Assert.True((int)r.StatusCode < 500, $"{(int)r.StatusCode}"));
        var excluidos = alunos.Take(3).Select(a => a.Usuario.Id).Append(professor.Id).ToArray();
        await api.NoBanco(async db =>
        {
            Assert.Equal(excluidos.Length,
                await db.Usuarios.CountAsync(u => excluidos.Contains(u.Id) && u.Status == StatusUsuario.EXCLUIDO));
            var ids = reservas.Select(r => r.Id).ToArray();
            Assert.False(await db.Reservas.AnyAsync(r => ids.Contains(r.Id) && r.Status == StatusReserva.CONFIRMADA));
            Assert.False(await db.Inscricoes.AnyAsync(
                i => (ids.Contains(i.ReservaId) || excluidos.Contains(i.UsuarioId)) && i.Status == StatusInscricao.ATIVA));
        });
    }
}
