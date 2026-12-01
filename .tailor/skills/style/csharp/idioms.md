# C# idioms: avoid / prefer

Every pair cites its source. Owner code is pinned to a commit.

Owner code abbreviations:

- **ASPNET** = https://github.com/dotnet/aspnetcore/blob/1882df3d4c3d632e12b07a1306ae21c6bf5f6bf8/
- **ASPIRE** = https://github.com/dotnet/aspire/blob/5fb16e78efb79d9ec5e45d488ced0453bbf6c28d/

Where the owner's repositories differ from the committed `.editorconfig`, the `.editorconfig` wins (it is
the Microsoft SDK template, enforced by the build). Known differences: owner code uses `var` and some
expression-bodied methods; this project does not (rules 1 and 12).

Guide abbreviations:

- **CC** = https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions
- **ID** = https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/identifier-names
- **IDE** = https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/ (rule page appended)

## Language and layout

### 1. Explicit types instead of `var`

```csharp
// Avoid
var total = Convert.ToInt32(input);
var orders = await repository.ListAsync(cancellationToken);
```

```csharp
// Prefer
int total = Convert.ToInt32(input);
IReadOnlyList<Order> orders = await repository.ListAsync(cancellationToken);
```

Why: the template sets `csharp_style_var_*` to `false` (IDE0008 is an error); readers should not need hover to see a type. `var` stays only where the type cannot be written (anonymous types, LINQ projections).
Source: CC "Implicitly typed local variables"; IDE `ide0007-ide0008`; template `formatter/.editorconfig`. Divergence: owner code uses `var` freely, e.g. ASPNET `src/Http/Http.Results/src/Ok.cs`.

### 2. Braces always

```csharp
// Avoid
if (order is null) return TypedResults.NotFound();
```

```csharp
// Prefer
if (order is null)
{
    return TypedResults.NotFound();
}
```

Why: `csharp_prefer_braces = true` (IDE0011); Allman braces, one statement per line.
Source: CC "Style guidelines" and "Layout conventions"; IDE `ide0011`; ASPNET `src/Identity/Core/src/IdentityApiEndpointRouteBuilderExtensions.cs`.

### 3. File-scoped namespaces, usings outside

```csharp
// Avoid
namespace Orders.Api
{
    using System.Text;

    public sealed class OrderService
    {
    }
}
```

```csharp
// Prefer
using System.Text;

namespace Orders.Api;

public sealed class OrderService
{
}
```

Why: `csharp_style_namespace_declarations = file_scoped`, `csharp_using_directive_placement = outside_namespace`; `System` usings first, groups separated by a blank line.
Source: CC "File scoped namespace declarations" and "Place the using directives outside the namespace declaration"; IDE `ide0160-ide0161`, `ide0065`; ASPNET `src/Http/Http.Results/src/Ok.cs`.

### 4. One type per file, file name equals type name

```csharp
// Avoid: OrderService.cs
public sealed class OrderService { }

public sealed class OrderValidator { }
```

```csharp
// Prefer: OrderService.cs holds OrderService; OrderValidator.cs holds OrderValidator
public sealed class OrderService
{
}
```

Why: the file name tells where to look; `dotnet_style_namespace_match_folder` keeps the namespace equal to the folder path (IDE0130). Nested private helpers and `partial` files are the only exceptions.
Source: owner layout, e.g. ASPNET `src/Http/Http.Results/src/` (`Ok.cs`, `NotFoundOfT.cs`, one result type per file); IDE `ide0130`. Not enforced by a style rule.

### 5. Primary constructors for dependency injection

```csharp
// Avoid
public sealed class OrderService
{
    private readonly IOrderRepository _repository;
    private readonly TimeProvider _timeProvider;

    public OrderService(IOrderRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }
}
```

```csharp
// Prefer
public sealed class OrderService(IOrderRepository repository, TimeProvider timeProvider)
{
    public Order Create(string customerName)
    {
        return new Order(customerName, timeProvider.GetUtcNow());
    }
}
```

Why: `csharp_style_prefer_primary_constructors = true` (IDE0290). Class and struct primary-constructor parameters are camelCase; record parameters are PascalCase.
Source: ID "Primary constructor parameters"; IDE `ide0290`; ASPIRE `src/Aspire.Hosting/Health/ResourceHealthCheckService.cs` (primary constructor with `TimeProvider`).

