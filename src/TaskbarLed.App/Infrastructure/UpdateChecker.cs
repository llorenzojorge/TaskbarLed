using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using TaskbarLed.Core.Updates;

namespace TaskbarLed.App.Infrastructure;

/// <summary>
/// Asks GitHub, once a day, whether a newer release is out. This is TaskbarLed's only network request: a GET
/// to the public releases API that sends nothing about the user, their sessions or their settings (just a
/// generic <c>TaskbarLed</c> User-Agent, which GitHub requires). It never downloads or installs anything.
/// </summary>
internal sealed class UpdateChecker : IDisposable
{
    private readonly HttpClient _http;
    private readonly AppLog _log;

    public UpdateChecker(AppLog log)
    {
        _log = log;
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = UpdateCheck.MaxResponseBytes };
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("TaskbarLed", CurrentVersion is { } v && UpdateCheck.TryParseVersion(v, out var parsed) ? UpdateCheck.Label(parsed) : "dev"));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
    }

    /// <summary>This build's version (<c>1.4.0+sha</c> for a release, <c>0.0.0-dev+sha</c> for a local build).</summary>
    public static string? CurrentVersion { get; } =
        typeof(UpdateChecker).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

    /// <summary>A development build has no release to compare with and never checks.</summary>
    public static bool IsReleaseBuild => UpdateCheck.TryParseVersion(CurrentVersion, out _);

    /// <summary>The newer release, or null when up to date or when the check failed (logged, never thrown).</summary>
    public async Task<Version?> CheckAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _http.GetAsync(UpdateCheck.LatestReleaseApi, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _log.Info($"Update check: GitHub answered {(int)response.StatusCode}.");
                return null;
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            return UpdateCheck.NewerRelease(CurrentVersion, Encoding.UTF8.GetString(bytes));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            // Offline, proxy, timeout, oversized response: try again tomorrow. No details: they can hold URLs.
            _log.Info($"Update check failed ({ex.GetType().Name}).");
            return null;
        }
    }

    /// <summary>Opens the latest release page in the default browser (a fixed URL, never one from the response).</summary>
    public static void OpenReleasesPage()
    {
        // By full path: a bare name is also searched in the current directory (see CLAUDE.md, Security rules).
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        using var process = Process.Start(new ProcessStartInfo(explorer, UpdateCheck.ReleasesPage.AbsoluteUri) { UseShellExecute = false });
    }

    public void Dispose() => _http.Dispose();
}
