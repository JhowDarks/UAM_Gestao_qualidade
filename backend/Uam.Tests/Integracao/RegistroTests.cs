using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Uam.Api.Contracts;
using Uam.Api.Domain;

namespace Uam.Tests.Integracao;

/// <summary>RF01: cadastro.</summary>
public class RegistroTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private Task<HttpResponseMessage> Post(object corpo) => api.CreateClient().PostAsJsonAsync("/api/auth/registro", corpo);

    [Theory]
    [InlineData("ALUNO")]
    [InlineData("PROFESSOR")]
    public async Task Cadastro_nasce_pendente_com_solicitacao(string perfil)
    {
        var email = ApiFactory.NovoEmail();

        var resposta = await Post(new { nome = "  Ana  ", email = $"  {email.ToUpperInvariant()} ", senha = ApiFactory.Senha, perfil });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.DoesNotContain("senha", corpo, StringComparison.OrdinalIgnoreCase);

        var usuario = await api.NoBanco(db => db.Usuarios.Include(u => u.Solicitacoes).SingleAsync(u => u.Email == email));
        Assert.Equal("Ana", usuario.Nome);
        Assert.Equal(Perfil.PENDENTE, usuario.Perfil);
        Assert.Equal(StatusUsuario.ATIVO, usuario.Status);
        var solicitacao = Assert.Single(usuario.Solicitacoes);
        Assert.Equal(Enum.Parse<Perfil>(perfil), solicitacao.PerfilSolicitado);
        Assert.Equal(StatusSolicitacao.PENDENTE, solicitacao.Status);
        Assert.Null(solicitacao.AnalisadoEm);

        Assert.NotEqual(ApiFactory.Senha, usuario.SenhaHash);
        Assert.NotEqual(PasswordVerificationResult.Failed,
            new PasswordHasher<Usuario>().VerifyHashedPassword(usuario, usuario.SenhaHash, ApiFactory.Senha));
    }

    [Theory]
    [InlineData("ADMIN")]
    [InlineData("admin")]
    [InlineData("PENDENTE")]
    [InlineData("COORDENADOR")]
    [InlineData("1")]
    [InlineData(1)]
    [InlineData(null)]
    public async Task Cadastro_publico_so_aceita_aluno_ou_professor(object? perfil)
    {
        var email = ApiFactory.NovoEmail();

        var resposta = await Post(new { nome = "Ana", email, senha = ApiFactory.Senha, perfil });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.False(await api.NoBanco(db => db.Usuarios.AnyAsync(u => u.Email == email)));
    }

    [Theory]
    [InlineData("", "a@teste.local", "Senha@12345")]
    [InlineData("   ", "b@teste.local", "Senha@12345")]
    [InlineData("Ana", "", "Senha@12345")]
    [InlineData("Ana", "sem-arroba", "Senha@12345")]
    [InlineData("Ana", "c@teste.local", "")]
    [InlineData("Ana", "d@teste.local", "1234567")]
    [InlineData("Ana", "e@teste.local", "        ")]
    public async Task Cadastro_valida_campos(string nome, string email, string senha)
    {
        var resposta = await Post(new { nome, email, senha, perfil = "ALUNO" });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Theory]
    [InlineData(151, 0, 8)]
    [InlineData(3, 255, 8)]
    [InlineData(3, 0, 129)]
    public async Task Cadastro_respeita_tamanhos_maximos(int nome, int email, int senha)
    {
        var resposta = await Post(new
        {
            nome = new string('n', nome),
            email = email == 0 ? ApiFactory.NovoEmail() : new string('e', email - 6) + "@x.com",
            senha = new string('s', senha),
            perfil = "ALUNO",
        });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Cadastro_aceita_limites_exatos()
    {
        var resposta = await Post(new { nome = new string('n', 150), email = ApiFactory.NovoEmail(), senha = "12345678", perfil = "ALUNO" });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
    }

    [Fact]
    public async Task Email_e_unico_sem_diferenciar_maiusculas()
    {
        var usuario = await api.Registrar();

        var resposta = await Post(new { nome = "Outra", email = $" {usuario.Email.ToUpperInvariant()}", senha = ApiFactory.Senha, perfil = "PROFESSOR" });

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Fact]
    public async Task Cadastros_simultaneos_com_mesmo_email_criam_uma_unica_conta()
    {
        var email = ApiFactory.NovoEmail();

        var respostas = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => Post(new { nome = "Ana", email, senha = ApiFactory.Senha, perfil = "ALUNO" })));

        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(7, respostas.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await api.NoBanco(db => db.Usuarios.CountAsync(u => u.Email == email)));
    }

    [Fact]
    public async Task Campos_extras_nao_elevam_privilegio()
    {
        var resposta = await Post(new { nome = "Ana", email = ApiFactory.NovoEmail(), senha = ApiFactory.Senha, perfil = "ALUNO", status = "INATIVO", id = 1 });

        var usuario = (await resposta.Content.ReadFromJsonAsync<UsuarioResponse>(ApiFactory.Json))!;
        Assert.Equal(Perfil.PENDENTE, usuario.Perfil);
        Assert.Equal(StatusUsuario.ATIVO, usuario.Status);
        Assert.NotEqual(1, usuario.Id);
    }

    [Fact]
    public async Task Nome_com_caractere_nulo_e_requisicao_invalida()
    {
        var resposta = await Post(new { nome = "An\0a", email = ApiFactory.NovoEmail(), senha = ApiFactory.Senha, perfil = "ALUNO" });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }
}
