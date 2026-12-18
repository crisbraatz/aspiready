#:property TargetFramework=net10.0
#:property RestorePackagesWithLockFile=false
#:property NoWarn=$(NoWarn);MA0047;MA0048;CA1303

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

return RenameRunner.Run(args);

internal sealed record ProductVariants(
    string Display,
    string Lower,
    string Upper,
    string Title,
    string SnakeCase,
    string KebabCase,
    string PascalCase);

internal static partial class RenameRunner
{
    private const string UpstreamRepository = "crisbraatz/aspiready-b2b";
    private const string ReadmeStartMarker = "<!-- rename-script:start -->";
    private const string ReadmeEndMarker = "<!-- rename-script:end -->";
    private const string CiStartMarker = "  # rename-check:start";
    private const string CiEndMarker = "  # rename-check:end";

    private static readonly Encoding Utf8WithoutBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private static readonly HashSet<string> SkippedDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git",
        ".github-tmp",
        "node_modules",
        "bin",
        "obj",
        "dist",
        ".angular",
        ".brand",
        "TestResults",
        ".vs",
        ".idea",
        ".tailor",
        "playwright-report",
        "blob-report",
        "test-results",
    };

    private static readonly HashSet<string> BinaryExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png",
        ".jpg",
        ".jpeg",
        ".webp",
        ".gif",
        ".ico",
        ".woff",
        ".woff2",
        ".ttf",
        ".eot",
        ".pdf",
        ".zip",
        ".gz",
        ".tar",
        ".dll",
        ".exe",
        ".pdb",
        ".nupkg",
        ".snk",
        ".pfx",
        ".crt",
        ".cer",
    };

    private static readonly HashSet<string> ProtectedRelativePaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "rename.cs",
        "scripts/verify-rename.mjs",
        "product.json",
        "LICENSE",
        "CHANGELOG.md",
        "SECURITY.md",
        "CONTRIBUTING.md",
        "SUPPORT.md",
        "ACCESSIBILITY.md",
        "CODE_OF_CONDUCT.md",
        "AGENTS.md",
        "CLAUDE.md",
        "docs/repository.md",
        "docs/upgrading.md",
        "src/web/package-lock.json",
        "src/web/src/app/core/brand/product-name.generated.ts",
    };

    public static int Run(string[] arguments)
    {
        if (arguments.Length != 1 || string.Equals(arguments[0], "--help", StringComparison.Ordinal) || string.Equals(arguments[0], "-h", StringComparison.Ordinal))
        {
            Console.Error.WriteLine("Usage: dotnet run rename.cs \"<New Product Name>\"");
            Console.Error.WriteLine("Example: dotnet run rename.cs \"Acme Portal\"");
            return 1;
        }

        string repositoryRoot = Environment.CurrentDirectory;

        try
        {
            ValidateRepositoryRoot(repositoryRoot);
            ProductVariants source = ReadCurrentIdentity(repositoryRoot);
            ProductVariants target = ParseProductName(arguments[0]);

            if (string.Equals(source.KebabCase, target.KebabCase, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"The new product name '{target.Display}' maps to the same identifier '{source.KebabCase}' as the current product name.");
            }

            Console.WriteLine($"Renaming '{source.Display}' ({source.PascalCase} / {source.KebabCase}) to '{target.Display}' ({target.PascalCase} / {target.KebabCase})...");

            RenameSolutionAndProjectLayout(repositoryRoot, source, target);
            WriteProductJson(repositoryRoot, target);
            RewriteBrandSvgs(repositoryRoot, source, target);
            RewriteTextFiles(repositoryRoot, source, target);
            RunSyncRestoreAndVerification(repositoryRoot, target);
            PerformSelfCleanup(repositoryRoot);

            Console.WriteLine($"Renamed repository to '{target.Display}' and verified formatting, build, and fast tests.");
            Console.WriteLine("Removed rename.cs, its README section, and its CI check.");
            return 0;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException or JsonException or Win32Exception)
        {
            Console.Error.WriteLine();
            Console.Error.WriteLine($"Rename failed: {exception.Message}");
            Console.Error.WriteLine("rename.cs, its README section, and its CI check were preserved so you can inspect the error and retry.");
            return 1;
        }
    }

    private static void ValidateRepositoryRoot(string repositoryRoot)
    {
        string productJsonPath = Path.Combine(repositoryRoot, "product.json");
        string webPackagePath = Path.Combine(repositoryRoot, "src", "web", "package.json");
        string scriptPath = Path.Combine(repositoryRoot, "rename.cs");

        if (!File.Exists(productJsonPath) || !File.Exists(webPackagePath) || !File.Exists(scriptPath))
        {
            throw new InvalidOperationException("Run this script from the repository root containing product.json, src/web/package.json, and rename.cs.");
        }
    }

    private static ProductVariants ReadCurrentIdentity(string repositoryRoot)
    {
        string productJsonPath = Path.Combine(repositoryRoot, "product.json");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(productJsonPath, Encoding.UTF8));

        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty("name", out JsonElement nameElement)
            || nameElement.ValueKind != JsonValueKind.String)
        {
            throw new InvalidOperationException("product.json must contain a string 'name' property.");
        }

        ProductVariants current = ParseProductName(nameElement.GetString() ?? string.Empty);
        string solutionPath = Path.Combine(repositoryRoot, $"{current.PascalCase}.slnx");

        if (!File.Exists(solutionPath))
        {
            throw new InvalidOperationException($"Expected solution file '{current.PascalCase}.slnx' at repository root.");
        }

        return current;
    }

    private static ProductVariants ParseProductName(string rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
        {
            throw new ArgumentException("Product name cannot be empty.", nameof(rawName));
        }

        foreach (char character in rawName)
        {
            if (character != ' ' && character != '-' && character != '_' && !char.IsAsciiLetterOrDigit(character))
            {
                throw new ArgumentException($"Product name contains unsupported character '{character}'. Use ASCII letters, digits, spaces, hyphens, or underscores.", nameof(rawName));
            }
        }

        string display = CollapseSpacesPattern().Replace(rawName.Trim(), " ");
        List<string> words = ExtractWords(display);

        if (words.Count == 0 || !char.IsAsciiLetter(display[0]))
        {
            throw new ArgumentException("Product name must begin with an ASCII letter.", nameof(rawName));
        }

        string lower = ToAsciiLower(display);
        string upper = display.ToUpperInvariant();
        string title = string.Join(' ', words.Select(CapitalizeWord));
        string snakeCase = string.Join('_', words.Select(ToAsciiLower));
        string kebabCase = string.Join('-', words.Select(ToAsciiLower));
        string pascalCase = string.Concat(words.Select(CapitalizeWord));

        return new ProductVariants(display, lower, upper, title, snakeCase, kebabCase, pascalCase);
    }

    private static List<string> ExtractWords(string display)
    {
        List<string> words = [];

        foreach (string segment in SeparatorPattern().Split(display))
        {
            if (segment.Length == 0)
            {
                continue;
            }

            foreach (string part in WordBoundaryPattern().Split(segment))
            {
                if (part.Length > 0)
                {
                    words.Add(part);
                }
            }
        }

        return words;
    }

    private static string CapitalizeWord(string word)
    {
        if (word.Length == 1)
        {
            return word.ToUpperInvariant();
        }

        return string.Concat(
            char.ToUpperInvariant(word[0]).ToString(CultureInfo.InvariantCulture),
            ToAsciiLower(word[1..]));
    }

    private static string ToAsciiLower(string value)
    {
        return string.Create(value.Length, value, static (span, input) =>
        {
            for (int index = 0; index < input.Length; index++)
            {
                span[index] = char.ToLowerInvariant(input[index]);
            }
        });
    }

    private static void RenameSolutionAndProjectLayout(string repositoryRoot, ProductVariants source, ProductVariants target)
    {
        string oldOpenApiPath = Path.Combine(repositoryRoot, "src", $"{source.PascalCase}.Api", "openapi", $"{source.PascalCase}.Api.json");
        if (File.Exists(oldOpenApiPath))
        {
            File.Delete(oldOpenApiPath);
        }

        RenameBrandFiles(repositoryRoot, source, target);
        RenameBackupScript(repositoryRoot, source, target);

        string oldSolutionPath = Path.Combine(repositoryRoot, $"{source.PascalCase}.slnx");
        string newSolutionPath = Path.Combine(repositoryRoot, $"{target.PascalCase}.slnx");
        MovePath(oldSolutionPath, newSolutionPath);

        RenameProjectsInParent(Path.Combine(repositoryRoot, "src"), source, target);
        RenameProjectsInParent(Path.Combine(repositoryRoot, "tests"), source, target);
    }

    private static void RenameBrandFiles(string repositoryRoot, ProductVariants source, ProductVariants target)
    {
        string brandDirectory = Path.Combine(repositoryRoot, "brand");
        if (!Directory.Exists(brandDirectory))
        {
            return;
        }

        string prefix = $"{source.KebabCase}-";
        string exactPng = $"{source.KebabCase}.png";

        foreach (string filePath in Directory.GetFiles(brandDirectory))
        {
            string fileName = Path.GetFileName(filePath);
            string? targetFileName = null;

            if (fileName.StartsWith(prefix, StringComparison.Ordinal))
            {
                targetFileName = string.Concat(target.KebabCase, "-", fileName[prefix.Length..]);
            }
            else if (string.Equals(fileName, exactPng, StringComparison.Ordinal))
            {
                targetFileName = $"{target.KebabCase}.png";
            }

            if (targetFileName is not null)
            {
                MovePath(filePath, Path.Combine(brandDirectory, targetFileName));
            }
        }
    }

    private static void RenameBackupScript(string repositoryRoot, ProductVariants source, ProductVariants target)
    {
        string oldScript = Path.Combine(repositoryRoot, "src", "backup", "scripts", $"{source.KebabCase}-backup");
        string newScript = Path.Combine(repositoryRoot, "src", "backup", "scripts", $"{target.KebabCase}-backup");

        if (File.Exists(oldScript))
        {
            MovePath(oldScript, newScript);
        }
    }

    private static void RenameProjectsInParent(string parentDirectory, ProductVariants source, ProductVariants target)
    {
        if (!Directory.Exists(parentDirectory))
        {
            return;
        }

        string prefix = $"{source.PascalCase}.";

        foreach (string directoryPath in Directory.GetDirectories(parentDirectory))
        {
            string directoryName = Path.GetFileName(directoryPath);
            if (!directoryName.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            DeleteDirectoryIfExists(Path.Combine(directoryPath, "bin"));
            DeleteDirectoryIfExists(Path.Combine(directoryPath, "obj"));

            foreach (string projectFile in Directory.GetFiles(directoryPath, "*.csproj"))
            {
                string fileName = Path.GetFileName(projectFile);
                if (fileName.StartsWith(prefix, StringComparison.Ordinal))
                {
                    string targetFile = Path.Combine(directoryPath, string.Concat(target.PascalCase, ".", fileName[prefix.Length..]));
                    MovePath(projectFile, targetFile);
                }
            }

            string targetDirectory = Path.Combine(parentDirectory, string.Concat(target.PascalCase, ".", directoryName[prefix.Length..]));
            MoveDirectory(directoryPath, targetDirectory);
        }
    }

    private static void WriteProductJson(string repositoryRoot, ProductVariants target)
    {
        string productJsonPath = Path.Combine(repositoryRoot, "product.json");
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("name", target.Display);
            writer.WriteEndObject();
        }

        string json = Encoding.UTF8.GetString(buffer.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";
        File.WriteAllText(productJsonPath, json, Utf8WithoutBom);
    }

    private static void RewriteBrandSvgs(string repositoryRoot, ProductVariants source, ProductVariants target)
    {
        string brandDirectory = Path.Combine(repositoryRoot, "brand");
        if (!Directory.Exists(brandDirectory))
        {
            return;
        }

        List<(string Search, string Replacement)> svgRules =
        [
            (source.Title, target.Display),
            (source.PascalCase, target.Display),
            (source.Display, target.Display),
        ];

        foreach (string svgFile in Directory.GetFiles(brandDirectory, "*.svg"))
        {
            string content = File.ReadAllText(svgFile, Encoding.UTF8);
            string updated = ReplaceInSinglePass(content, svgRules);

            if (!string.Equals(content, updated, StringComparison.Ordinal))
            {
                File.WriteAllText(svgFile, updated, Utf8WithoutBom);
            }
        }
    }

    private static void RewriteTextFiles(string repositoryRoot, ProductVariants source, ProductVariants target)
    {
        foreach (string filePath in EnumerateEligibleFiles(repositoryRoot))
        {
            string relativePath = NormalizeRelativePath(Path.GetRelativePath(repositoryRoot, filePath));
            if (IsProtectedFile(relativePath))
            {
                continue;
            }

            string content = File.ReadAllText(filePath, Encoding.UTF8);
            string updated = RewriteFileContent(relativePath, content, source, target);

            if (!string.Equals(content, updated, StringComparison.Ordinal))
            {
                File.WriteAllText(filePath, updated, Utf8WithoutBom);
            }
        }
    }

    private static IEnumerable<string> EnumerateEligibleFiles(string rootDirectory)
    {
        Stack<string> pending = new();
        pending.Push(rootDirectory);

        while (pending.Count > 0)
        {
            string current = pending.Pop();

            foreach (string subDirectory in Directory.GetDirectories(current))
            {
                string name = Path.GetFileName(subDirectory);
                if (!SkippedDirectories.Contains(name))
                {
                    pending.Push(subDirectory);
                }
            }

            foreach (string filePath in Directory.GetFiles(current))
            {
                string extension = Path.GetExtension(filePath);
                if (!BinaryExtensions.Contains(extension))
                {
                    yield return filePath;
                }
            }
        }
    }

    private static bool IsProtectedFile(string relativePath)
    {
        if (ProtectedRelativePaths.Contains(relativePath))
        {
            return true;
        }

        if (relativePath.StartsWith(".github/ISSUE_TEMPLATE/", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (relativePath.StartsWith("src/web/src/app/api/generated/", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (relativePath.StartsWith("brand/", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return relativePath.EndsWith("/packages.lock.json", StringComparison.OrdinalIgnoreCase)
            || string.Equals(relativePath, "packages.lock.json", StringComparison.OrdinalIgnoreCase);
    }

    private static string RewriteFileContent(string relativePath, string content, ProductVariants source, ProductVariants target)
    {
        List<(string Search, string Replacement)> rules =
        [
            (UpstreamRepository, UpstreamRepository),
        ];

        if (string.Equals(relativePath, "README.md", StringComparison.Ordinal))
        {
            rules.Add(($"alt=\"{source.Title}\"", $"alt=\"{target.Display}\""));
            rules.Add(($"alt=\"{source.Display}\"", $"alt=\"{target.Display}\""));
            rules.Add(($"{source.PascalCase}.", $"{target.PascalCase}."));
            rules.Add((source.Title, target.Display));
        }

        if (relativePath.EndsWith(".AppHost/Program.cs", StringComparison.Ordinal))
        {
            rules.Add(($"\"smtp-from-name\", \"{source.Display}\"", $"\"smtp-from-name\", \"{target.Display}\""));
        }

        if (string.Equals(relativePath, ".github/workflows/deploy-environment.yml", StringComparison.Ordinal))
        {
            rules.Add(($"SMTP_FROM_NAME=\"${{SMTP_FROM_NAME:-{source.Display}}}\"", $"SMTP_FROM_NAME=\"${{SMTP_FROM_NAME:-{target.Display}}}\""));
        }

        if (string.Equals(relativePath, ".github/e2e/write-environment.sh", StringComparison.Ordinal))
        {
            rules.Add(($"SMTP_FROM_NAME='{source.Display}'", $"SMTP_FROM_NAME='{target.Display}'"));
        }

        if (string.Equals(relativePath, ".github/workflows/release.yml", StringComparison.Ordinal))
        {
            rules.Add(($"--title \"{source.Title} $GITHUB_REF_NAME\"", $"--title \"{target.Display} $GITHUB_REF_NAME\""));
        }

        rules.Add(($"${source.SnakeCase}_restore_", $"${target.SnakeCase}_restore_"));
        rules.Add((source.PascalCase, target.PascalCase));
        rules.Add((source.Upper, target.Upper));
        rules.Add((source.KebabCase, target.KebabCase));

        return ReplaceInSinglePass(content, rules);
    }

    private static string ReplaceInSinglePass(string content, IReadOnlyList<(string Search, string Replacement)> rules)
    {
        List<(string Search, string Replacement)> ordered = [];
        HashSet<string> seen = new(StringComparer.Ordinal);

        foreach ((string search, string replacement) in rules.OrderByDescending(rule => rule.Search.Length))
        {
            if (search.Length > 0 && seen.Add(search))
            {
                ordered.Add((search, replacement));
            }
        }

        if (ordered.Count == 0)
        {
            return content;
        }

        Dictionary<string, string> lookup = ordered.ToDictionary(rule => rule.Search, rule => rule.Replacement, StringComparer.Ordinal);
        string pattern = string.Join('|', ordered.Select(rule => Regex.Escape(rule.Search)));
        return Regex.Replace(content, pattern, match => lookup[match.Value], RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));
    }

    private static void RunSyncRestoreAndVerification(string repositoryRoot, ProductVariants target)
    {
        string webDirectory = Path.Combine(repositoryRoot, "src", "web");
        string solutionFile = $"{target.PascalCase}.slnx";
        string apiProject = Path.Combine("src", $"{target.PascalCase}.Api", $"{target.PascalCase}.Api.csproj");

        RunStep("Sync web brand assets", ResolveNpmCommand(), ["run", "brand:sync"], webDirectory);
        RunStep("Restore .NET packages and lockfiles", "dotnet", ["restore", solutionFile, "--force-evaluate"], repositoryRoot);
        RunStep("Build API to regenerate OpenAPI document", "dotnet", ["build", apiProject, "-c", "Release", "--no-restore"], repositoryRoot);
        RunStep("Regenerate Angular API client", ResolveNpmCommand(), ["run", "api:generate"], webDirectory);
        RunStep("Format .NET files", "dotnet", ["format", solutionFile, "--no-restore"], repositoryRoot);
        RunStep("Format web files", ResolveNpxCommand(), ["prettier", "--write", "."], webDirectory);
        RunStep("Verify .NET formatting", "dotnet", ["format", solutionFile, "--verify-no-changes", "--no-restore"], repositoryRoot);
        RunStep("Run fast test tier", "node", ["scripts/test-tiers.mjs", "fast"], repositoryRoot);
    }

    private static void PerformSelfCleanup(string repositoryRoot)
    {
        RemoveDelimitedBlock(
            Path.Combine(repositoryRoot, "README.md"),
            ReadmeStartMarker,
            ReadmeEndMarker);

        string ciPath = Path.Combine(repositoryRoot, ".github", "workflows", "ci.yml");
        RemoveDelimitedBlock(ciPath, CiStartMarker, CiEndMarker);
        RemoveRenameFromCiVerifyNeeds(ciPath);

        string verifyRenameScript = Path.Combine(repositoryRoot, "scripts", "verify-rename.mjs");
        if (File.Exists(verifyRenameScript))
        {
            File.Delete(verifyRenameScript);
        }

        string selfPath = Path.Combine(repositoryRoot, "rename.cs");
        if (File.Exists(selfPath))
        {
            File.Delete(selfPath);
        }
    }

    private static void RemoveDelimitedBlock(string filePath, string startMarker, string endMarker)
    {
        if (!File.Exists(filePath))
        {
            return;
        }

        string content = File.ReadAllText(filePath, Encoding.UTF8);
        int startIndex = content.IndexOf(startMarker, StringComparison.Ordinal);
        if (startIndex < 0)
        {
            return;
        }

        int endIndex = content.IndexOf(endMarker, startIndex, StringComparison.Ordinal);
        if (endIndex < 0)
        {
            throw new InvalidOperationException($"Found '{startMarker}' without matching '{endMarker}' in {filePath}.");
        }

        int afterEnd = endIndex + endMarker.Length;
        while (afterEnd < content.Length && (content[afterEnd] == '\r' || content[afterEnd] == '\n'))
        {
            afterEnd++;
        }

        string before = content[..startIndex];
        string after = content[afterEnd..];
        string combined = CollapseExtraBlankLines(before, after);
        File.WriteAllText(filePath, combined, Utf8WithoutBom);
    }

    private static string CollapseExtraBlankLines(string before, string after)
    {
        if (before.EndsWith("\n\n", StringComparison.Ordinal) && after.StartsWith('\n'))
        {
            return before + after.TrimStart('\n');
        }

        return before + after;
    }

    private static void RemoveRenameFromCiVerifyNeeds(string ciPath)
    {
        if (!File.Exists(ciPath))
        {
            return;
        }

        string content = File.ReadAllText(ciPath, Encoding.UTF8);
        string updated = content.Replace(", rename, ", ", ", StringComparison.Ordinal);

        if (!string.Equals(content, updated, StringComparison.Ordinal))
        {
            File.WriteAllText(ciPath, updated, Utf8WithoutBom);
        }
    }

    private static void RunStep(string label, string command, IReadOnlyList<string> arguments, string workingDirectory)
    {
        Console.WriteLine($"==> {label}...");

        ProcessStartInfo startInfo = new()
        {
            FileName = command,
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        startInfo.Environment["NG_CLI_ANALYTICS"] = "false";

        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = StartStepProcess(label, command, startInfo);

        Task<string> standardOutputTask = process.StandardOutput.ReadToEndAsync();
        Task<string> standardErrorTask = process.StandardError.ReadToEndAsync();
        process.WaitForExit();

        string standardOutput = standardOutputTask.GetAwaiter().GetResult();
        string standardError = standardErrorTask.GetAwaiter().GetResult();

        if (process.ExitCode != 0)
        {
            StringBuilder details = new();
            _ = details.Append(CultureInfo.InvariantCulture, $"Step '{label}' failed (exit code {process.ExitCode}): {command} {string.Join(' ', arguments)}");

            if (!string.IsNullOrWhiteSpace(standardError))
            {
                _ = details.AppendLine().AppendLine(standardError.Trim());
            }

            if (!string.IsNullOrWhiteSpace(standardOutput))
            {
                _ = details.AppendLine().AppendLine(standardOutput.Trim());
            }

            throw new InvalidOperationException(details.ToString());
        }
    }

    private static Process StartStepProcess(string label, string command, ProcessStartInfo startInfo)
    {
        try
        {
            return Process.Start(startInfo)
                ?? throw new InvalidOperationException($"Failed to start '{command}' during step '{label}'.");
        }
        catch (Win32Exception exception)
        {
            throw new InvalidOperationException($"Failed to start '{command}' during step '{label}': {exception.Message}", exception);
        }
    }

    private static string ResolveNpmCommand()
    {
        return OperatingSystem.IsWindows() ? "npm.cmd" : "npm";
    }

    private static string ResolveNpxCommand()
    {
        return OperatingSystem.IsWindows() ? "npx.cmd" : "npx";
    }

    private static void MovePath(string sourcePath, string destinationPath)
    {
        if (string.Equals(sourcePath, destinationPath, StringComparison.Ordinal))
        {
            return;
        }

        if (string.Equals(sourcePath, destinationPath, StringComparison.OrdinalIgnoreCase))
        {
            string temporaryPath = $"{sourcePath}.rename-tmp";
            File.Move(sourcePath, temporaryPath);
            File.Move(temporaryPath, destinationPath);
            return;
        }

        File.Move(sourcePath, destinationPath);
    }

    private static void MoveDirectory(string sourcePath, string destinationPath)
    {
        if (string.Equals(sourcePath, destinationPath, StringComparison.Ordinal))
        {
            return;
        }

        if (string.Equals(sourcePath, destinationPath, StringComparison.OrdinalIgnoreCase))
        {
            string temporaryPath = $"{sourcePath}.rename-tmp";
            Directory.Move(sourcePath, temporaryPath);
            Directory.Move(temporaryPath, destinationPath);
            return;
        }

        Directory.Move(sourcePath, destinationPath);
    }

    private static void DeleteDirectoryIfExists(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    private static string NormalizeRelativePath(string relativePath)
    {
        return relativePath.Replace('\\', '/');
    }

    [GeneratedRegex(" +", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex CollapseSpacesPattern();

    [GeneratedRegex("[ _-]+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SeparatorPattern();

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WordBoundaryPattern();
}