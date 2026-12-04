using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Uam.Api.Auth;
using Uam.Api.Contracts;
using Uam.Api.Domain;

namespace Uam.Tests.Integracao;

/// <summary>RF03: login e JWT.</summary>
public class AutenticacaoTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private Task<HttpResponseMessage> Login(string email, string senha) =>
        api.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, senha });

    private async Task AlterarUsuario(int id, Action<Usuario> alteracao) => await api.NoBanco(async db =>
    {
        alteracao(await db.Usuarios.SingleAsync(u => u.Id == id));
        await db.SaveChangesAsync();
    });

    [Fact]
    public async Task Admin_base_faz_login_e_consulta_me()
    {
        var login = await api.Entrar(ApiFactory.AdminEmail, ApiFactory.AdminSenha);

        var me = await api.ComToken(login.Token).GetFromJsonAsync<UsuarioResponse>("/api/auth/me", ApiFactory.Json);

        Assert.Equal(Perfil.ADMIN, me!.Perfil);
        Assert.Equal(ApiFactory.AdminEmail, me.Email);
        Assert.True(login.ExpiraEm > DateTime.UtcNow.AddHours(7));
    }

    [Fact]
    public async Task Login_ignora_maiusculas_e_espacos_no_email()
    {
        var usuario = await api.Aprovado();

        var resposta = await Login($"  {usuario.Email.ToUpperInvariant()} ", ApiFactory.Senha);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.DoesNotContain("senhaHash", await resposta.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Senha_errada_ou_email_desconhecido_retornam_401_com_mesma_mensagem()
    {
        var usuario = await api.Registrar();

        var errada = await Login(usuario.Email, "outra-senha-123");
        var desconhecido = await Login(ApiFactory.NovoEmail(), ApiFactory.Senha);

        Assert.Equal(HttpStatusCode.Unauthorized, errada.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, desconhecido.StatusCode);
        Assert.Contains("E-mail ou senha", await errada.Content.ReadAsStringAsync());
        Assert.Contains("E-mail ou senha", await desconhecido.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Pendente_nao_acessa()
    {
        var resposta = await Login((await api.Registrar()).Email, ApiFactory.Senha);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        Assert.Contains("aguardando", await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Rejeitado_nao_acessa_e_ve_a_justificativa()
    {
        var usuario = await api.Registrar();
        var admin = await api.Admin();
        await admin.PostAsJsonAsync($"/api/solicitacoes/{await api.SolicitacaoDe(usuario.Id)}/rejeitar",
            new { justificativa = "Matricula invalida" });

        var resposta = await Login(usuario.Email, ApiFactory.Senha);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        Assert.Contains("Matricula invalida", await resposta.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(StatusUsuario.INATIVO, HttpStatusCode.Forbidden)]
    [InlineData(StatusUsuario.EXCLUIDO, HttpStatusCode.Unauthorized)]
    public async Task Inativo_ou_excluido_nao_faz_login_e_token_antigo_deixa_de_valer(StatusUsuario status, HttpStatusCode esperado)
    {
        var usuario = await api.Aprovado();
        var cliente = api.ComToken((await api.Entrar(usuario.Email)).Token);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/api/auth/me")).StatusCode);

        await AlterarUsuario(usuario.Id, u => u.Status = status);

        Assert.Equal(esperado, (await Login(usuario.Email, ApiFactory.Senha)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Hash_antigo_e_atualizado_no_login()
    {
        var usuario = await api.Aprovado();
        var antigo = new PasswordHasher<Usuario>(Microsoft.Extensions.Options.Options.Create(
            new PasswordHasherOptions { CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV2 }))
            .HashPassword(null!, ApiFactory.Senha);
        await AlterarUsuario(usuario.Id, u => u.SenhaHash = antigo);

        await api.Entrar(usuario.Email);

        var atual = await api.NoBanco(db => db.Usuarios.Where(u => u.Id == usuario.Id).Select(u => u.SenhaHash).SingleAsync());
        Assert.NotEqual(antigo, atual);
        await api.Entrar(usuario.Email);
    }

    [Theory]
    [InlineData("", "Senha@12345")]
    [InlineData("a@teste.local", "")]
    public async Task Login_exige_email_e_senha(string email, string senha) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await Login(email, senha)).StatusCode);

    private static string Token(string sub, string chave = ApiFactory.JwtKey, string issuer = "uam-reservas",
        string audience = "uam-reservas", int minutos = 60) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            IssuedAt = DateTime.UtcNow.AddHours(-2),
            NotBefore = DateTime.UtcNow.AddHours(-2),
            Expires = DateTime.UtcNow.AddMinutes(minutos),
            Subject = new ClaimsIdentity([new Claim("sub", sub), new Claim("role", "ADMIN")]),
            SigningCredentials = new SigningCredentials(
                new JwtOptions { Key = chave }.SigningKey, SecurityAlgorithms.HmacSha256),
        });

    [Fact]
    public async Task Tokens_invalidos_sao_recusados()
    {
        var id = (await api.Entrar(ApiFactory.AdminEmail, ApiFactory.AdminSenha)).Usuario.Id.ToString();
        // Controle: o token forjado com os parâmetros corretos é aceito.
        Assert.Equal(HttpStatusCode.OK, (await api.ComToken(Token(id)).GetAsync("/api/usuarios")).StatusCode);

        string[] invalidos =
        [
            "lixo",
            Token(id, chave: new string('x', 40)),
            Token(id, issuer: "outro"),
            Token(id, audience: "outro"),
            Token(id, minutos: -30),
            Token("999999"),
            Token("abc"),
        ];

        foreach (var token in invalidos)
            Assert.Equal(HttpStatusCode.Unauthorized, (await api.ComToken(token).GetAsync("/api/usuarios")).StatusCode);
    }

    [Fact]
    public async Task Perfil_informado_no_token_e_ignorado()
    {
        var aluno = await api.Aprovado();

        var resposta = await api.ComToken(Token(aluno.Id.ToString())).GetAsync("/api/usuarios");

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }
}
