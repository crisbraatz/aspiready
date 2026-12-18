# Source

- **Origin**:
  - https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions
  - https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/identifier-names
  - https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/
  - https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/configuration-options
  - https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/overview
  - https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/responses
  - https://github.com/dotnet/aspnetcore (commit 1882df3d4c3d632e12b07a1306ae21c6bf5f6bf8)
  - https://github.com/dotnet/aspire (commit 5fb16e78efb79d9ec5e45d488ced0453bbf6c28d)
- **Owner**: Microsoft
- **License of generated text**: MIT (generated for this project). The `.editorconfig` template comes from the .NET SDK (`dotnet new editorconfig`, MIT).
- **Documentation version**: .NET 10 (SDK 10.0.405, runtime 10.0.16)
- **Date**: 2026-12-18
- **Generated**: true
- **generatedFrom**:
  - https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions
  - https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/identifier-names
  - https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/
  - https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/configuration-options
  - https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/overview
  - https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props
  - https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/responses
  - https://github.com/dotnet/aspnetcore/tree/1882df3d4c3d632e12b07a1306ae21c6bf5f6bf8/src/Http/Http.Results
  - https://github.com/dotnet/aspire/tree/5fb16e78efb79d9ec5e45d488ced0453bbf6c28d/src/Aspire.Hosting.Redis

## Notes

- **SDK template version**: `formatter/.editorconfig` (template part, up to the banner `# ==== Project policy (aspiready) ====`) was generated with
  .NET SDK 11.0.100 because the .NET 10 SDK was not installed yet. During scaffold, regenerate it with the .NET 10 SDK
  (`dotnet new editorconfig` in an empty folder) and diff it against the template part; resolve differences with the user.
- **Template quirk**: `dotnet_naming_symbols.type_parameters.applicable_kinds = namespace` in the template looks wrong (it should be `type_parameter`),
  so the `T` prefix rule may not match type parameters. Kept verbatim; check again in the regenerated template.
- **Policy block**: only raises severities to `error`, adds `charset`/`trim_trailing_whitespace`, and marks generated code. It changes no preference.
- **Meziantou.Analyzer** 3.0.357 verified on NuGet / GitHub (2026-12-18; patch analyzer and code-fix refinements over 3.0.343).
