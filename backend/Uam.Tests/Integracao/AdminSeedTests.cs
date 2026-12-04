using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Uam.Api.Data;
using Uam.Api.Domain;

namespace Uam.Tests.Integracao;

/// <summary>Seed do administrador base. Cada teste usa um banco próprio.</summary>
public class AdminSeedTests : IAsyncLifetime
{
    private readonly ApiFactory _api = new();

    public Task InitializeAsync() => _api.InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_api).DisposeAsync();

    private Task Semear(string email = ApiFactory.AdminEmail, string senha = ApiFactory.AdminSenha) =>
        _api.NoBanco(db => AdminSeeder.SeedAsync(db, new PasswordHasher<Usuario>(),
            new AdminOptions { Email = email, Senha = senha }, NullLogger.Instance));

    private Task<List<Usuario>> Usuarios() => _api.NoBanco(db => db.Usuarios.AsNoTracking().ToListAsync());

    [Fact]
    public async Task Seed_e_idempotente_e_nao_troca_a_senha()
    {
        var antes = Assert.Single(await Usuarios());

        await Semear($"  {ApiFactory.AdminEmail.ToUpperInvariant()} ", "outra-senha-qualquer");

        var depois = Assert.Single(await Usuarios());
        Assert.Equal(antes.SenhaHash, depois.SenhaHash);
        Assert.Equal((Perfil.ADMIN, StatusUsuario.ATIVO), (depois.Perfil, depois.Status));
    }

    [Fact]
    public async Task Seed_nao_promove_conta_existente()
    {
        var usuario = await _api.Registrar();

        await Semear(usuario.Email);

        Assert.Equal(Perfil.PENDENTE, (await Usuarios()).Single(u => u.Id == usuario.Id).Perfil);
    }

    [Theory]
    [InlineData("", "senha-valida")]
    [InlineData("a@teste.local", "")]
    public async Task Seed_exige_email_e_senha(string email, string senha) =>
        await Assert.ThrowsAsync<InvalidOperationException>(() => Semear(email, senha));

    [Fact]
    public async Task Seed_nao_recria_admin_apos_troca_de_email()
    {
        var admin = (await _api.Entrar(ApiFactory.AdminEmail, ApiFactory.AdminSenha)).Usuario;
        var resposta = await (await _api.Admin()).PutAsJsonAsync($"/api/usuarios/{admin.Id}",
            new { nome = admin.Nome, email = "novo@teste.local", perfil = "ADMIN", status = "ATIVO" });
        resposta.EnsureSuccessStatusCode();

        await Semear();

        Assert.Single(await Usuarios());
    }

    [Fact]
    public async Task Seed_recria_admin_quando_nao_ha_admin_ativo()
    {
        await _api.NoBanco(db => db.Usuarios.ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, StatusUsuario.INATIVO)));

        await Semear("outro@teste.local");

        var novo = Assert.Single(await Usuarios(), u => u.Status == StatusUsuario.ATIVO);
        Assert.Equal(("outro@teste.local", Perfil.ADMIN), (novo.Email, novo.Perfil));
    }

    [Fact]
    public async Task Seed_sem_admin_ativo_e_email_em_uso_nao_falha_nem_altera()
    {
        await _api.NoBanco(db => db.Usuarios.ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, StatusUsuario.INATIVO)));

        await Semear();

        Assert.Equal(StatusUsuario.INATIVO, Assert.Single(await Usuarios()).Status);
    }
}
