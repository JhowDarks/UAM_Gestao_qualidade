using Uam.Api.Contracts;
using Uam.Api.Domain;
using Uam.Api.Repositories;

namespace Uam.Api.Services;

public interface IUsuarioService
{
    Task<List<UsuarioResponse>> ListarAsync(string? busca, Perfil? perfil, StatusUsuario? status);
    Task<Resultado<UsuarioResponse>> ObterAsync(int id);
    Task<Resultado<DesativacaoResponse>> PreverDesativacaoAsync(int id);
    Task<Resultado<UsuarioAtualizadoResponse>> AtualizarAsync(int id, AtualizarUsuarioRequest request, int autorId);
}

/// <summary>RF04: consulta e gerenciamento de usuários.</summary>
public sealed class UsuarioService(
    IUsuarioRepository usuarios, IReservaRepository reservas, IUnidadeDeTrabalho unidade, Relogio relogio) : IUsuarioService
{
    public async Task<List<UsuarioResponse>> ListarAsync(string? busca, Perfil? perfil, StatusUsuario? status) =>
        (await usuarios.ListarAsync(busca, perfil, status)).Select(UsuarioResponse.De).ToList();

    public async Task<Resultado<UsuarioResponse>> ObterAsync(int id)
    {
        var usuario = await usuarios.ObterSemRastreioAsync(id);
        return usuario is null ? NaoEncontrado : UsuarioResponse.De(usuario);
    }

    /// <summary>Para a confirmação antes de inativar ou mudar o perfil de um professor.</summary>
    public async Task<Resultado<DesativacaoResponse>> PreverDesativacaoAsync(int id)
    {
        if (!await usuarios.ExisteAsync(id))
            return NaoEncontrado;

        return new DesativacaoResponse(await reservas.ContarFuturasDoProfessorAsync(id, relogio.AgoraLocal));
    }

    /// <summary>
    /// Inativar ou mudar o perfil de um professor cancela, na mesma transação, as reservas futuras dele
    /// (a em andamento e as passadas permanecem).
    /// </summary>
    public async Task<Resultado<UsuarioAtualizadoResponse>> AtualizarAsync(int id, AtualizarUsuarioRequest request, int autorId)
    {
        // Uma edição por vez (vale entre instâncias; liberada no fim da transação). Tudo é lido depois da trava.
        await using var transacao = await unidade.IniciarTransacaoAsync();
        await usuarios.TravarEdicaoAsync();

        // Quem edita pode ter sido rebaixado ou inativado enquanto esperava. Como ninguém altera o próprio
        // perfil ou status, exigir um autor ainda administrador garante que sempre reste um.
        if (!await usuarios.EhAdminAtivoAsync(autorId))
            return Erro.Proibido("Você não é mais um administrador ativo.");

        var usuario = await usuarios.ObterRastreadoAsync(id);
        if (usuario is null || usuario.Status == StatusUsuario.EXCLUIDO)
            return NaoEncontrado;

        if (request.AtualizadoEm is { } lido && Microssegundos(lido) != Microssegundos(usuario.AtualizadoEm))
            return Erro.Conflito("O usuário foi alterado por outra pessoa. Recarregue os dados e tente novamente.");

        var perfil = request.Perfil!.Value;
        var status = request.Status!.Value;

        if (!Enum.IsDefined(perfil) || status is not (StatusUsuario.ATIVO or StatusUsuario.INATIVO))
            return Erro.Invalido("Perfil ou status inválido.");
        if ((usuario.Perfil == Perfil.PENDENTE) != (perfil == Perfil.PENDENTE))
            return Erro.Invalido("Um cadastro pendente só recebe perfil pela aprovação da solicitação, e um usuário aprovado não volta a pendente.");
        // Impede que o sistema fique sem administrador: ninguém rebaixa ou inativa a si mesmo.
        if (id == autorId && (perfil != usuario.Perfil || status != usuario.Status))
            return Erro.Invalido("Você não pode alterar o próprio perfil ou status.");

        var email = Usuario.NormalizarEmail(request.Email);
        if (await usuarios.ExisteEmailAsync(email, ignorarId: id))
            return EmailEmUso;

        var deixaDeLecionar = usuario.Perfil == Perfil.PROFESSOR && (perfil != usuario.Perfil || status != usuario.Status)
            && (perfil != Perfil.PROFESSOR || status != StatusUsuario.ATIVO);
        // Espera as reservas em gravação e barra as próximas até o commit.
        if (deixaDeLecionar)
            await reservas.TravarAgendaProfessorAsync(id);

        usuario.Nome = request.Nome.Trim();
        usuario.Email = email;
        usuario.Perfil = perfil;
        usuario.Status = status;
        usuario.AtualizadoEm = DateTime.UtcNow;

        var canceladas = 0;
        if (await unidade.SalvarAsync(FalhaGravacao.EmailDuplicado) == FalhaGravacao.EmailDuplicado)
            return EmailEmUso;
        if (deixaDeLecionar)
            canceladas = await reservas.CancelarFuturasDoProfessorAsync(id, relogio.AgoraLocal, relogio.AgoraUtc);
        await transacao.CommitAsync();

        return new UsuarioAtualizadoResponse(usuario.Id, usuario.Nome, usuario.Email, usuario.Perfil, usuario.Status,
            usuario.CriadoEm, usuario.AtualizadoEm, canceladas);
    }

    // Precisão do timestamp no PostgreSQL.
    private static long Microssegundos(DateTime data) => data.ToUniversalTime().Ticks / TimeSpan.TicksPerMicrosecond;

    private static readonly Erro NaoEncontrado = Erro.NaoEncontrado("Usuário não encontrado.");
    private static readonly Erro EmailEmUso = Erro.Conflito("E-mail já cadastrado.");
}
