using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Uam.Api.Contracts;
using Uam.Api.Data;
using Uam.Api.Domain;

namespace Uam.Tests.Integracao;

/// <summary>
/// Sobe a API contra um banco PostgreSQL exclusivo (uam_test_&lt;guid&gt;), criado pelas migrations
/// da própria API e removido ao final. O banco de desenvolvimento nunca é usado.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@teste.local";
    public const string AdminSenha = "SenhaAdmin@123";
    public const string Senha = "Senha@12345";
    public const string JwtKey = "chave-exclusiva-dos-testes-0123456789-abcdef";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _connectionString;

    /// <summary>Relógio da API; por padrão é o real. Ver <see cref="RelogioDeTeste.Fixar"/>.</summary>
    public RelogioDeTeste Tempo { get; } = new();

    public ApiFactory()
    {
        var baseConnection = Environment.GetEnvironmentVariable("UAM_TEST_DB")
            ?? "Host=localhost;Port=5432;Username=uam;Password=uam_dev";
        _connectionString = new NpgsqlConnectionStringBuilder(baseConnection)
        {
            Database = $"uam_test_{Guid.NewGuid():N}",
            Pooling = false,
        }.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", _connectionString);
        builder.UseSetting("Jwt:Key", JwtKey);
        builder.UseSetting("Admin:Email", AdminEmail);
        builder.UseSetting("Admin:Senha", AdminSenha);
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        // Os lembretes são processados à mão nos testes (INotificacaoService.ProcessarLembretesAsync).
        builder.UseSetting("Notificacoes:ProcessadorAtivo", "false");
        builder.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(Tempo));
    }

    public async Task InitializeAsync()
    {
        await NoBanco(db =>
        {
            var banco = db.Database.GetDbConnection().Database;
            if (!banco.StartsWith("uam_test_"))
                throw new InvalidOperationException($"Os testes apontam para o banco errado: {banco}");
            return Task.CompletedTask;
        });
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await NoBanco(db => db.Database.EnsureDeletedAsync());
        await DisposeAsync();
    }

    public async Task NoBanco(Func<AppDbContext, Task> acao)
    {
        using var scope = Services.CreateScope();
        await acao(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public async Task<T> NoBanco<T>(Func<AppDbContext, Task<T>> acao)
    {
        using var scope = Services.CreateScope();
        return await acao(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public static string NovoEmail() => $"u{Guid.NewGuid():N}@teste.local";

    public HttpClient ComToken(string token)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public async Task<LoginResponse> Entrar(string email, string senha = Senha)
    {
        var resposta = await CreateClient().PostAsJsonAsync("/api/auth/login", new { email, senha });
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<LoginResponse>(Json))!;
    }

    public async Task<HttpClient> Admin() => ComToken((await Entrar(AdminEmail, AdminSenha)).Token);

    public async Task<UsuarioResponse> Registrar(string perfil = "ALUNO", string? email = null, string nome = "Pessoa Teste")
    {
        var resposta = await CreateClient().PostAsJsonAsync("/api/auth/registro",
            new { nome, email = email ?? NovoEmail(), senha = Senha, perfil });
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<UsuarioResponse>(Json))!;
    }

    public Task<int> SolicitacaoDe(int usuarioId) =>
        NoBanco(db => db.Solicitacoes.Where(s => s.UsuarioId == usuarioId).Select(s => s.Id).SingleAsync());

    /// <summary>Cadastra e aprova; devolve o usuário já com o perfil concedido.</summary>
    public async Task<UsuarioResponse> Aprovado(string perfil = "ALUNO")
    {
        var usuario = await Registrar(perfil);
        var admin = await Admin();
        var resposta = await admin.PostAsJsonAsync($"/api/solicitacoes/{await SolicitacaoDe(usuario.Id)}/aprovar", new { });
        resposta.EnsureSuccessStatusCode();
        return usuario with { Perfil = Enum.Parse<Perfil>(perfil) };
    }
}

public class RelogioDeTeste : TimeProvider
{
    private DateTimeOffset? _agora;

    /// <summary>Fixa a hora local de São Paulo (UTC-3, sem horário de verão).</summary>
    public void Fixar(DateTime local) => _agora = new DateTimeOffset(local, TimeSpan.FromHours(-3));

    public override DateTimeOffset GetUtcNow() => _agora?.ToUniversalTime() ?? base.GetUtcNow();
}
