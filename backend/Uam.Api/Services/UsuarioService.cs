using Microsoft.AspNetCore.Identity;
using Uam.Api.Contracts;
using Uam.Api.Domain;
using Uam.Api.Repositories;
using Uam.Api.Domain.Repository;
using Uam.Api.Domain.Service;

namespace Uam.Api.Services;

/// <summary>RF04: consulta e gerenciamento de usuários.</summary>
public sealed class UsuarioService(
    IUsuarioRepository usuarios, IReservaRepository reservas, IInscricaoRepository inscricoes,
    INotificacaoRepository notificacoes, IPedidoSenhaRepository pedidos, IUnidadeDeTrabalho unidade,
    IPasswordHasher<Usuario> hasher, Relogio relogio) : IUsuarioService
{
    public async Task<List<UsuarioResponse>> ListarAsync(string? busca, Perfil? perfil, StatusUsuario? status) =>
        (await usuarios.ListarAsync(busca, perfil, status)).Select(UsuarioResponse.De).ToList();

    /// <summary>Filtro das reservas disponíveis: só id e nome, para qualquer usuário logado.</summary>
    public async Task<List<ProfessorResumoResponse>> ListarProfessoresAsync() =>
        (await usuarios.ListarProfessoresAtivosAsync()).Select(u => new ProfessorResumoResponse(u.Id, u.Nome)).ToList();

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

        var agora = relogio.AgoraLocal;
        // O professor afetado não recebe aviso (ele é quem perde o perfil ou a conta).
        return new DesativacaoResponse(
            await reservas.ContarFuturasDoProfessorAsync(id, agora),
            await inscricoes.ContarAtivasDeReservasFuturasDoProfessorAsync(id, agora));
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
            return NaoEhMaisAdmin;

        var usuario = await usuarios.ObterRastreadoAsync(id);
        if (usuario is null)
            return NaoEncontrado;
        if (usuario.Status == StatusUsuario.EXCLUIDO)
            return ContaExcluida;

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
        // Serializa com quem se inscreve ou cria reservas como este usuário; vem depois da agenda (ordem das travas).
        await inscricoes.TravarDoUsuarioAsync(id);

        usuario.Nome = request.Nome.Trim();
        usuario.Email = email;
        usuario.Perfil = perfil;
        usuario.Status = status;
        usuario.AtualizadoEm = DateTime.UtcNow;

        if (await unidade.SalvarAsync(FalhaGravacao.EmailDuplicado) == FalhaGravacao.EmailDuplicado)
            return EmailEmUso;
        // Quem não pode mais se inscrever (inativo ou administrador) perde as inscrições futuras.
        var (canceladas, inscricoesCanceladas, _) = await CancelarAtividadesAsync(
            id, deixaDeLecionar, status != StatusUsuario.ATIVO || perfil is not (Perfil.ALUNO or Perfil.PROFESSOR));
        await unidade.SalvarAsync();
        await transacao.CommitAsync();

        return new UsuarioAtualizadoResponse(usuario.Id, usuario.Nome, usuario.Email, usuario.Perfil, usuario.Status,
            usuario.CriadoEm, usuario.AtualizadoEm, canceladas, inscricoesCanceladas);
    }

    public Task<List<PedidoSenhaResponse>> ListarPedidosSenhaAsync() => pedidos.ListarPendentesAsync();

    /// <summary>RF26. Não muda AtualizadoEm: a senha não faz parte do formulário de edição.</summary>
    public async Task<Erro?> DefinirSenhaAsync(int id, string novaSenha, int autorId)
    {
        await using var transacao = await unidade.IniciarTransacaoAsync();
        await usuarios.TravarEdicaoAsync();
        if (!await usuarios.EhAdminAtivoAsync(autorId))
            return NaoEhMaisAdmin;

        var usuario = await usuarios.ObterRastreadoAsync(id);
        if (usuario is null)
            return NaoEncontrado;
        if (usuario.Status == StatusUsuario.EXCLUIDO)
            return ContaExcluida;

        usuario.SenhaHash = hasher.HashPassword(usuario, novaSenha);
        await unidade.SalvarAsync();
        await pedidos.AtenderPendentesAsync(id, autorId, relogio.AgoraUtc);
        await transacao.CommitAsync();
        return null;
    }

    public async Task<Resultado<ExclusaoResponse>> PreverExclusaoAsync(int id)
    {
        var usuario = await usuarios.ObterSemRastreioAsync(id);
        if (usuario is null)
            return NaoEncontrado;
        if (usuario.Status == StatusUsuario.EXCLUIDO)
            return JaExcluida;

        var agora = relogio.AgoraLocal;
        return new ExclusaoResponse(
            await reservas.ContarFuturasDoProfessorAsync(id, agora),
            await inscricoes.ContarAtivasDeReservasFuturasDoProfessorAsync(id, agora),
            await inscricoes.ContarFuturasDoUsuarioAsync(id, agora));
    }

    /// <summary>RF28. Como o autor precisa ser um administrador ativo e não se exclui, sempre resta um.</summary>
    public async Task<Resultado<ExclusaoResponse>> ExcluirAsync(int id, int autorId)
    {
        await using var transacao = await unidade.IniciarTransacaoAsync();
        await usuarios.TravarEdicaoAsync();
        if (!await usuarios.EhAdminAtivoAsync(autorId))
            return NaoEhMaisAdmin;

        var usuario = await usuarios.ObterRastreadoAsync(id);
        if (usuario is null)
            return NaoEncontrado;
        if (usuario.Status == StatusUsuario.EXCLUIDO)
            return JaExcluida;
        if (id == autorId)
            return Erro.Conflito("Você não pode excluir a própria conta.");

        var resposta = await MarcarExcluidoAsync(usuario);
        await transacao.CommitAsync();
        return resposta;
    }

    /// <summary>
    /// RF27: aluno ou professor, confirmando com a senha atual. A senha é conferida (PBKDF2, lento) antes da
    /// transação, para que tentativas erradas não segurem a trava de edição nem enfileirem as demais operações.
    /// </summary>
    public async Task<Resultado<ExclusaoResponse>> ExcluirPropriaContaAsync(int id, string senha)
    {
        var lido = await usuarios.ObterSemRastreioAsync(id);
        if (ImpedimentoDaPropriaExclusao(lido) is { } antes)
            return antes;
        if (!SenhaConfere(lido!, senha))
            return SenhaIncorreta;

        await using var transacao = await unidade.IniciarTransacaoAsync();
        await usuarios.TravarEdicaoAsync();

        // Lido de novo depois da trava: a conta pode ter mudado enquanto o pedido esperava.
        var usuario = await usuarios.ObterRastreadoAsync(id);
        if (ImpedimentoDaPropriaExclusao(usuario) is { } depois)
            return depois;
        if (usuario!.SenhaHash != lido!.SenhaHash && !SenhaConfere(usuario, senha))
            return SenhaIncorreta;

        var resposta = await MarcarExcluidoAsync(usuario);
        await transacao.CommitAsync();
        return resposta;
    }

    private static Erro? ImpedimentoDaPropriaExclusao(Usuario? usuario)
    {
        if (usuario is null)
            return NaoEncontrado;
        if (usuario.Status == StatusUsuario.EXCLUIDO)
            return JaExcluida;
        if (!usuario.PodeAcessar)
            return Erro.Proibido("Sua conta não está mais ativa.");
        return usuario.Perfil == Perfil.ADMIN
            ? Erro.Proibido("Administradores não podem excluir a própria conta. Peça a outro administrador.")
            : null;
    }

    private bool SenhaConfere(Usuario usuario, string senha) =>
        hasher.VerifyHashedPassword(usuario, usuario.SenhaHash, senha) != PasswordVerificationResult.Failed;

    /// <summary>
    /// Exclusão só pela flag (nada é apagado nem anonimizado), com a mesma cascata e a mesma ordem de travas
    /// da inativação. Roda dentro da transação de quem chama, já com a trava de edição.
    /// </summary>
    private async Task<ExclusaoResponse> MarcarExcluidoAsync(Usuario usuario)
    {
        var lecionava = usuario.Perfil == Perfil.PROFESSOR;
        if (lecionava)
            await reservas.TravarAgendaProfessorAsync(usuario.Id);
        await inscricoes.TravarDoUsuarioAsync(usuario.Id);

        usuario.Status = StatusUsuario.EXCLUIDO;
        usuario.ExcluidoEm = usuario.AtualizadoEm = relogio.AgoraUtc;
        await unidade.SalvarAsync();

        var (canceladas, avisados, proprias) = await CancelarAtividadesAsync(usuario.Id, lecionava, perdeInscricoes: true);
        await unidade.SalvarAsync();
        return new ExclusaoResponse(canceladas, avisados, proprias);
    }

    /// <summary>
    /// Cascata da inativação e da exclusão: reservas futuras do professor (com aviso aos inscritos) e inscrições
    /// futuras do próprio usuário (sem aviso). Os avisos ficam pendentes de gravação.
    /// </summary>
    private async Task<(int Reservas, int Avisados, int Proprias)> CancelarAtividadesAsync(
        int id, bool deixaDeLecionar, bool perdeInscricoes)
    {
        var canceladas = 0;
        var avisados = 0;
        var proprias = 0;
        var lembretesARemover = new List<int>();
        if (deixaDeLecionar)
        {
            var agoraUtc = relogio.AgoraUtc;
            canceladas = (await reservas.CancelarFuturasDoProfessorAsync(id, relogio.AgoraLocal, agoraUtc)).Count;
            var dosInscritos = await inscricoes.CancelarAtivasDeReservasCanceladasDoProfessorAsync(id, agoraUtc);
            avisados = dosInscritos.Count;
            lembretesARemover.AddRange(dosInscritos.Select(c => c.InscricaoId));
            foreach (var aviso in Avisos.CancelamentoAosInscritos(dosInscritos, null, agoraUtc))
                notificacoes.Adicionar(aviso);
        }
        if (perdeInscricoes)
        {
            var doUsuario = await inscricoes.CancelarFuturasDoUsuarioAsync(id, relogio.AgoraLocal, relogio.AgoraUtc);
            proprias = doUsuario.Count;
            lembretesARemover.AddRange(doUsuario.Select(c => c.InscricaoId));
        }
        await notificacoes.RemoverLembretesPendentesAsync(lembretesARemover);
        return (canceladas, avisados, proprias);
    }

    // Precisão do timestamp no PostgreSQL.
    private static long Microssegundos(DateTime data) => data.ToUniversalTime().Ticks / TimeSpan.TicksPerMicrosecond;

    private static readonly Erro SenhaIncorreta = Erro.Invalido("Senha atual incorreta.");
    private static readonly Erro NaoEncontrado = Erro.NaoEncontrado("Usuário não encontrado.");
    private static readonly Erro EmailEmUso = Erro.Conflito("E-mail já cadastrado.");
    private static readonly Erro NaoEhMaisAdmin = Erro.Proibido("Você não é mais um administrador ativo.");
    private static readonly Erro ContaExcluida = Erro.Conflito("A conta foi excluída e não pode mais ser alterada.");
    private static readonly Erro JaExcluida = Erro.Conflito("Esta conta já foi excluída.");
}
