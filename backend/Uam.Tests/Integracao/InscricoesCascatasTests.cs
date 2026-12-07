using System.Net;
using System.Net.Http.Json;
using Uam.Api.Contracts;

namespace Uam.Tests.Integracao;

/// <summary>Cascatas de cancelamento em paralelo (sem deadlock).</summary>
public class InscricoesCascatasTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory api;

    public InscricoesCascatasTests(ApiFactory api)
    {
        this.api = api;
        api.Tempo.Fixar(new DateTime(2030, 5, 1, 8, 0, 0));
    }

    private async Task<(UsuarioResponse Usuario, HttpClient Cliente)> Pessoa(string perfil)
    {
        var usuario = await api.Aprovado(perfil);
        return (usuario, api.ComToken((await api.Entrar(usuario.Email)).Token));
    }

    [Fact]
    public async Task Cascatas_concorrentes_nao_travam_e_cancelam_todas_as_inscricoes()
    {
        var admin = await api.Admin();
        var sala = await (await admin.PostAsJsonAsync("/api/salas",
            new { nome = $"Sala {Guid.NewGuid():N}", tipoSalaId = 1, capacidade = 30, localizacao = "Bloco A" }))
            .Content.ReadFromJsonAsync<SalaResponse>(ApiFactory.Json);
        var (_, professor) = await Pessoa("PROFESSOR");

        var reservas = new List<ReservaResponse>();
        foreach (var (inicio, fim) in new[] { ("08:00", "09:00"), ("10:00", "11:00"), ("12:00", "13:00") })
        {
            var resposta = await professor.PostAsJsonAsync("/api/reservas", new
            {
                nome = "Atividade", descricao = "Descrição", tipoAtividadeId = 1, salaId = sala!.Id, data = "2030-05-10",
                horaInicio = inicio, horaFim = fim, limiteParticipantes = 20,
            });
            resposta.EnsureSuccessStatusCode();
            reservas.Add((await resposta.Content.ReadFromJsonAsync<ReservaResponse>(ApiFactory.Json))!);
        }

        var alunos = new List<UsuarioResponse>();
        for (var i = 0; i < 8; i++)
        {
            var (aluno, cliente) = await Pessoa("ALUNO");
            alunos.Add(aluno);
            foreach (var r in reservas)
                (await cliente.PostAsync($"/api/reservas/{r.Id}/inscricoes", null)).EnsureSuccessStatusCode();
        }

        var pedidos = new List<Task<HttpResponseMessage>>
        {
            professor.PostAsync($"/api/reservas/{reservas[0].Id}/cancelar", null),
            professor.PostAsync($"/api/reservas/{reservas[1].Id}/cancelar", null),
            admin.PostAsync($"/api/salas/{sala!.Id}/desativar", null),
        };
        pedidos.AddRange(alunos.Take(5).Select(a => admin.PutAsJsonAsync($"/api/usuarios/{a.Id}",
            new { a.Nome, a.Email, perfil = "ALUNO", status = "INATIVO" })));

        var respostas = await Task.WhenAll(pedidos);

        // Um deadlock apareceria como 500; se acontecer, o contrato é 409.
        Assert.All(respostas, r => Assert.True(
            r.IsSuccessStatusCode || r.StatusCode == HttpStatusCode.Conflict, $"{(int)r.StatusCode}"));
        if (respostas.All(r => r.IsSuccessStatusCode))
            foreach (var r in reservas)
            {
                var participantes = await admin.GetFromJsonAsync<ParticipantesResponse>(
                    $"/api/reservas/{r.Id}/participantes", ApiFactory.Json);
                Assert.Equal(0, participantes!.Total);
            }
    }
}
