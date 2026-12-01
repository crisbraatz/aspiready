# Antiforgery for the Angular SPA and Minimal APIs

Markers: **[docs]** stated in pages read; **[compose]** project composition; **[verify]** unconfirmed.

Source: https://learn.microsoft.com/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0
Note: the page is long; only roughly the first 100,000 characters (Minimal APIs, options, JavaScript/SPA, SameSite, HTTP methods) were read. Sections later in the page (for example Razor/MVC specifics, token generation details, troubleshooting) were not read.

## What the docs say about Minimal APIs

- Register `builder.Services.AddAntiforgery()` and call `app.UseAntiforgery()`. [docs]
- The middleware does not short-circuit; endpoint code still runs when validation fails. It sets `IAntiforgeryValidationFeature` on `HttpContext.Features` with `IsValid` and `Error`. [docs]
- Must run after authentication and authorization when added manually, "so form data isn't read for unauthenticated users". [docs]
- Validated only when: the endpoint has `IAntiforgeryMetadata` with `RequiresValidation = true`, the method is POST, PUT or PATCH, and the request matches an endpoint. DELETE and others are not validated automatically; call `IAntiforgery.ValidateRequestAsync(context)` yourself. [docs]
- Minimal API endpoints that accept form data (`[FromForm]`) require a valid token by default and fail before handler code runs (exception in Development, log in Production). [docs]
- `.DisableAntiforgery()` removes protection. Use only for endpoints not callable from a browser with cookies. [docs]
- With `HttpMethodOverrideMiddleware` before the antiforgery middleware, a POST can become DELETE and skip validation. Do not use method override on protected endpoints. [docs]

Consequence for this project: our endpoints take JSON bodies (credential JSON, TOTP codes), not form data. By the rules above they carry no antiforgery metadata, so `UseAntiforgery()` alone does not protect them. Add explicit validation. [compose from docs statements]

## Angular cookie/header pattern [docs]

Angular's built-in XSRF support reads a cookie named `XSRF-TOKEN` and sends its value in the `X-XSRF-TOKEN` header. The docs' pattern:

```csharp
builder.Services.AddAntiforgery(options => options.HeaderName = "X-XSRF-TOKEN");

app.MapGet("/api/antiforgery/token", (IAntiforgery antiforgery, HttpContext context) =>
{
    AntiforgeryTokenSet tokens = antiforgery.GetAndStoreTokens(context);
    context.Response.Cookies.Append(
        "XSRF-TOKEN",
        tokens.RequestToken!,
        new CookieOptions
        {
            HttpOnly = false,                 // JavaScript (Angular) must read it
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/"
        });
    return Results.NoContent();
});
```

Docs' version requires authorization on that endpoint and uses `HttpOnly = false`. Here the endpoint must also be callable anonymously because sign-in endpoints are anonymous and cookie-authenticated; we add `Secure` and `SameSite` to the cookie options [compose]. `AntiforgeryTokenSet` is the return type of `GetAndStoreTokens` (docs sample uses the result without naming the type [verify]).

Facts:
- `GetAndStoreTokens` sets the antiforgery cookie (HttpOnly, separate) and returns the request token; the request token goes into the JS-readable `XSRF-TOKEN` cookie. [docs: pattern; names of the internal antiforgery cookie not read]
- `AntiforgeryOptions`: `Cookie` (a `CookieBuilder`), `FormFieldName`, `HeaderName` (if `null` only form data is read), `SuppressXFrameOptionsHeader`. [docs]
- If the token is present in header and form, only the header is validated. [docs]
- Outside Development set `o.Cookie.SecurePolicy = CookieSecurePolicy.Always`; the antiforgery cookie defaults to `None` policy so mixed endpoints work. [docs]
- Tokens are tied to the authenticated identity; after sign-in and sign-out fetch a new token [known antiforgery behavior; verify in the unread part of the page]. In the SPA: call `/api/antiforgery/token` on app start, after sign-in, and after sign-out.

## Enforcing on JSON endpoints [compose]

An endpoint filter on a route group covering all unsafe methods:

```csharp
public sealed class ValidateAntiforgeryFilter(IAntiforgery antiforgery) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        HttpContext http = context.HttpContext;
        if (!HttpMethods.IsGet(http.Request.Method)
            && !HttpMethods.IsHead(http.Request.Method)
            && !HttpMethods.IsOptions(http.Request.Method))
        {
            try
            {
                await antiforgery.ValidateRequestAsync(http);   // [docs: used in the DELETE sample]
            }
            catch (AntiforgeryValidationException)               // [verify: exception type on failure]
            {
                return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid antiforgery token");
            }
        }
        return await next(context);
    }
}

RouteGroupBuilder api = app.MapGroup("/api").AddEndpointFilter<ValidateAntiforgeryFilter>();
```

- `IAntiforgery.IsRequestValidAsync(HttpContext)` returns a boolean without throwing. [verify: member not in the part of the page read]
- Alternative: mark endpoints with `IAntiforgeryMetadata` (`RequiresValidation = true`) so `UseAntiforgery()` validates them. The metadata attribute type for this is [verify]; prefer the explicit filter.
- Apply to anonymous endpoints too (sign-up, passkey options/assert, TOTP verify, recovery). They are not exempt: login CSRF and forced-passkey attacks exist. Exception: the token endpoint itself (GET).
- Put the filter on the group before the endpoint-specific filters. Order middleware: `UseAuthentication()`, `UseAuthorization()`, `UseAntiforgery()` (if used), rate limiter policy per endpoint.

## Angular side

`provideHttpClient(withXsrfConfiguration({ cookieName: 'XSRF-TOKEN', headerName: 'X-XSRF-TOKEN' }))` (defaults already match). Angular adds the header to mutating requests to relative URLs. Raw `fetch` calls used for WebAuthn options and credentials must add the header manually: read `document.cookie`, send `X-XSRF-TOKEN` (the 10.0 docs samples pass a `headers` argument to `fetch` for this). [docs for the cookie/header pattern; Angular behavior is Angular documentation, not read here]

## Other defenses [docs]

- `SameSite=Strict` on the auth cookie, `Lax` at minimum; combine with antiforgery.
- Do not use `GET` for state changes: `SameSite=Lax` cookies are sent on top-level GET navigations.
- Serve the SPA same origin (Caddy), no CORS with credentials needed.
- For bearer-token SPAs the docs note that tokens in local storage avoid CSRF but expose XSS. Not applicable: this project uses cookies.

## Uncertainties

- [verify] `AntiforgeryValidationException` and `IsRequestValidAsync` names.
- [verify] Antiforgery token binding to the identity and refresh behavior after sign-in.
- [verify] How `UseAntiforgery` interacts with endpoint filters in 10.0 for JSON bodies (this skill avoids relying on it).
