using System.Globalization;
using System.Text.Json;

namespace TaskbarLed.Core.Updates;

/// <summary>
/// Whether a newer release is out. TaskbarLed only tells the user: it never downloads or installs anything,
/// and the link it opens is <see cref="ReleasesPage"/>, never a URL taken from the response.
/// </summary>
public static class UpdateCheck
{
    /// <summary>GitHub's "latest release" endpoint for this repository (drafts and pre-releases excluded).</summary>
    public static readonly Uri LatestReleaseApi = new("https://api.github.com/repos/llorenzojorge/TaskbarLed/releases/latest");

    /// <summary>Page the user is sent to: the latest release, with its notes and downloads.</summary>
    public static readonly Uri ReleasesPage = new("https://github.com/llorenzojorge/TaskbarLed/releases/latest");

    /// <summary>Time between checks.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    /// <summary>Wait after start before the first check, so starting with Windows stays quick.</summary>
    public static readonly TimeSpan FirstCheckDelay = TimeSpan.FromMinutes(1);

    /// <summary>Largest response read; a release description is a few KB.</summary>
    public const int MaxResponseBytes = 512 * 1024;

    /// <summary>
    /// Reads a release version: <c>1.4.0</c> or <c>v1.4.0</c>, with optional build metadata (<c>1.4.0+abc123</c>).
    /// Pre-release and development versions (<c>0.0.0-dev</c>) are refused, so local builds never nag.
    /// </summary>
    public static bool TryParseVersion(string? text, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var value = text.Trim();
        var plus = value.IndexOf('+', StringComparison.Ordinal);
        if (plus >= 0)
        {
            value = value[..plus];
        }

        if (value.StartsWith('v') || value.StartsWith('V'))
        {
            value = value[1..];
        }

        var parts = value.Split('.');
        if (parts.Length != 3)
        {
            return false;
        }

        var numbers = new int[3];
        for (var i = 0; i < 3; i++)
        {
            if (parts[i].Length is 0 or > 6
                || !parts[i].All(char.IsAsciiDigit)
                || !int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
            {
                return false;
            }
        }

        version = new Version(numbers[0], numbers[1], numbers[2]);
        return true;
    }

    /// <summary>The release version in a GitHub "latest release" response, or null when it is missing or not a release.</summary>
    public static Version? LatestVersion(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || IsTrue(root, "draft")
                || IsTrue(root, "prerelease")
                || !root.TryGetProperty("tag_name", out var tag)
                || tag.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            return TryParseVersion(tag.GetString(), out var version) ? version : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// The version to tell the user about: the latest release when it is newer than <paramref name="currentVersion"/>.
    /// Null when up to date, when the response is unusable, or when this is a development build.
    /// </summary>
    public static Version? NewerRelease(string? currentVersion, string latestReleaseJson)
    {
        if (!TryParseVersion(currentVersion, out var current))
        {
            return null;
        }

        return LatestVersion(latestReleaseJson) is { } latest && latest > current ? latest : null;
    }

    /// <summary>"v1.5.0".</summary>
    public static string Label(Version version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return string.Create(CultureInfo.InvariantCulture, $"v{version.Major}.{version.Minor}.{version.Build}");
    }

    private static bool IsTrue(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
}
