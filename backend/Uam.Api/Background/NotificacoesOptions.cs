namespace Uam.Api.Background;

public class NotificacoesOptions
{
    /// <summary>De quanto em quanto tempo os lembretes vencidos são enviados.</summary>
    public int IntervaloSegundos { get; set; } = 30;
}
