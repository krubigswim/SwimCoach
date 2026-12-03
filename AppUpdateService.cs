using System.Net.Http.Headers;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Storage;

namespace SwimCoach;

/// <summary>
/// Smart update check for the manually distributed Android APK.
/// Network failures are intentionally non-fatal so the app remains usable offline.
/// </summary>
public sealed class AppUpdateService
{
    private const string ManifestUrl =
        "https://raw.githubusercontent.com/krubigswim/SwimCoach/test/autoupdate-e2e/latest-test.json";

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(8)
    };

    private static bool _checkedThisLaunch;

    public static async Task CheckOnLaunchAsync(Page page)
    {
#if ANDROID
        if (_checkedThisLaunch)
            return;

        _checkedThisLaunch = true;

        try
        {
            // Prevent stale GitHub Raw / CDN responses.
            var cacheBuster = Guid.NewGuid().ToString("N");
            var separator = ManifestUrl.Contains('?') ? '&' : '?';
            var requestUrl = $"{ManifestUrl}{separator}_cb={cacheBuster}";

            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                requestUrl);

            request.Headers.CacheControl = new CacheControlHeaderValue
            {
                NoCache = true,
                NoStore = true,
                MustRevalidate = true
            };

            request.Headers.Pragma.ParseAdd("no-cache");

            using var response = await Http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead);

            response.EnsureSuccessStatusCode();

            await using var stream = await response.Content.ReadAsStreamAsync();
            var manifest = await JsonSerializer.DeserializeAsync<UpdateManifest>(
                stream,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (manifest is null ||
                manifest.VersionCode <= 0 ||
                string.IsNullOrWhiteSpace(manifest.ApkUrl) ||
                string.IsNullOrWhiteSpace(manifest.Sha256))
                return;

            if (!int.TryParse(AppInfo.Current.BuildString, out var installedBuild))
                return;

            if (manifest.VersionCode <= installedBuild)
                return;

            var version = string.IsNullOrWhiteSpace(manifest.VersionName)
                ? manifest.VersionCode.ToString()
                : manifest.VersionName;

            var notes = string.IsNullOrWhiteSpace(manifest.ReleaseNotes)
                ? "A new version is available."
                : manifest.ReleaseNotes;

            var updateNow = await page.DisplayAlert(
                $"SwimCoach Update Available — v{version}",
                $"{notes}\n\nWould you like to download and install it now?",
                "Update Now",
                "Later");

            if (!updateNow)
                return;

            await DownloadVerifyAndInstallAsync(page, manifest);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[AutoUpdate] Check failed: {ex}");

            // Update errors must not block app startup.
        }
#endif
    }

#if ANDROID
    private static async Task DownloadVerifyAndInstallAsync(Page page, UpdateManifest manifest)
    {
        try
        {
            await page.DisplayAlert(
                "SwimCoach Update",
                "Downloading the update. Please wait...",
                "OK");

            using var response = await Http.GetAsync(
                manifest.ApkUrl,
                HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            var apkPath = Path.Combine(FileSystem.CacheDirectory, "SwimCoach-update.apk");
            await using (var source = await response.Content.ReadAsStreamAsync())
            await using (var destination = File.Create(apkPath))
            {
                await source.CopyToAsync(destination);
            }

            await using var apk = File.OpenRead(apkPath);
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(apk)).ToLowerInvariant();
            var expected = manifest.Sha256.Replace(":", "", StringComparison.Ordinal)
                .Trim()
                .ToLowerInvariant();

            if (!CryptographicOperations.FixedTimeEquals(
                    Convert.FromHexString(hash),
                    Convert.FromHexString(expected)))
            {
                File.Delete(apkPath);
                await page.DisplayAlert(
                    "File Verification Failed",
                    "The APK's SHA-256 checksum does not match the GitHub manifest. Installation has been canceled for your safety.",
                    "OK");
                return;
            }

            await Launcher.Default.OpenAsync(
                new OpenFileRequest(
                    "Install SwimCoach update",
                    new ReadOnlyFile(apkPath, "application/vnd.android.package-archive")));
        }
        catch (Exception ex)
        {
            await page.DisplayAlert(
                "Update Failed",
                $"Unable to download the update or open the installer.\n{ex.Message}",
                "OK");
        }
    }
#endif

    private sealed class UpdateManifest
    {
        public int VersionCode { get; set; }
        public string VersionName { get; set; } = "";
        public string ApkUrl { get; set; } = "";
        public string Sha256 { get; set; } = "";
        public string ReleaseNotes { get; set; } = "";
    }
}
