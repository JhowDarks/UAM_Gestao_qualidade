using Uam.Api.Domain;

namespace Uam.Tests;

public class UsuarioTests
{
    [Theory]
    [InlineData(Perfil.ALUNO, StatusUsuario.ATIVO, true)]
    [InlineData(Perfil.PENDENTE, StatusUsuario.ATIVO, false)]
    [InlineData(Perfil.ADMIN, StatusUsuario.INATIVO, false)]
    [InlineData(Perfil.PROFESSOR, StatusUsuario.EXCLUIDO, false)]
    public void PodeAcessar_exige_conta_ativa_e_aprovada(Perfil perfil, StatusUsuario status, bool esperado)
    {
        var usuario = new Usuario { Nome = "Teste", Email = "t@uam.local", Perfil = perfil, Status = status };

        Assert.Equal(esperado, usuario.PodeAcessar);
    }

    [Fact]
    public void NormalizarEmail_remove_espacos_e_maiusculas() =>
        Assert.Equal("ana@uam.local", Usuario.NormalizarEmail("  Ana@UAM.local "));
}
