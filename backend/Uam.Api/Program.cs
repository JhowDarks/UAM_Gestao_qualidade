using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Uam.Api.Auth;
using Uam.Api.Background;
using Uam.Api.Data;
using Uam.Api.Domain;
using Uam.Api.Domain.Repository;
using Uam.Api.Domain.Service;
using Uam.Api.Repositories;
using Uam.Api.Services;
using Uam.Api.Validacao;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddMensagensEmPortugues()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddExceptionHandler<DeadlockExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks().AddCheck<BancoHealthCheck>("banco");

builder.Services.AddDbContext<AppDbContext>((sp, options) =>
    options.UseNpgsql(sp.GetRequiredService<IConfiguration>().GetConnectionString("Default")));

builder.Services.AddOptions<JwtOptions>()
    .BindConfiguration("Jwt")
    .Validate(o => o.Key.Length >= 32, "Configure Jwt__Key com pelo menos 32 caracteres.")
    .ValidateOnStart();
builder.Services.AddOptions<AdminOptions>().BindConfiguration("Admin");

builder.Services.AddScoped<IUnidadeDeTrabalho, UnidadeDeTrabalho>();
builder.Services.AddScoped<IUsuarioRepository, UsuarioRepository>();
builder.Services.AddScoped<ISolicitacaoRepository, SolicitacaoRepository>();
builder.Services.AddScoped<ISalaRepository, SalaRepository>();
builder.Services.AddScoped<IReservaRepository, ReservaRepository>();
builder.Services.AddScoped<IInscricaoRepository, InscricaoRepository>();
builder.Services.AddScoped<INotificacaoRepository, NotificacaoRepository>();
builder.Services.AddScoped<IPedidoSenhaRepository, PedidoSenhaRepository>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUsuarioService, UsuarioService>();
builder.Services.AddScoped<ISolicitacaoService, SolicitacaoService>();
builder.Services.AddScoped<ISalaService, SalaService>();
builder.Services.AddScoped<IReservaService, ReservaService>();
builder.Services.AddScoped<IInscricaoService, InscricaoService>();
builder.Services.AddScoped<INotificacaoService, NotificacaoService>();

builder.Services.AddOptions<NotificacoesOptions>().BindConfiguration("Notificacoes");
if (builder.Configuration.GetValue("Notificacoes:ProcessadorAtivo", true))
    builder.Services.AddHostedService<ProcessadorDeLembretes>();

builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<Relogio>();
builder.Services.AddSingleton<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((options, jwt) =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters.ValidIssuer = jwt.Value.Issuer;
        options.TokenValidationParameters.ValidAudience = jwt.Value.Audience;
        options.TokenValidationParameters.IssuerSigningKey = jwt.Value.SigningKey;
        options.Events = new JwtBearerEvents { OnTokenValidated = UsuarioAtualValidator.ValidarAsync };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var db = services.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await AdminSeeder.SeedAsync(
        db,
        services.GetRequiredService<IPasswordHasher<Usuario>>(),
        services.GetRequiredService<IOptions<AdminOptions>>().Value,
        app.Logger);
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

app.Run();

public partial class Program;
