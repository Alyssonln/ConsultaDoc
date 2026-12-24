using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace ConsultaDoc.Api.Security;

public sealed class AdminKeyOptions : AuthenticationSchemeOptions
{
    /// <summary>Vem sempre de segredos. Sem ela, nenhuma chave é aceita.</summary>
    public string? Key { get; set; }
}

/// <summary>Quem envia a chave certa em <c>X-Admin-Key</c> é o Administrador; os demais são Visitantes.</summary>
public sealed class AdminKeyAuthentication(
    IOptionsMonitor<AdminKeyOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AdminKeyOptions>(options, logger, encoder)
{
    public const string SchemeName = "AdminKey";
    public const string HeaderName = "X-Admin-Key";
    public const string ConfigurationKey = "Administrador:Chave";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var sent))
            return Task.FromResult(AuthenticateResult.NoResult());

        if (string.IsNullOrWhiteSpace(Options.Key) || !SameKey(sent.ToString(), Options.Key))
            return Task.FromResult(AuthenticateResult.Fail("Chave de administrador inválida."));

        var administrator = new ClaimsPrincipal(new ClaimsIdentity(SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(administrator, SchemeName)));
    }

    // Tempo constante. Comparar os hashes também não revela o tamanho da chave.
    private static bool SameKey(string sent, string expected) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(sent)),
            SHA256.HashData(Encoding.UTF8.GetBytes(expected)));
}