### 6. Guard clauses and early returns

```csharp
// Avoid
public Result Process(Order? order)
{
    if (order is not null)
    {
        if (order.Lines.Count > 0)
        {
            return Submit(order);
        }
    }

    return Result.Empty;
}
```

```csharp
// Prefer
public Result Process(Order? order)
{
    ArgumentNullException.ThrowIfNull(order);

    if (order.Lines.Count == 0)
    {
        return Result.Empty;
    }

    return Submit(order);
}
```

Why: flat code, validation first, `ArgumentNullException.ThrowIfNull` for argument checks (no hand-written throw).
Source: ASPNET `src/Identity/Core/src/IdentityApiEndpointRouteBuilderExtensions.cs` (guards and early `return CreateValidationProblem(...)`); ASPIRE `src/Aspire.Hosting.Redis/RedisBuilderExtensions.cs` (`ArgumentNullException.ThrowIfNull(builder)`).

### 7. Blank lines between logical blocks

```csharp
// Avoid
ArgumentNullException.ThrowIfNull(httpContext);
ILoggerFactory loggerFactory = httpContext.RequestServices.GetRequiredService<ILoggerFactory>();
ILogger logger = loggerFactory.CreateLogger("Orders");
logger.LogInformation("Writing result");
httpContext.Response.StatusCode = StatusCode;
return Task.CompletedTask;
```

```csharp
// Prefer
ArgumentNullException.ThrowIfNull(httpContext);

ILoggerFactory loggerFactory = httpContext.RequestServices.GetRequiredService<ILoggerFactory>();
ILogger logger = loggerFactory.CreateLogger("Orders");

logger.LogInformation("Writing result");
httpContext.Response.StatusCode = StatusCode;

return Task.CompletedTask;
```

Why: guard, setup, action and result are separate blocks; at least one blank line between members.
Source: CC "Layout conventions"; ASPNET `src/Http/Http.Results/src/Ok.cs` (`ExecuteAsync`).

### 8. Member order

```csharp
// Avoid
public sealed class Cache
{
    public void Clear() { }
    private readonly Dictionary<string, int> _items = [];
    public Cache() { }
    public int Count => _items.Count;
    private static readonly TimeSpan s_expiry = TimeSpan.FromMinutes(5);
}
```

```csharp
// Prefer
public sealed class Cache
{
    private static readonly TimeSpan s_expiry = TimeSpan.FromMinutes(5);

    private readonly Dictionary<string, int> _items = [];

    public Cache()
    {
    }

    public int Count => _items.Count;

    public void Clear()
    {
        _items.Clear();
    }
}
```

Order: constants, static fields, instance fields, constructors, properties, methods (public before private within each kind); nested types last. Modifier order follows the template (`public,private,protected,internal,file,const,static,...`, IDE0036).
Source: owner code, ASPIRE `src/Aspire.Hosting/Lifecycle/TerminalHostOrphanCleanupService.cs` (static field, instance fields, constructor, properties, methods); IDE `ide0036`. The member order is not enforced by a style rule: it is checked in the readability review.

### 9. Full names, no abbreviations

```csharp
// Avoid
int cnt = ords.Count;
string custNm = cust.Name;
```

```csharp
// Prefer
int orderCount = orders.Count;
string customerName = customer.Name;
```

Why: clarity over brevity; only widely accepted abbreviations (`Id`, `Url`, `Http`).
Source: ID "Naming conventions".

### 10. Field naming: `_camelCase`, static `s_camelCase`, constants PascalCase

```csharp
// Avoid
private readonly ILogger logger;
private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);
private const int MAX_ITEMS = 10;
```

```csharp
// Prefer
private readonly ILogger _logger;
private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(2);
private const int MaxItems = 10;
```

Why: the template naming rules, enforced through IDE1006 as an error. A `public`/`internal` static readonly field is PascalCase; thread-static fields use `t_` (convention only).
Source: ID "Camel case"; IDE `naming-rules`; ASPIRE `src/Aspire.Hosting/Lifecycle/TerminalHostOrphanCleanupService.cs` (`s_shutdownCleanupTimeout`, `_sync`).

