using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Uam.Api.Contracts;
using Uam.Api.Domain;

namespace Uam.Tests.Integracao;

/// <summary>RF04: consulta e gerenciamento de usuários.</summary>
public class UsuariosTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private async Task<List<UsuarioResponse>> Listar(string query = "") =>
        (await (await api.Admin()).GetFromJsonAsync<List<UsuarioResponse>>($"/api/usuarios{query}", ApiFactory.Json))!;

    private async Task<HttpResponseMessage> Atualizar(UsuarioResponse u, string? nome = null, string? email = null,
        string? perfil = null, string? status = null) =>
        await (await api.Admin()).PutAsJsonAsync($"/api/usuarios/{u.Id}", new
        {
            nome = nome ?? u.Nome,
            email = email ?? u.Email,
            perfil = perfil ?? u.Perfil.ToString(),
            status = status ?? u.Status.ToString(),
        });

    private async Task<UsuarioResponse> Obter(int id) =>
        (await (await api.Admin()).GetFromJsonAsync<UsuarioResponse>($"/api/usuarios/{id}", ApiFactory.Json))!;

    [Fact]
    public async Task Lista_filtra_por_busca_perfil_e_status_ordenando_por_nome()
    {
        var marca = Guid.NewGuid().ToString("N")[..10];
        var zelia = await api.Registrar(nome: $"Zélia {marca}");
        var bruno = await api.Registrar(nome: $"Bruno {marca}");

        Assert.Equal([bruno.Id, zelia.Id], (await Listar($"?busca={marca.ToUpperInvariant()}")).Select(u => u.Id));
        Assert.Equal(zelia.Id, Assert.Single(await Listar($"?busca={zelia.Email.ToUpperInvariant()}")).Id);
        Assert.Equal(2, (await Listar($"?busca={marca}&perfil=PENDENTE&status=ATIVO")).Count);
        Assert.Empty(await Listar($"?busca={marca}&status=INATIVO"));
        Assert.Empty(await Listar($"?busca={marca}&perfil=ADMIN"));
        Assert.Empty(await Listar("?busca=%25%25%25"));
    }

    [Fact]
    public async Task Lista_nao_expoe_hash_de_senha()
    {
        var corpo = await (await api.Admin()).GetStringAsync("/api/usuarios");

        Assert.DoesNotContain("senha", corpo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Usuario_inexistente_retorna_404()
    {
        var admin = await api.Admin();

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/api/usuarios/999999")).StatusCode);
        var put = await admin.PutAsJsonAsync("/api/usuarios/999999",
            new { nome = "X", email = ApiFactory.NovoEmail(), perfil = "ALUNO", status = "ATIVO" });
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
    }

    [Fact]
    public async Task Atualiza_dados_perfil_e_status()
    {
        var usuario = await api.Aprovado();
        var novoEmail = ApiFactory.NovoEmail();

        var resposta = await Atualizar(usuario, " Novo Nome ", $" {novoEmail.ToUpperInvariant()} ", "PROFESSOR", "INATIVO");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var salvo = await Obter(usuario.Id);
        Assert.Equal(("Novo Nome", novoEmail, Perfil.PROFESSOR, StatusUsuario.INATIVO), (salvo.Nome, salvo.Email, salvo.Perfil, salvo.Status));
        Assert.True(salvo.AtualizadoEm > salvo.CriadoEm);

        Assert.Equal(HttpStatusCode.OK, (await Atualizar(salvo, status: "ATIVO")).StatusCode);
        Assert.Equal(Perfil.PROFESSOR, (await api.Entrar(novoEmail)).Usuario.Perfil);
    }

    [Fact]
    public async Task Troca_de_perfil_tem_efeito_imediato_no_token_existente()
    {
        var usuario = await api.Aprovado();
        var cliente = api.ComToken((await api.Entrar(usuario.Email)).Token);

        await Atualizar(usuario, perfil: "ADMIN");
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/api/usuarios")).StatusCode);

        await Atualizar(usuario, perfil: "ALUNO");
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync("/api/usuarios")).StatusCode);
    }

    [Fact]
    public async Task Email_de_outro_usuario_retorna_409()
    {
        var a = await api.Aprovado();
        var b = await api.Aprovado();

        Assert.Equal(HttpStatusCode.Conflict, (await Atualizar(a, email: b.Email.ToUpperInvariant())).StatusCode);
        Assert.Equal(a.Email, (await Obter(a.Id)).Email);
    }

    [Theory]
    [InlineData("PENDENTE", "ATIVO")]
    [InlineData("ALUNO", "EXCLUIDO")]
    [InlineData("COORDENADOR", "ATIVO")]
    [InlineData("ALUNO", "BLOQUEADO")]
    public async Task Perfil_ou_status_invalidos_retornam_400(string perfil, string status)
    {
        var usuario = await api.Aprovado();

        Assert.Equal(HttpStatusCode.BadRequest, (await Atualizar(usuario, perfil: perfil, status: status)).StatusCode);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData(null, "invalido")]
    public async Task Dados_invalidos_retornam_400(string? nome, string? email)
    {
        var usuario = await api.Aprovado();

        Assert.Equal(HttpStatusCode.BadRequest, (await Atualizar(usuario, nome, email)).StatusCode);
    }

    [Fact]
    public async Task Pendente_nao_recebe_perfil_fora_da_aprovacao_mas_pode_ser_inativado()
    {
        var pendente = await api.Registrar();

        Assert.Equal(HttpStatusCode.BadRequest, (await Atualizar(pendente, perfil: "ADMIN")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Atualizar(pendente, status: "INATIVO")).StatusCode);
    }

    [Theory]
    [InlineData("ALUNO", "ATIVO")]
    [InlineData("ADMIN", "INATIVO")]
    public async Task Admin_nao_altera_proprio_perfil_ou_status(string perfil, string status)
    {
        var admin = (await api.Entrar(ApiFactory.AdminEmail, ApiFactory.AdminSenha)).Usuario;

        Assert.Equal(HttpStatusCode.BadRequest, (await Atualizar(admin, perfil: perfil, status: status)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Atualizar(admin)).StatusCode);
    }

    [Fact]
    public async Task Edicao_com_dados_desatualizados_retorna_409()
    {
        var usuario = await api.Aprovado();
        var lido = await Obter(usuario.Id);
        var admin = await api.Admin();
        Task<HttpResponseMessage> Salvar(string nome, DateTime atualizadoEm) => admin.PutAsJsonAsync($"/api/usuarios/{lido.Id}",
            new { nome, email = lido.Email, perfil = "ALUNO", status = "ATIVO", atualizadoEm });

        var primeira = await Salvar("Primeira", lido.AtualizadoEm);
        var segunda = await Salvar("Segunda", lido.AtualizadoEm);

        Assert.Equal(HttpStatusCode.OK, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        Assert.Equal("Primeira", (await Obter(lido.Id)).Nome);
        // O valor devolvido pelo próprio PUT serve para a edição seguinte.
        var salvo = (await primeira.Content.ReadFromJsonAsync<UsuarioResponse>(ApiFactory.Json))!;
        Assert.Equal(HttpStatusCode.OK, (await Salvar("Terceira", salvo.AtualizadoEm)).StatusCode);
    }

    [Fact]
    public async Task Edicoes_simultaneas_da_mesma_versao_aceitam_somente_uma()
    {
        var lido = await Obter((await api.Aprovado()).Id);
        var admin = await api.Admin();

        var respostas = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => admin.PutAsJsonAsync($"/api/usuarios/{lido.Id}",
            new { nome = $"Edição {i}", email = lido.Email, perfil = "ALUNO", status = "ATIVO", atualizadoEm = lido.AtualizadoEm })));

        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(5, respostas.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Theory]
    [InlineData("ALUNO", "ATIVO")]
    [InlineData("ADMIN", "INATIVO")]
    public async Task Admins_se_rebaixando_ao_mesmo_tempo_nao_deixam_o_sistema_sem_admin(string perfil, string status)
    {
        for (var rodada = 0; rodada < 5; rodada++)
        {
            var a = await api.Aprovado();
            var b = await api.Aprovado();
            await Atualizar(a, perfil: "ADMIN");
            await Atualizar(b, perfil: "ADMIN");
            var clienteA = api.ComToken((await api.Entrar(a.Email)).Token);
            var clienteB = api.ComToken((await api.Entrar(b.Email)).Token);
            // Deixa A e B como os únicos administradores ativos.
            await api.NoBanco(db => db.Usuarios.Where(u => u.Perfil == Perfil.ADMIN && u.Id != a.Id && u.Id != b.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, StatusUsuario.INATIVO)));

            var respostas = await Task.WhenAll(
                clienteA.PutAsJsonAsync($"/api/usuarios/{b.Id}", new { nome = b.Nome, email = b.Email, perfil, status }),
                clienteB.PutAsJsonAsync($"/api/usuarios/{a.Id}", new { nome = a.Nome, email = a.Email, perfil, status }));

            var ativos = await api.NoBanco(db => db.Usuarios.CountAsync(u => u.Perfil == Perfil.ADMIN && u.Status == StatusUsuario.ATIVO));
            Assert.Equal(1, ativos);
            Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.OK);

            // Restaura o admin dos testes para a próxima rodada.
            await api.NoBanco(db => db.Usuarios.Where(u => u.Email == ApiFactory.AdminEmail)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, StatusUsuario.ATIVO)));
        }
    }

    [Fact]
    public async Task Caractere_nulo_em_texto_retorna_400()
    {
        var usuario = await api.Aprovado();
        var admin = await api.Admin();

        Assert.Equal(HttpStatusCode.BadRequest, (await Atualizar(usuario, nome: "a\0b")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Atualizar(usuario, email: "a\0b@teste.local")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/usuarios?busca=a%00b")).StatusCode);
        var login = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = "a\0@teste.local", senha = "x" });
        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);
    }
}
