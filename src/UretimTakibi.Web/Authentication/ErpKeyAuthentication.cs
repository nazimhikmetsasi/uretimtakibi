using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using UretimTakibi.Application;

namespace UretimTakibi.Web.Authentication;

public sealed class ErpKeyAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, IConfiguration configuration) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "ErpInbound";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var configured = configuration["Erp:InboundKey"];
        if (!ErpApiKey.IsConfigured(configured)
            || !Request.Headers.TryGetValue(ErpApiKey.HeaderName, out var values) || values.Count != 1 || values[0] is not { } supplied)
            return Task.FromResult(AuthenticateResult.NoResult());

        if (!ErpApiKey.Matches(configured!, supplied))
            return Task.FromResult(AuthenticateResult.Fail("Invalid ERP key."));

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "erp-simulator")], SchemeName);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}