### 11. Interfaces `I`, type parameters `T`, attributes `Attribute`

```csharp
// Avoid
public interface OrderStore { }
public sealed class Mapper<Source, Target> { }
```

```csharp
// Prefer
public interface IOrderStore
{
}

public sealed class Mapper<TSource, TTarget>
{
}
```

Why: naming conventions; descriptive type parameters start with `T`.
Source: ID "Pascal case" and "Type parameter naming guidelines".

### 12. Properties expression-bodied, methods block-bodied

```csharp
// Avoid
public int StatusCode { get { return StatusCodes.Status200OK; } }

public bool IsEmpty() => _items.Count == 0;
```

```csharp
// Prefer
public int StatusCode => StatusCodes.Status200OK;

public bool IsEmpty()
{
    return _items.Count == 0;
}
```

Why: template: `csharp_style_expression_bodied_properties = true`, `..._methods = false`, `..._constructors = false`, `..._lambdas = true` (IDE0025, IDE0022, IDE0021, IDE0053). Owner code mixes both; the template decides.
Source: IDE `ide0022`, `ide0025`; ASPNET `src/Http/Http.Results/src/Ok.cs` (`StatusCode => ...`).

## Types and data

### 13. Sealed by default

```csharp
// Avoid
internal class OrderMapper
{
}
```

```csharp
// Prefer
internal sealed class OrderMapper
{
}
```

Why: types not designed for inheritance are `sealed`; CA1852 reports unsealed internal types and is an error with `AnalysisLevel=latest-all`. Owner code does this for result and service types, not everywhere.
Source: ASPNET `src/Http/Http.Results/src/Ok.cs` (`public sealed class Ok`); ASPIRE `src/Aspire.Hosting/Lifecycle/TerminalHostOrphanCleanupService.cs` (`internal sealed class`); https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/quality-rules/ca1852.

### 14. Records for DTOs and immutable data

```csharp
// Avoid
public class CreateOrderRequest
{
    public string CustomerName { get; set; }
    public int Quantity { get; set; }
}
```

```csharp
// Prefer
public sealed record CreateOrderRequest(string CustomerName, int Quantity);
```

Why: positional records are immutable, have value equality, and their parameters are PascalCase because they become public properties. Use `required` + `init` properties when initialization must be enforced on a class.
Source: ID "Pascal case" (positional records); CC "Constructors and initialization"; https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/record.

### 15. Nullable reference types, honest annotations

```csharp
// Avoid
public string FindName(int id)
{
    return _names.GetValueOrDefault(id)!;
}
```

```csharp
// Prefer
public string? FindName(int id)
{
    return _names.GetValueOrDefault(id);
}
```

Why: `Nullable=enable`; never silence with `!` (IDE0370 flags unnecessary suppressions); use `is null`, `is not null`, `?.` and `??`.
Source: https://learn.microsoft.com/en-us/dotnet/csharp/nullable-references; IDE `ide0041`, `ide0031`, `ide0370`; ASPNET `src/Http/Http.Results/src/NotFoundOfT.cs` (`TValue? Value`).

### 16. Collection expressions

```csharp
// Avoid
List<string> names = new List<string>();
string[] vowels = new string[] { "a", "e", "i", "o", "u" };
```

```csharp
// Prefer
List<string> names = [];
string[] vowels = ["a", "e", "i", "o", "u"];
```

Why: collection expressions initialize all collection types (IDE0028, IDE0300 to IDE0306).
Source: CC "Arrays and collections"; ASPIRE `src/Aspire.Hosting/Lifecycle/TerminalHostOrphanCleanupService.cs` (`= []`).

### 17. Pattern matching and `is` checks

```csharp
// Avoid
Order? order = value as Order;
if (order != null && order.Lines != null)
{
    Submit(order);
}
```

```csharp
// Prefer
if (value is Order { Lines: not null } order)
{
    Submit(order);
}
```

Why: IDE0019, IDE0020, IDE0041, IDE0083, IDE0170; prefer switch expressions over statements that only return or assign (IDE0066).
Source: IDE `ide0019`, `ide0020-ide0038`, `ide0066`; ASPIRE `src/Aspire.Hosting.Redis/RedisBuilderExtensions.cs` (`redis.PasswordParameter is { } password`).

