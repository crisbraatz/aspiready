using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Aspiready.Core.Common.Branding;

public sealed partial record ProductIdentity(
    string Display,
    string Lower,
    string Upper,
    string Title,
    string SnakeCase,
    string KebabCase,
    string PascalCase)
{
    private const string ResourceName = "ProductIdentity.json";

    public static ProductIdentity Current { get; } = LoadCurrent();

    public static ProductIdentity FromName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (name.Any(character => !IsAllowedCharacter(character)))
        {
            throw new ArgumentException("The product name may contain only ASCII letters, digits, spaces, hyphens, and underscores.", nameof(name));
        }

        string display = SpaceRun().Replace(name.Trim(), " ");
        string[] words = SplitWords(display);

        if (words.Length == 0 || !char.IsAsciiLetter(display[0]))
        {
            throw new ArgumentException("The product name must contain at least one word and begin with an ASCII letter.", nameof(name));
        }

        string[] lowerWords = [.. words.Select(ToAsciiLower)];
        string[] titleWords = [.. words.Select(CapitalizeWord)];

        return new ProductIdentity(
            display,
            ToAsciiLower(display),
            display.ToUpperInvariant(),
            string.Join(' ', titleWords),
            string.Join('_', lowerWords),
            string.Join('-', lowerWords),
            string.Concat(titleWords));
    }

    private static ProductIdentity LoadCurrent()
    {
        Assembly assembly = typeof(ProductIdentity).Assembly;

        using Stream stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded resource '{ResourceName}' was not found.");

        using JsonDocument document = JsonDocument.Parse(stream);

        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty("name", out JsonElement nameProperty)
            || nameProperty.ValueKind != JsonValueKind.String)
        {
            throw new InvalidOperationException($"The embedded resource '{ResourceName}' must define a string 'name' property.");
        }

        string name = nameProperty.GetString()
            ?? throw new InvalidOperationException($"The embedded resource '{ResourceName}' must define a non-null 'name' property.");

        return FromName(name);
    }

    private static bool IsAllowedCharacter(char character)
    {
        return char.IsAsciiLetterOrDigit(character) || character is ' ' or '-' or '_';
    }

    private static string[] SplitWords(string display)
    {
        List<string> words = [];

        foreach (string segment in NonAlphanumericRun().Split(display))
        {
            if (segment.Length == 0)
            {
                continue;
            }

            foreach (string part in WordBoundary().Split(segment))
            {
                if (part.Length > 0)
                {
                    words.Add(part);
                }
            }
        }

        return [.. words];
    }

    private static string ToAsciiLower(string value)
    {
        return string.Create(value.Length, value, static (span, source) =>
        {
            for (int index = 0; index < source.Length; index++)
            {
                span[index] = char.ToLowerInvariant(source[index]);
            }
        });
    }

    private static string CapitalizeWord(string word)
    {
        return string.Create(word.Length, word, static (span, source) =>
        {
            span[0] = char.ToUpperInvariant(source[0]);

            for (int index = 1; index < source.Length; index++)
            {
                span[index] = char.ToLowerInvariant(source[index]);
            }
        });
    }

    [GeneratedRegex(" +", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SpaceRun();

    [GeneratedRegex("[^A-Za-z0-9]+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NonAlphanumericRun();

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WordBoundary();
}