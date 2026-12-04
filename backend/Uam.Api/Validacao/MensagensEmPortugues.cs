using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace Uam.Api.Validacao;

/// <summary>Traduz as mensagens automáticas de validação (DataAnnotations, model binding e leitura do JSON).</summary>
public static class MensagensEmPortugues
{
    public static IMvcBuilder AddMensagensEmPortugues(this IMvcBuilder builder) => builder
        .AddMvcOptions(options =>
        {
            options.ModelMetadataDetailsProviders.Add(new AtributosEmPortugues());

            var m = options.ModelBindingMessageProvider;
            m.SetMissingBindRequiredValueAccessor(campo => $"O campo {campo} é obrigatório.");
            m.SetMissingKeyOrValueAccessor(() => "O valor é obrigatório.");
            m.SetMissingRequestBodyRequiredValueAccessor(() => CorpoObrigatorio);
            m.SetValueMustNotBeNullAccessor(_ => "O valor é obrigatório.");
            m.SetAttemptedValueIsInvalidAccessor((valor, campo) => $"O valor '{valor}' não é válido para {campo}.");
            m.SetNonPropertyAttemptedValueIsInvalidAccessor(valor => $"O valor '{valor}' não é válido.");
            m.SetUnknownValueIsInvalidAccessor(campo => $"O valor informado para {campo} não é válido.");
            m.SetNonPropertyUnknownValueIsInvalidAccessor(() => "O valor informado não é válido.");
            m.SetValueIsInvalidAccessor(valor => $"O valor '{valor}' não é válido.");
            m.SetValueMustBeANumberAccessor(campo => $"O campo {campo} deve ser um número.");
            m.SetNonPropertyValueMustBeANumberAccessor(() => "O valor deve ser um número.");
        })
        .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = Responder);

    private const string CorpoObrigatorio = "O corpo da requisição é obrigatório.";

    private static IActionResult Responder(ActionContext context)
    {
        var parametrosDoCorpo = context.ActionDescriptor.Parameters
            .Where(p => p.BindingInfo?.BindingSource == BindingSource.Body)
            .Select(p => p.Name)
            .ToHashSet();
        // Chaves iniciadas por "$" são falhas de leitura do JSON, cujo texto original vem do System.Text.Json.
        var jsonInvalido = context.ModelState.Any(e => e.Key.StartsWith('$') && e.Value!.Errors.Count > 0);

        var erros = new ModelStateDictionary();
        foreach (var (campo, entrada) in context.ModelState)
        {
            foreach (var erro in entrada.Errors)
            {
                if (campo.StartsWith('$'))
                    erros.AddModelError(campo, "Valor inválido ou JSON mal formado.");
                else if (parametrosDoCorpo.Contains(campo))
                {
                    // Com JSON inválido, o "corpo obrigatório" é só consequência do erro acima.
                    if (!jsonInvalido)
                        erros.AddModelError(campo, CorpoObrigatorio);
                }
                else
                    erros.AddModelError(campo, string.IsNullOrEmpty(erro.ErrorMessage) ? "Valor inválido." : erro.ErrorMessage);
            }
        }

        var problema = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>()
            .CreateValidationProblemDetails(context.HttpContext, erros, StatusCodes.Status400BadRequest,
                title: "Um ou mais erros de validação ocorreram.");
        return new BadRequestObjectResult(problema) { ContentTypes = { "application/problem+json" } };
    }

    private sealed class AtributosEmPortugues : IValidationMetadataProvider
    {
        public void CreateValidationMetadata(ValidationMetadataProviderContext context)
        {
            foreach (var atributo in context.ValidationMetadata.ValidatorMetadata.OfType<ValidationAttribute>())
            {
                if (atributo.ErrorMessageResourceName is not null)
                    continue;

                // O EmailAddressAttribute já nasce com ErrorMessage preenchido (em inglês), por isso é sempre traduzido.
                var mensagem = atributo switch
                {
                    RequiredAttribute { ErrorMessage: null } => "O campo {0} é obrigatório.",
                    EmailAddressAttribute => "O campo {0} não é um e-mail válido.",
                    StringLengthAttribute { ErrorMessage: null, MinimumLength: > 0 } => "O campo {0} deve ter entre {2} e {1} caracteres.",
                    StringLengthAttribute { ErrorMessage: null } => "O campo {0} deve ter no máximo {1} caracteres.",
                    RangeAttribute { ErrorMessage: null } => "O campo {0} deve estar entre {1} e {2}.",
                    _ => null, // atributos próprios já trazem a mensagem em português
                };
                if (mensagem is not null)
                    atributo.ErrorMessage = mensagem;
            }
        }
    }
}