### 18. String interpolation and raw literals

```csharp
// Avoid
string message = "Order " + order.Id + " for " + order.CustomerName + " failed";
string text = string.Format("Order {0} failed", order.Id);
```

```csharp
// Prefer
string message = $"Order {order.Id} for {order.CustomerName} failed";
```

Why: interpolation concatenates short strings; `StringBuilder` for loops; raw string literals instead of escapes or verbatim strings. In log calls use message templates, not interpolation (CA2254 is an error under `latest-all`).
Source: CC "String data".

## Async, time and errors

### 19. `Async` suffix and CancellationToken propagation

```csharp
// Avoid
public async Task<Order> Get(int id)
{
    return await _repository.FindAsync(id);
}
```

```csharp
// Prefer
public async Task<Order?> GetAsync(int id, CancellationToken cancellationToken)
{
    return await repository.FindAsync(id, cancellationToken);
}
```

Why: methods returning awaitables end with `Async`; the token is the last parameter and flows to every awaited call. In Minimal API handlers use the `CancellationToken` parameter bound from `HttpContext.RequestAborted`. CA2016 (forward the token) is an error under `latest-all`.
Source: CC "Language guidelines" (async for I/O); ASPIRE `src/Aspire.Hosting/Lifecycle/TerminalHostOrphanCleanupService.cs` (`SubscribeAsync(..., CancellationToken)`) and `src/Aspire.Hosting/Health/ResourceHealthCheckService.cs` (`ExecuteAsync(CancellationToken stoppingToken)`); https://learn.microsoft.com/en-us/dotnet/standard/asynchronous-programming-patterns/task-based-asynchronous-pattern-tap.

### 20. TimeProvider instead of `DateTime.Now` / `UtcNow`

```csharp
// Avoid
public bool IsExpired(Token token)
{
    return DateTime.UtcNow >= token.ExpiresUtc;
}
```

```csharp
// Prefer
public sealed class TokenValidator(TimeProvider timeProvider)
{
    public bool IsExpired(Token token)
    {
        return timeProvider.GetUtcNow() >= token.ExpiresUtc;
    }
}
```

Why: testable time (`FakeTimeProvider`), one clock per application; register `TimeProvider.System`.
Source: ASPNET `src/Identity/Core/src/IdentityApiEndpointRouteBuilderExtensions.cs` (`timeProvider.GetUtcNow()`); ASPIRE `src/Aspire.Hosting/Health/ResourceHealthCheckService.cs`; https://learn.microsoft.com/en-us/dotnet/standard/datetime/timeprovider-overview.

### 21. Specific exceptions, `throw;`, `using` declarations

```csharp
// Avoid
try
{
    Process(order);
}
catch (Exception ex)
{
    throw ex;
}

Stream stream = File.OpenRead(path);
try
{
    Read(stream);
}
finally
{
    stream.Dispose();
}
```

```csharp
// Prefer
try
{
    Process(order);
}
catch (InvalidOperationException ex)
{
    _logger.LogWarning(ex, "Order {OrderId} could not be processed", order.Id);
    throw;
}

using Stream stream = File.OpenRead(path);
Read(stream);
```

Why: catch only what you can handle, rethrow with `throw;` (CA2200), simple `using` statement (IDE0063).
Source: CC "try-catch and using statements in exception handling"; IDE `ide0063`.

### 22. Inline simple conversions and local helpers

```csharp
// Avoid
int number;
if (int.TryParse(text, out number))
{
    Use(number);
}
```

```csharp
// Prefer
if (int.TryParse(text, out int number))
{
    Use(number);
}
```

Why: inline `out` declarations, `static` local functions and lambdas, `new()` when the type is apparent from the left (IDE0018, IDE0062, IDE0320, IDE0090).
Source: IDE `ide0018`, `ide0062`, `ide0090`; CC "`new` operator".

## ASP.NET Core Minimal APIs

### 23. TypedResults and `Results<T1, T2>` unions

