using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace ShiftTracker.App.Services;

public class GitHubAsset
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("browser_download_url")]
    public string DownloadUrl { get; set; } = string.Empty;

    [JsonPropertyName("size")]
    public long Size { get; set; }
}

public class GitHubRelease
{
    [JsonPropertyName("tag_name")]
    public string TagName { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("body")]
    public string Body { get; set; } = string.Empty;

    [JsonPropertyName("assets")]
    public List<GitHubAsset> Assets { get; set; } = [];
}

public class UpdateService
{
    public const string RepoOwner = "VATPPP";
    public const string RepoName = "parttime-shift-tracker";

    private readonly HttpClient _httpClient;

    public UpdateService()
    {
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "ShiftTracker-App");
        _httpClient.Timeout = TimeSpan.FromSeconds(30);
    }

    /// <summary>
    /// Checks for the latest version on GitHub Releases.
    /// </summary>
    public async Task<(bool hasUpdate, GitHubRelease? release, string downloadUrl, string error)> CheckForUpdateAsync()
    {
        try
        {
            string url = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";
            var release = await _httpClient.GetFromJsonAsync<GitHubRelease>(url);

            if (release is null)
            {
                return (false, null, string.Empty, "Không tìm thấy dữ liệu release trên GitHub.");
            }

            if (!TryParseVersion(release.TagName, out var latestVersion))
            {
                return (false, null, string.Empty, $"Không thể đọc định dạng phiên bản từ tag: {release.TagName}");
            }

            var currentVersion = AppInfo.Current.Version;

            if (latestVersion > currentVersion)
            {
                var apkAsset = release.Assets.FirstOrDefault(a => a.Name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase));
                if (apkAsset is not null)
                {
                    return (true, release, apkAsset.DownloadUrl, string.Empty);
                }

                return (false, release, string.Empty, "Đã có bản phát hành mới nhưng chưa đính kèm file .apk.");
            }

            return (false, release, string.Empty, string.Empty);
        }
        catch (HttpRequestException httpEx)
        {
            return (false, null, string.Empty, $"Lỗi mạng khi kiểm tra cập nhật: {httpEx.Message}");
        }
        catch (Exception ex)
        {
            return (false, null, string.Empty, $"Lỗi kiểm tra cập nhật: {ex.Message}");
        }
    }

    /// <summary>
    /// Downloads the APK file into the app cache directory.
    /// </summary>
    public async Task<string?> DownloadApkAsync(string downloadUrl, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        try
        {
            string fileName = "ShiftTracker-update.apk";
            string localFilePath = Path.Combine(FileSystem.CacheDirectory, fileName);

            if (File.Exists(localFilePath))
            {
                File.Delete(localFilePath);
            }

            using var response = await _httpClient.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? -1L;
            await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var fileStream = new FileStream(localFilePath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, useAsync: true);

            var buffer = new byte[8192];
            long totalRead = 0;
            int bytesRead;

            while ((bytesRead = await contentStream.ReadAsync(buffer, 0, buffer.Length, cancellationToken)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
                totalRead += bytesRead;

                if (totalBytes > 0 && progress is not null)
                {
                    progress.Report((double)totalRead / totalBytes);
                }
            }

            return localFilePath;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[UpdateService] Download error: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Opens the default Android package installer via FileProvider.
    /// </summary>
    public void InstallApk(string apkPath)
    {
#if ANDROID
        var context = Android.App.Application.Context;
        var file = new Java.IO.File(apkPath);

        var apkUri = AndroidX.Core.Content.FileProvider.GetUriForFile(
            context,
            $"{context.PackageName}.fileprovider",
            file);

        var intent = new Android.Content.Intent(Android.Content.Intent.ActionView);
        intent.SetDataAndType(apkUri, "application/vnd.android.package-archive");
        intent.AddFlags(Android.Content.ActivityFlags.GrantReadUriPermission);
        intent.AddFlags(Android.Content.ActivityFlags.NewTask);

        if (Platform.CurrentActivity is not null)
        {
            Platform.CurrentActivity.StartActivity(intent);
        }
        else
        {
            context.StartActivity(intent);
        }
#endif
    }

    /// <summary>
    /// Checks for updates and prompts the user to download and install.
    /// </summary>
    public async Task CheckAndPromptUpdateAsync(bool silentIfUpToDate = false)
    {
        var (hasUpdate, release, downloadUrl, error) = await CheckForUpdateAsync();

        var page = Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault()?.Page;
        if (page is null)
        {
            return;
        }

        if (hasUpdate && release is not null && !string.IsNullOrWhiteSpace(downloadUrl))
        {
            var changelog = string.IsNullOrWhiteSpace(release.Body) ? "Cải thiện hiệu năng và sửa lỗi." : release.Body;
            var confirm = await page.DisplayAlertAsync(
                "Có bản cập nhật mới!",
                $"Phiên bản: {release.TagName}\n\nNội dung mới:\n{changelog}\n\nBạn có muốn tải về và cài đặt ngay không?",
                "Cập nhật ngay",
                "Để sau");

            if (confirm)
            {
                var apkPath = await DownloadApkAsync(downloadUrl);
                if (!string.IsNullOrEmpty(apkPath))
                {
                    InstallApk(apkPath);
                }
                else
                {
                    await page.DisplayAlertAsync(
                        "Lỗi tải về",
                        "Không thể tải bản cập nhật. Vui lòng kiểm tra kết nối mạng và thử lại sau.",
                        "Đóng");
                }
            }
        }
        else if (!silentIfUpToDate)
        {
            if (!string.IsNullOrEmpty(error))
            {
                await page.DisplayAlertAsync("Thông báo cập nhật", error, "Đóng");
            }
            else
            {
                await page.DisplayAlertAsync(
                    "Đang là bản mới nhất",
                    $"Bạn đang sử dụng phiên bản mới nhất ({AppInfo.Current.VersionString}).",
                    "Tuyệt vời");
            }
        }
    }

    private static bool TryParseVersion(string versionStr, out Version version)
    {
        var cleaned = versionStr.Trim().TrimStart('v', 'V');
        var parts = cleaned.Split('.');
        if (parts.Length == 1) cleaned += ".0.0";
        else if (parts.Length == 2) cleaned += ".0";

        return Version.TryParse(cleaned, out version!);
    }
}
