# FluentValidation

Sources: https://wolverinefx.net/guide/handlers/fluent-validation , /guide/http/validation ,
/guide/http/fluentvalidation (only a pointer to the validation page) , /guide/handlers/error-handling

## Message handlers
- Package `WolverineFx.FluentValidation`. `opts.UseFluentValidation()` applies the middleware and discovers
  validators (`RegistrationBehavior.DiscoverAndRegisterValidators` default; `ExplicitRegistration` to register
  yourself with `AddScoped<IValidator<T>, TValidator>()`, required for AOT).
- Options: `fv.IncludeInternalTypes = true`. Internal validators without dependencies register as Singleton, with
  dependencies as Scoped. Prefer public validators. Do not register validators twice.
- Middleware is skipped for handlers without validators. Validators needing IoC services may use a service
  locator in generated code; prefer an explicit `Validate`/`ValidateAsync` method.
- Failure: throws `FluentValidation.ValidationException` with all failures; the handler never runs.
  Customize with `IFailureAction<T>` (`Throw(T message, IReadOnlyList<ValidationFailure> failures)`) registered via
  `opts.Services.AddSingleton(typeof(IFailureAction<>), typeof(CustomFailureAction<>))`.
- The registration adds an error policy that discards the message on `ValidationException` (no retry, no DLQ).
- With `bus.InvokeAsync`, the Api sees the exception: translate it in an exception handler:
```csharp
app.UseExceptionHandler(...)  // map ValidationException.Errors to Results.ValidationProblem(...)
```
(`Results.ValidationProblem` is ASP.NET Core, not Wolverine.)

## Mapping failures to results
Docs-documented options: (a) exception + ASP.NET Core mapping above; (b) `IFailureAction<T>` to throw your own
exception or result carrier; (c) for Wolverine.HTTP endpoints `WolverineFx.Http.FluentValidation` with
`UseFluentValidationProblemDetailMiddleware()` returns `application/problem+json` 400 (with
`ExtensionDiscovery.ManualOnly` also call `UseFluentValidationProblemDetail()`); (d) a `Validate()` method returning
`ProblemDetails` (`WolverineContinue.NoProblems` to continue) also works in message handlers.
The HTTP FluentValidation package/API names come from /guide/http/validation; the dedicated page was not detailed.
Since the Api uses Minimal APIs (not Wolverine.HTTP endpoints), use (a).
