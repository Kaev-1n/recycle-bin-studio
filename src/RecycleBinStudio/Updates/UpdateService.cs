using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace RecycleBinStudio.Updates;

internal sealed record AvailableUpdate(Version Version, Uri Download, string Sha256, long Size);

internal static class UpdateService
{
    private const string Repository = "Kaev-1n/recycle-bin-studio";
    public const string ReleasesPage = "https://github.com/" + Repository + "/releases/latest";

    private static readonly HttpClient Client = new()
    {
        Timeout = TimeSpan.FromSeconds(30),
        DefaultRequestHeaders = { UserAgent = { new("RecycleBinStudio", "1.0") } }
    };

    public static Version CurrentVersion { get; } = typeof(UpdateService).Assembly.GetName().Version!;
    public static string VersionLabel => typeof(UpdateService).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? CurrentVersion.ToString(3);

    public static async Task<AvailableUpdate?> CheckAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Repository}/releases/latest");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await Client.SendAsync(request).ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
        return Parse(json.RootElement, CurrentVersion, RuntimeInformation.ProcessArchitecture);
    }

    internal static AvailableUpdate? Parse(JsonElement release, Version installed, Architecture architecture)
    {
        if (release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean())
            return null;

        string tag = release.GetProperty("tag_name").GetString() ?? "";
        if (!tag.StartsWith('v') || !Version.TryParse(tag[1..], out var version) ||
            version.Build < 0 || version <= new Version(installed.Major, installed.Minor, installed.Build))
            return null;

        string assetName = architecture switch
        {
            Architecture.X64 => "RecycleBinStudio-Portable-win-x64.exe",
            Architecture.Arm64 => "RecycleBinStudio-Portable-win-arm64.exe",
            _ => throw new PlatformNotSupportedException("Архитектура не поддерживается.")
        };
        foreach (var asset in release.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != assetName)
                continue;

            string expected = $"https://github.com/{Repository}/releases/download/{tag}/{assetName}";
            string? digest = asset.GetProperty("digest").GetString();
            long size = asset.GetProperty("size").GetInt64();
            if (asset.GetProperty("browser_download_url").GetString() != expected ||
                digest is null || !digest.StartsWith("sha256:", StringComparison.Ordinal) ||
                digest.Length != 71 || !digest[7..].All(Uri.IsHexDigit) || size <= 0)
                throw new InvalidDataException("У релиза нет проверяемого портативного файла.");

            return new(version, new Uri(expected), digest[7..], size);
        }

        throw new InvalidDataException("В релизе нет портативного файла для этой архитектуры.");
    }

}
