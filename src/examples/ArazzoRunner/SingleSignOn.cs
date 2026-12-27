using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace ArazzoRunner;

/// <summary>
/// A stand-in for a company's single sign-on (Entra ID, Okta, Keycloak): just enough OpenID Connect for Scalar's
/// Authentication section to sign in with. For this example only; don't copy it into an app.
/// </summary>
internal static class SingleSignOn
{
    public const string Path = "/sso";
    public const string ClientId = "scalar-docs";
    private const string SessionCookie = "sso-session";

    private const string SignInPage = """
        <!doctype html><title>Example SSO</title>
        <body style="font-family:sans-serif;max-width:20rem;margin:4rem auto">
        <h1>Example SSO</h1><p>demo / demo</p>
        <form method="post">
        <p><label>User name<br><input name="userName" autofocus></label></p>
        <p><label>Password<br><input name="password" type="password"></label></p>
        <button>Sign in</button></form>
        """;

    private sealed record Grant(string UserName, string Challenge, string RedirectUri);

    /// <param name="app">The app to add the identity provider to.</param>
    /// <param name="issuer">Its own address, on another origin than the page's, as in real life.</param>
    /// <param name="pageUrl">Where Scalar is: the only place the sign-in may return to.</param>
    /// <param name="issueToken">Gives a user an access token the API accepts.</param>
    public static void MapSingleSignOn(this WebApplication app, string issuer, string pageUrl, Func<string, string> issueToken)
    {
        var grants = new ConcurrentDictionary<string, Grant>();
        var sessions = new ConcurrentDictionary<string, string>();
        var sso = app.MapGroup(Path).ExcludeFromDescription();
        // The page calls these two from its own origin.
        var origin = new Uri(pageUrl).GetLeftPart(UriPartial.Authority);

        sso.MapGet("/.well-known/openid-configuration", () => new Dictionary<string, object>
        {
            ["issuer"] = issuer,
            ["authorization_endpoint"] = $"{issuer}/authorize",
            ["token_endpoint"] = $"{issuer}/token",
            ["scopes_supported"] = new[] { "openid" },
            ["grant_types_supported"] = new[] { "authorization_code" },
            ["code_challenge_methods_supported"] = new[] { "S256" },
        }).RequireCors(policy => policy.WithOrigins(origin));

        // Already signed in, there is nothing to ask: that is what makes it single sign-on.
        sso.MapGet("/authorize", (HttpRequest request) =>
            Refuse(request) ?? (request.Cookies[SessionCookie] is { } session && sessions.TryGetValue(session, out var userName)
                ? Return(request, userName)
                : Results.Content(SignInPage, "text/html")));

        sso.MapPost("/authorize", async (HttpRequest request) =>
        {
            var form = await request.ReadFormAsync();
            if (Refuse(request) is { } refusal)
            {
                return refusal;
            }

            if (form["userName"] != "demo" || form["password"] != "demo")
            {
                return Results.Content(SignInPage, "text/html", statusCode: StatusCodes.Status401Unauthorized);
            }

            var session = NewCode();
            sessions[session] = "demo";
            // Browsers keep a Secure cookie from http://localhost too.
            request.HttpContext.Response.Cookies.Append(SessionCookie, session, new CookieOptions { HttpOnly = true, Secure = true, Path = Path, SameSite = SameSiteMode.Lax });
            return Return(request, "demo");
        });

        sso.MapPost("/token", async (HttpRequest request) =>
        {
            var form = await request.ReadFormAsync();
            var verifier = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"].ToString())));
            return grants.TryRemove(form["code"].ToString(), out var grant)
                && grant.Challenge == verifier
                && grant.RedirectUri == form["redirect_uri"]
                && form["client_id"] == ClientId
                    ? Results.Ok(new { access_token = issueToken(grant.UserName), token_type = "Bearer" })
                    : Results.BadRequest(new { error = "invalid_grant" });
        }).RequireCors(policy => policy.WithOrigins(origin));

        IResult? Refuse(HttpRequest request) =>
            request.Query["client_id"] != ClientId ? Results.BadRequest($"Unknown client: use {ClientId}.")
            : !IsPage(request.Query["redirect_uri"]) ? Results.BadRequest("Unknown redirect_uri.")
            : request.Query["code_challenge_method"] != "S256" ? Results.BadRequest("PKCE with S256 is required.")
            : null;

        bool IsPage(string? url) => url is not null && (url == pageUrl || url.StartsWith(pageUrl + "/", StringComparison.Ordinal));

        IResult Return(HttpRequest request, string userName)
        {
            var code = NewCode();
            var redirectUri = request.Query["redirect_uri"].ToString();
            grants[code] = new Grant(userName, request.Query["code_challenge"].ToString(), redirectUri);
            return Results.Redirect(QueryHelpers.AddQueryString(redirectUri, new Dictionary<string, string?>
            {
                ["code"] = code,
                ["state"] = request.Query["state"],
            }));
        }
    }

    private static string NewCode() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
}
