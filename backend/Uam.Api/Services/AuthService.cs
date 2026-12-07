using Microsoft.AspNetCore.Identity;
using Uam.Api.Auth;
using Uam.Api.Contracts;
using Uam.Api.Domain;
using Uam.Api.Repositories;
using Uam.Api.Domain.Repository;
using Uam.Api.Domain.Service;

namespace Uam.Api.Services;

public sealed class AuthService(
    IUsuarioRepository usuarios, IPedidoSenhaRepository pedidos, IUnidadeDeTrabalho unidade, IPasswordHasher<Usuario> hasher, TokenService tokens) : IAuthService
{
    /// <summary>RF01: cadastro público. A conta nasce PENDENTE, com uma solicitação de perfil.</summary>
    public async Task<Resultado<UsuarioResponse>> RegistrarAsync(RegistroRequest request)
    {
        if (request.Perfil is not (Perfil.ALUNO or Perfil.PROFESSOR))
            return Erro.Invalido("O perfil desejado deve ser ALUNO ou PROFESSOR.");

        var email = Usuario.NormalizarEmail(request.Email);
        if (await usuarios.ExisteEmailAsync(email))
            return EmailEmUso;

        var agora = DateTime.UtcNow;
        var usuario = new Usuario { Nome = request.Nome.Trim(), Email = email, CriadoEm = agora, AtualizadoEm = agora };
        usuario.SenhaHash = hasher.HashPassword(usuario, request.Senha);
        usuario.Solicitacoes.Add(new SolicitacaoPerfil { PerfilSolicitado = request.Perfil.Value, SolicitadoEm = agora });
        usuarios.Adicionar(usuario);

        if (await unidade.SalvarAsync(FalhaGravacao.EmailDuplicado) == FalhaGravacao.EmailDuplicado)
            return EmailEmUso;

        return UsuarioResponse.De(usuario);
    }

    /// <summary>RF03: login. A situação da conta só é revelada a quem informa a senha correta.</summary>
    public async Task<Resultado<LoginResponse>> LoginAsync(LoginRequest request)
    {
        var email = Usuario.NormalizarEmail(request.Email);
        var usuario = await usuarios.ObterPorEmailComSolicitacoesAsync(email);
        var resultado = usuario is null
            ? PasswordVerificationResult.Failed
            : hasher.VerifyHashedPassword(usuario, usuario.SenhaHash, request.Senha);

        if (usuario is null || resultado == PasswordVerificationResult.Failed || usuario.Status == StatusUsuario.EXCLUIDO)
            return new Erro(TipoErro.NaoAutenticado, "E-mail ou senha inválidos.");

        if (!usuario.PodeAcessar)
            return Erro.Proibido(MotivoSemAcesso(usuario));

        if (resultado == PasswordVerificationResult.SuccessRehashNeeded)
        {
            usuario.SenhaHash = hasher.HashPassword(usuario, request.Senha);
            await unidade.SalvarAsync();
        }

        var (token, expiraEm) = tokens.Gerar(usuario);
        return new LoginResponse(token, expiraEm, UsuarioResponse.De(usuario));
    }

    public async Task<UsuarioResponse> ObterAtualAsync(int id) =>
        UsuarioResponse.De(await usuarios.ObterAtualSemRastreioAsync(id));

    /// <summary>
    /// RF26: registra o pedido só para conta com acesso. Não devolve nada: a resposta é a mesma em qualquer caso,
    /// para não revelar quais e-mails existem.
    /// </summary>
    public async Task PedirNovaSenhaAsync(RecuperarSenhaRequest request)
    {
        var usuario = await usuarios.ObterPorEmailComSolicitacoesAsync(Usuario.NormalizarEmail(request.Email));
        if (usuario is null || !usuario.PodeAcessar || await pedidos.ExistePendenteAsync(usuario.Id))
            return;

        pedidos.Adicionar(new PedidoRecuperacaoSenha { UsuarioId = usuario.Id, SolicitadoEm = DateTime.UtcNow });
        // Dois pedidos simultâneos: o índice único parcial mantém só um.
        await unidade.SalvarAsync(FalhaGravacao.PedidoSenhaDuplicado);
    }

    private static string MotivoSemAcesso(Usuario usuario)
    {
        if (usuario.Status == StatusUsuario.INATIVO)
            return "Conta inativa. Procure o administrador.";

        var ultima = usuario.Solicitacoes.OrderByDescending(s => s.SolicitadoEm).FirstOrDefault();
        if (ultima?.Status != StatusSolicitacao.REJEITADA)
            return "Cadastro aguardando aprovação do administrador.";

        return string.IsNullOrWhiteSpace(ultima.Justificativa)
            ? "Cadastro rejeitado pelo administrador."
            : $"Cadastro rejeitado pelo administrador. Justificativa: {ultima.Justificativa}";
    }

    private static readonly Erro EmailEmUso = Erro.Conflito("E-mail já cadastrado.");
}
