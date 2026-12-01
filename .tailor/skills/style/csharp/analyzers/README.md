# Analyzer configuration

`Directory.Build.props` goes to the repository root (applies to every project). The matching
`.editorconfig` is `../formatter/.editorconfig`. The two files work together: the props file turns the
analyzers on and makes warnings fatal, the `.editorconfig` raises every configured style rule to `error`.

## Properties

| Property | Why | Docs |
|---|---|---|
| `TreatWarningsAsErrors=true` | Any remaining warning (CA, compiler, IDE raised to warning) fails the build. Policy: never leave a warning. | https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/compiler-options/errors-warnings#treatwarningsaserrors |
| `AnalysisLevel=latest-all` | Enables every code-quality rule (CA) as a build warning for the latest analyzer set. Compound `<version>-<mode>` value; `AnalysisLevel` wins over `AnalysisMode`, so only one is set. Legacy rules CA1017, CA1045, CA1005, CA1014, CA1060, CA1021 and the code-metrics rules are not included by `All`. | https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props#analysislevel and https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/overview#enable-additional-rules |
| `EnforceCodeStyleInBuild=true` | Code-style (IDE) analysis is off on command-line builds by default. With it, IDE rules configured as warning or error run in `dotnet build` and CI, and `AnalysisLevel` also applies to them. A few rules stay IDE-only for performance. | https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props#enforcecodestyleinbuild |
| `GenerateDocumentationFile=true` | IDE0005 (remove unnecessary using) only runs on build when XML documentation is generated. | https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/ide0005 |
| `NoWarn=CS1591` | Generating the documentation file makes the compiler warn for every public member without an XML comment. This is an application, not a published library, so only non-obvious members are documented; without this exception `TreatWarningsAsErrors` would force empty doc comments (which violate the "no comment that repeats the code" rule). It is the only suppression. | https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/compiler-messages/cs1591 |
| `Nullable=enable` | Nullable reference types in every project. | https://learn.microsoft.com/en-us/dotnet/csharp/nullable-references |
| `ImplicitUsings=enable` | SDK-provided global usings per project type; IDE0005 still removes any redundant explicit using. | https://learn.microsoft.com/en-us/dotnet/core/project-sdk/overview#implicit-using-directives |
| `LangVersion` (not set) | Default is the latest version supported by the target framework. | https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/configure-language-version |
| `Meziantou.Analyzer` 3.0.343 | Extra analyzer (Microsoft lists it among third-party analyzers). `PrivateAssets=all` keeps it from flowing to consumers. With central package management, add `<PackageVersion Include="Meziantou.Analyzer" Version="3.0.343" />` to `Directory.Packages.props`. | https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/overview#third-party-analyzers |

## Severity precedence (why the `.editorconfig` lists each rule by ID)

- Per rule `dotnet_diagnostic.<ID>.severity` beats `dotnet_analyzer_diagnostic.category-<Category>.severity`, which beats `dotnet_analyzer_diagnostic.severity`.
  https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/configuration-options#precedence
- Bulk (category or all) entries only affect rules enabled by default, and are ignored when `AnalysisMode`/`AnalysisLevel` enable all rules.
  https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/configuration-options#scope
- The `:severity` suffix of the template options is respected at build time from .NET 9 on.
  https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/language-rules#option-format
- `dotnet_naming_rule.*.severity` is IDE-only; build enforcement of naming uses `dotnet_diagnostic.IDE1006.severity`.
  https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/naming-rules
- Compiler flags `-warnaserror` / `-nowarn` override every editorconfig severity.
  https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/configuration-files#severity-options

## Known follow-ups for scaffold

- `latest-all` enables stylistic CA rules (for example CA1707, CA2007, CA1062, CA1848). The scaffold must build once, list the
  failures, and ask the user before disabling any rule: such a change edits the `.editorconfig` and needs explicit authorization.
- Regenerate the template with the .NET 10 SDK and diff it (see `../SOURCE.md`).