```csharp
// Avoid
app.MapGet("/orders/{id}", async (int id, IOrderRepository repository) =>
{
    Order? order = await repository.FindAsync(id);
    return order is null ? Results.NotFound() : Results.Ok(order);
});
```

```csharp
// Prefer
app.MapGet("/orders/{id}", async Task<Results<Ok<Order>, NotFound>> (
    int id,
    IOrderRepository repository,
    CancellationToken cancellationToken) =>
{
    Order? order = await repository.FindAsync(id, cancellationToken);

    if (order is null)
    {
        return TypedResults.NotFound();
    }

    return TypedResults.Ok(order);
});
```

Why: `TypedResults` is strongly typed and carries OpenAPI metadata automatically (no `Produces` call); several branches need an explicit `Results<T1, T2>` return type, which also gives compile-time checking of the declared responses.
Source: https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/responses (sections "TypedResults versus Results" and "Results&lt;TResult1, TResultN&gt;"); ASPNET `src/Identity/Core/src/IdentityApiEndpointRouteBuilderExtensions.cs` (`Task<Results<Ok, ValidationProblem>>`).

### 24. ProblemDetails for errors

```csharp
// Avoid
return Results.Json(new { error = "Out of stock" }, statusCode: 409);
```

```csharp
// Prefer
return TypedResults.Problem(
    title: "Out of stock",
    detail: $"Product {productId} has no stock left.",
    statusCode: StatusCodes.Status409Conflict);
```

```csharp
// Register once in Program.cs so unhandled exceptions and status codes also produce ProblemDetails
builder.Services.AddProblemDetails();
```

Why: one RFC 9457 error shape for every failure; validation failures use `TypedResults.ValidationProblem`.
Source: https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/responses (ProblemDetails section); ASPNET `src/Identity/Core/src/IdentityApiEndpointRouteBuilderExtensions.cs` (`TypedResults.Problem(..., statusCode: StatusCodes.Status401Unauthorized)`).

### 25. Endpoint groups in extension methods, one file per feature

```csharp
// Avoid: every endpoint inline in Program.cs
app.MapGet("/orders", () => ...);
app.MapPost("/orders", () => ...);
```

```csharp
// Prefer: OrderEndpoints.cs
public static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        RouteGroupBuilder group = endpoints.MapGroup("/orders");

        group.MapGet("/{id}", GetOrderAsync);
        group.MapPost("", CreateOrderAsync);

        return endpoints;
    }
}
```

Why: `Program.cs` stays a composition root (top-level statements, IDE0210); each feature owns its endpoints. Extension classes that only host static methods are `static`.
Source: ASPNET `src/Identity/Core/src/IdentityApiEndpointRouteBuilderExtensions.cs` (`MapIdentityApi`, `MapGroup`); ASPIRE `src/Aspire.Hosting.Redis/RedisBuilderExtensions.cs` (`AddRedis` extension on a builder with `ArgumentNullException.ThrowIfNull`).

## Comments and documentation

### 26. No comments, except API documentation shown in Scalar

```csharp
// Avoid (anywhere: Core, Worker, Tests, Infrastructure, Shared, Api internals)
// Increment the counter
counter++;

// var order = Find(id);

/// <summary>Creates the organization database.</summary>
internal sealed class OrganizationDatabaseProvisioner
```

```csharp
// Prefer: no comments; names, types and small methods carry the meaning.
counter++;

// Prefer: XML documentation only on what appears in the OpenAPI document (Scalar):
// Minimal API endpoint handlers and the request/response contract types and their properties in Api.
/// <summary>Invites a person to the current organization.</summary>
/// <param name="request">The invitation to send.</param>
/// <response code="202">The invitation was accepted for delivery.</response>
```

Why: project rule. Code never contains comments of any kind (why-comments, TODOs, commented-out code,
explanations of classes, properties or methods), in any project, including tests. The only exception is XML
documentation that ASP.NET Core 10 turns into OpenAPI descriptions shown in Scalar. `CS1591` is suppressed
because only those Api members are documented; `GenerateDocumentationFile` stays on so the XML documentation
feeds OpenAPI and IDE0005 runs on build.
Source: project decision (2026-12-01); https://learn.microsoft.com/aspnet/core/fundamentals/openapi/openapi-comments
