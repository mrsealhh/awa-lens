using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AwaLens.Updates;
using AwAUI.Platform;
using Xunit;

namespace AwaLens.Tests;

/// <summary>
/// UpdateService 单元测试：全部使用假 HttpMessageHandler / 假 IUpdateInstaller / 内存 Preferences，
/// 不访问真实网络、不启动任何外部进程，暂存目录位于系统临时目录并在用例结束后清理。
/// </summary>
public sealed class UpdateServiceTests
{
    const string ExeUrl = "https://github.com/mrsealhh/awa-lens/releases/download/v1.3.0/AwaLens.exe";
    const string SumsUrl = "https://github.com/mrsealhh/awa-lens/releases/download/v1.3.0/SHA256SUMS.txt";
    static readonly DateTimeOffset T0 = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    // ------------------------------------------------------------------ check

    [Fact]
    public async Task CheckAsync_NewerRelease_SetsAvailableAndParsesMetadata()
    {
        string digestHex = new('A', 64);
        string json = ReleaseJson(body: "New features", digest: "sha256:" + digestHex.ToLowerInvariant());
        var handler = ReleaseHandler(json);
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());

        var status = await svc.CheckAsync();

        Assert.Equal(UpdatePhase.Available, status.Phase);
        Assert.True(status.UpdateAvailable);
        Assert.False(status.Skipped);
        Assert.Equal("1.2.2", status.CurrentVersion);
        Assert.True(status.CanSelfInstall);
        Assert.Equal(T0, status.LastCheckedAt!.Value);
        Assert.NotNull(status.Latest);
        Assert.Equal("1.3.0", status.Latest!.Version);
        Assert.Equal("v1.3.0", status.Latest.TagName);
        Assert.Equal("AwaLens 1.3.0", status.Latest.Title);
        Assert.Equal("New features", status.Latest.Notes);
        Assert.Equal(T0, status.Latest.PublishedAt!.Value);
        Assert.Equal("https://github.com/mrsealhh/awa-lens/releases/tag/v1.3.0", status.Latest.ReleaseUrl);
        Assert.NotNull(status.Latest.ExeAsset);
        Assert.Equal("AwaLens.exe", status.Latest.ExeAsset!.Name);
        Assert.Equal(ExeUrl, status.Latest.ExeAsset.DownloadUrl);
        Assert.Equal(16, status.Latest.ExeAsset.Size);
        Assert.Equal(digestHex, status.Latest.ExeAsset.DigestSha256);
        Assert.NotNull(status.Latest.ChecksumsAsset);
        Assert.Equal("SHA256SUMS.txt", status.Latest.ChecksumsAsset!.Name);
        Assert.Equal(SumsUrl, status.Latest.ChecksumsAsset.DownloadUrl);

        Assert.Contains(handler.Urls, u => u == UpdateService.LatestReleaseApiUrl);
        Assert.Contains("AwaLens/1.2.2", handler.UserAgents);
        Assert.Contains("application/vnd.github+json", handler.Accepts);
    }

    [Fact]
    public async Task CheckAsync_PersistsLastCheckedAt()
    {
        var prefs = new MemoryPreferencesStore();
        var handler = ReleaseHandler(ReleaseJson());
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, prefs);

        await svc.CheckAsync();

        Assert.Equal(T0.ToString("O", CultureInfo.InvariantCulture), prefs.GetString(UpdateService.PrefLastCheckedKey, string.Empty));

        // 新实例可从 Preferences 恢复上次检查时间。
        using var restored = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, prefs);
        Assert.Equal(T0, restored.Status.LastCheckedAt!.Value);
    }

    [Theory]
    [InlineData("v1.2.0")]
    [InlineData("v1.1.9")]
    [InlineData("1.2")]
    public async Task CheckAsync_EqualOrOlderVersion_IsUpToDate(string tag)
    {
        var handler = ReleaseHandler(ReleaseJson(tag: tag));
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());

        var status = await svc.CheckAsync();

        Assert.Equal(UpdatePhase.UpToDate, status.Phase);
        Assert.False(status.UpdateAvailable);
        Assert.False(status.Skipped);
        Assert.NotNull(status.Latest);
        Assert.Equal(tag.StartsWith('v') ? tag[1..] : tag, status.Latest!.Version);
        Assert.Contains("已是最新版本", status.Message);
    }

    [Theory]
    [InlineData("v1.3.0-beta.1", UpdatePhase.Available, "1.3.0-beta.1", true)]
    [InlineData("v1.2.0-beta.1", UpdatePhase.UpToDate, "1.2.0-beta.1", false)]
    [InlineData("v2.0.0+build.7", UpdatePhase.Available, "2.0.0", true)]
    public async Task CheckAsync_ComparesNumericPartsAndKeepsPrereleaseSuffix(
        string tag, UpdatePhase expectedPhase, string expectedVersion, bool expectedAvailable)
    {
        var handler = ReleaseHandler(ReleaseJson(tag: tag));
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());

        var status = await svc.CheckAsync();

        Assert.Equal(expectedPhase, status.Phase);
        Assert.Equal(expectedAvailable, status.UpdateAvailable);
        Assert.Equal(expectedVersion, status.Latest!.Version);
    }

    [Fact]
    public async Task CheckAsync_TruncatesNotesTo4000Chars()
    {
        string body = new string('x', 5000);
        var handler = ReleaseHandler(ReleaseJson(body: body));
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());

        var status = await svc.CheckAsync();

        Assert.Equal(UpdatePhase.Available, status.Phase);
        Assert.NotNull(status.Latest);
        Assert.True(status.Latest!.Notes.Length <= 4000);
        Assert.StartsWith(new string('x', 100), status.Latest.Notes);
        Assert.EndsWith("…", status.Latest.Notes);
    }

    [Fact]
    public async Task CheckAsync_TitleFallsBackToTagAndReleaseUrlToTagPage()
    {
        string json = JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["tag_name"] = "v1.3.0",
            ["name"] = "  ",
            ["body"] = "notes",
            ["published_at"] = "not-a-date",
            ["assets"] = new List<object>(),
        });
        var handler = ReleaseHandler(json);
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());

        var status = await svc.CheckAsync();

        Assert.Equal(UpdatePhase.Available, status.Phase);
        Assert.Equal("v1.3.0", status.Latest!.Title);
        Assert.Null(status.Latest.PublishedAt);
        Assert.Equal("https://github.com/mrsealhh/awa-lens/releases/tag/v1.3.0", status.Latest.ReleaseUrl);
        Assert.Null(status.Latest.ExeAsset);
        Assert.Null(status.Latest.ChecksumsAsset);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task CheckAsync_RateLimited_ReportsFriendlyMessage(HttpStatusCode code)
    {
        var handler = new FakeHandler(_ =>
        {
            var response = JsonResponse("{\"message\":\"API rate limit exceeded\"}", code);
            if (code == HttpStatusCode.Forbidden) response.Headers.TryAddWithoutValidation("X-RateLimit-Remaining", "0");
            return response;
        });
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());

        var status = await svc.CheckAsync();

        Assert.Equal(UpdatePhase.Failed, status.Phase);
        Assert.False(status.UpdateAvailable);
        Assert.Contains("GitHub API 访问受限", status.Message);
        Assert.Equal(T0, status.LastCheckedAt!.Value);
    }

    [Fact]
    public async Task CheckAsync_ServerError500_ReportsHttpStatus()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());

        var status = await svc.CheckAsync();

        Assert.Equal(UpdatePhase.Failed, status.Phase);
        Assert.Contains("500", status.Message);
        Assert.False(status.UpdateAvailable);
    }

    [Fact]
    public async Task CheckAsync_InvalidJson_ReportsFriendlyFormatError()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html>not json</html>", Encoding.UTF8, "text/html"),
        });
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());

        var status = await svc.CheckAsync();

        Assert.Equal(UpdatePhase.Failed, status.Phase);
        Assert.Contains("格式不正确", status.Message);
        Assert.DoesNotContain("JsonException", status.Message);
    }

    [Fact]
    public async Task CheckAsync_Timeout_ReportsCannotConnectGitHub()
    {
        var handler = new FakeHandler((_, _) => Task.FromException<HttpResponseMessage>(new TaskCanceledException("simulated timeout")));
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());

        var status = await svc.CheckAsync();

        Assert.Equal(UpdatePhase.Failed, status.Phase);
        Assert.Contains("无法连接 GitHub", status.Message);
        Assert.Contains("超时", status.Message);
    }

    [Fact]
    public async Task CheckAsync_NetworkFailure_ReportsCannotConnectGitHub()
    {
        var handler = new FakeHandler((_, _) => Task.FromException<HttpResponseMessage>(new HttpRequestException("connection refused")));
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());

        var status = await svc.CheckAsync();

        Assert.Equal(UpdatePhase.Failed, status.Phase);
        Assert.Contains("无法连接 GitHub", status.Message);
        Assert.DoesNotContain("connection refused", status.Message);
    }

    [Fact]
    public async Task CheckAsync_CancelledToken_DoesNotThrow()
    {
        var handler = ReleaseHandler(ReleaseJson());
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var status = await svc.CheckAsync(true, cts.Token);

        Assert.Equal(UpdatePhase.Failed, status.Phase);
        Assert.Contains("取消", status.Message);
    }

    [Fact]
    public async Task CheckAsync_PromoFailure_DoesNotFailReleaseCheck()
    {
        var handler = new FakeHandler(req =>
        {
            string url = req.RequestUri?.ToString() ?? string.Empty;
            if (url == UpdateService.LatestReleaseApiUrl) return JsonResponse(ReleaseJson());
            if (url == UpdateService.RepoApiUrl || url == UpdateService.AwAuiRepoApiUrl) throw new HttpRequestException("promo failure");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());

        var status = await svc.CheckAsync();

        Assert.Equal(UpdatePhase.Available, status.Phase);
        Assert.True(status.UpdateAvailable);
        Assert.NotNull(status.Promo);
        Assert.Null(status.Promo!.RepoStars);
        Assert.Null(status.Promo.AwAuiStars);
    }

    [Fact]
    public async Task CheckAsync_ConcurrentCallIsIgnoredWhileBusy()
    {
        var gate = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        int releaseCalls = 0;
        var handler = new FakeHandler(async (req, ct) =>
        {
            string url = req.RequestUri?.ToString() ?? string.Empty;
            if (url == UpdateService.LatestReleaseApiUrl)
            {
                Interlocked.Increment(ref releaseCalls);
                return await gate.Task.WaitAsync(ct);
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());

        Task<UpdateStatus> first = svc.CheckAsync();
        UpdateStatus second = await svc.CheckAsync();

        Assert.Equal(UpdatePhase.Checking, second.Phase);
        Assert.False(first.IsCompleted);

        gate.SetResult(JsonResponse(ReleaseJson()));
        UpdateStatus final = await first;

        Assert.Equal(UpdatePhase.Available, final.Phase);
        Assert.Equal(1, Volatile.Read(ref releaseCalls));
    }

    // ------------------------------------------------------------------ skip / clear skip

    [Fact]
    public async Task SkipLatest_PersistsAcrossChecksAndServices_AndClearSkipRestores()
    {
        var prefs = new MemoryPreferencesStore();
        var installer = new FakeInstaller();
        var handler = ReleaseHandler(ReleaseJson());
        using var svc = new UpdateService(installer, handler, UpdateService.CurrentAppVersion, () => T0, prefs);

        await svc.CheckAsync();
        svc.SkipLatest();

        Assert.Equal(UpdatePhase.Available, svc.Status.Phase);
        Assert.True(svc.Status.Skipped);
        Assert.False(svc.Status.UpdateAvailable);
        Assert.Equal("已跳过该版本", svc.Status.Message);
        Assert.Equal("1.3.0", prefs.GetString(UpdateService.PrefSkipVersionKey, string.Empty));

        UpdateStatus recheck = await svc.CheckAsync();
        Assert.Equal(UpdatePhase.Available, recheck.Phase);
        Assert.True(recheck.Skipped);
        Assert.False(recheck.UpdateAvailable);
        Assert.NotNull(recheck.Latest);
        Assert.Equal("已跳过该版本", recheck.Message);

        using var other = new UpdateService(installer, handler, UpdateService.CurrentAppVersion, () => T0, prefs);
        UpdateStatus otherCheck = await other.CheckAsync();
        Assert.Equal(UpdatePhase.Available, otherCheck.Phase);
        Assert.True(otherCheck.Skipped);
        Assert.False(otherCheck.UpdateAvailable);

        other.ClearSkip();
        Assert.False(other.Status.Skipped);
        Assert.True(other.Status.UpdateAvailable);
        Assert.Equal(UpdatePhase.Available, other.Status.Phase);
        Assert.Equal("发现新版本 v1.3.0", other.Status.Message);
        Assert.Equal(string.Empty, prefs.GetString(UpdateService.PrefSkipVersionKey, string.Empty));

        UpdateStatus afterClear = await other.CheckAsync();
        Assert.False(afterClear.Skipped);
        Assert.True(afterClear.UpdateAvailable);
    }

    [Fact]
    public async Task SkipLatest_DoesNotHideNewerRelease()
    {
        string tag = "v1.3.0";
        var handler = new FakeHandler(req =>
        {
            string url = req.RequestUri?.ToString() ?? string.Empty;
            if (url == UpdateService.LatestReleaseApiUrl) return JsonResponse(ReleaseJson(tag: tag));
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());

        await svc.CheckAsync();
        svc.SkipLatest();
        Assert.True(svc.Status.Skipped);

        tag = "v1.4.0";
        UpdateStatus status = await svc.CheckAsync();

        Assert.Equal(UpdatePhase.Available, status.Phase);
        Assert.Equal("1.4.0", status.Latest!.Version);
        Assert.False(status.Skipped);
        Assert.True(status.UpdateAvailable);
    }

    // ------------------------------------------------------------------ download

    [Fact]
    public async Task DownloadAsync_WithDigestMatch_ReportsProgressAndStagesFile()
    {
        byte[] data = new byte[200 * 1024];
        new Random(42).NextBytes(data);
        string sha = Convert.ToHexString(SHA256.HashData(data));
        string json = ReleaseJson(exeSize: data.Length, digest: "sha256:" + sha.ToLowerInvariant());
        var handler = ReleaseHandler(json, assetBytes: data);
        var installer = new FakeInstaller();
        try
        {
            using var svc = new UpdateService(installer, handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());
            var phases = new List<UpdatePhase>();
            var progress = new List<double>();
            svc.Changed += s =>
            {
                lock (phases)
                {
                    phases.Add(s.Phase);
                    if (s.Progress is double p) progress.Add(p);
                }
            };

            await svc.CheckAsync();
            UpdateStatus status = await svc.DownloadAsync();

            Assert.Equal(UpdatePhase.ReadyToInstall, status.Phase);
            Assert.Equal("更新已下载并通过 SHA-256 校验", status.Message);
            Assert.Equal(1.0, status.Progress);
            Assert.True(status.UpdateAvailable);
            Assert.Equal(0, installer.LaunchCalls);
            Assert.NotNull(status.Latest);

            string staged = installer.GetStagingPath(status.Latest!);
            Assert.True(File.Exists(staged));
            Assert.Equal(data, await File.ReadAllBytesAsync(staged));
            Assert.False(File.Exists(staged + ".download"));

            lock (phases)
            {
                Assert.Contains(UpdatePhase.Downloading, phases);
                Assert.Contains(UpdatePhase.Verifying, phases);
                Assert.Equal(UpdatePhase.ReadyToInstall, phases[^1]);
                Assert.True(progress.Count >= 2);
                Assert.Contains(progress, p => p > 0.5 && p < 1.0);
                Assert.True(progress[^1] >= 0.999);
            }

            Assert.Contains(handler.Urls, u => u == ExeUrl);
            Assert.DoesNotContain(handler.Urls, u => u == SumsUrl);
        }
        finally
        {
            installer.Cleanup();
        }
    }

    [Fact]
    public async Task DownloadAsync_DigestMismatch_DeletesTempAndFails()
    {
        byte[] data = new byte[4096];
        new Random(7).NextBytes(data);
        string wrongSha = Convert.ToHexString(SHA256.HashData(new byte[] { 1, 2, 3 }));
        string json = ReleaseJson(exeSize: data.Length, digest: "sha256:" + wrongSha);
        var handler = ReleaseHandler(json, assetBytes: data);
        var installer = new FakeInstaller();
        try
        {
            using var svc = new UpdateService(installer, handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());
            UpdateStatus check = await svc.CheckAsync();
            UpdateStatus status = await svc.DownloadAsync();

            Assert.Equal(UpdatePhase.Failed, status.Phase);
            Assert.Contains("SHA-256", status.Message);
            Assert.True(status.UpdateAvailable);
            string staged = installer.GetStagingPath(check.Latest!);
            Assert.False(File.Exists(staged));
            Assert.False(File.Exists(staged + ".download"));
        }
        finally
        {
            installer.Cleanup();
        }
    }

    [Fact]
    public async Task DownloadAsync_SizeMismatch_DeletesTempAndFails()
    {
        byte[] data = new byte[4096];
        new Random(8).NextBytes(data);
        string sha = Convert.ToHexString(SHA256.HashData(data));
        string json = ReleaseJson(exeSize: data.Length + 100, digest: "sha256:" + sha);
        var handler = ReleaseHandler(json, assetBytes: data);
        var installer = new FakeInstaller();
        try
        {
            using var svc = new UpdateService(installer, handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());
            UpdateStatus check = await svc.CheckAsync();
            UpdateStatus status = await svc.DownloadAsync();

            Assert.Equal(UpdatePhase.Failed, status.Phase);
            Assert.Contains("大小", status.Message);
            string staged = installer.GetStagingPath(check.Latest!);
            Assert.False(File.Exists(staged));
            Assert.False(File.Exists(staged + ".download"));
        }
        finally
        {
            installer.Cleanup();
        }
    }

    [Fact]
    public async Task DownloadAsync_StreamLargerThanDeclaredSize_AbortsAndDeletesTemp()
    {
        byte[] data = new byte[8192];
        string sha = Convert.ToHexString(SHA256.HashData(data));
        string json = ReleaseJson(exeSize: 1024, digest: "sha256:" + sha);
        var handler = ReleaseHandler(json, assetBytes: data);
        var installer = new FakeInstaller();
        try
        {
            using var svc = new UpdateService(installer, handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());
            UpdateStatus check = await svc.CheckAsync();
            UpdateStatus status = await svc.DownloadAsync();

            Assert.Equal(UpdatePhase.Failed, status.Phase);
            Assert.Contains("大小", status.Message);
            string staged = installer.GetStagingPath(check.Latest!);
            Assert.False(File.Exists(staged));
            Assert.False(File.Exists(staged + ".download"));
        }
        finally
        {
            installer.Cleanup();
        }
    }

    [Fact]
    public async Task DownloadAsync_WithoutDigest_FallsBackToSha256Sums()
    {
        byte[] data = new byte[6000];
        new Random(9).NextBytes(data);
        string sha = Convert.ToHexString(SHA256.HashData(data));
        string sums = new string('0', 64) + "  OtherAsset.zip\n" + sha.ToLowerInvariant() + " *dist/AwaLens.exe\n";
        string json = ReleaseJson(exeSize: data.Length, digest: null);
        var handler = ReleaseHandler(json, assetBytes: data, sumsText: sums);
        var installer = new FakeInstaller();
        try
        {
            using var svc = new UpdateService(installer, handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());
            UpdateStatus check = await svc.CheckAsync();
            UpdateStatus status = await svc.DownloadAsync();

            Assert.Equal(UpdatePhase.ReadyToInstall, status.Phase);
            Assert.Contains(handler.Urls, u => u == SumsUrl);
            Assert.Contains(handler.Urls, u => u == ExeUrl);
            string staged = installer.GetStagingPath(check.Latest!);
            Assert.Equal(data, await File.ReadAllBytesAsync(staged));
        }
        finally
        {
            installer.Cleanup();
        }
    }

    [Fact]
    public void TryExtractSha256FromSums_ParsesSha256sumFormats()
    {
        string hashA = new('a', 64);
        string hashB = new('b', 64);
        string hashC = new('c', 64);

        Assert.True(UpdateService.TryExtractSha256FromSums(hashA + "  AwaLens.exe\n", "AwaLens.exe", out string sha1));
        Assert.Equal(hashA.ToUpperInvariant(), sha1);

        Assert.True(UpdateService.TryExtractSha256FromSums(hashA.ToUpperInvariant() + " *AwaLens.exe\n", "AwaLens.exe", out string sha2));
        Assert.Equal(hashA.ToUpperInvariant(), sha2);

        Assert.True(UpdateService.TryExtractSha256FromSums(new string('0', 64) + "  Other.zip\r\n" + hashB + "  dist/AwaLens.exe\r\n", "AwaLens.exe", out string sha3));
        Assert.Equal(hashB.ToUpperInvariant(), sha3);

        Assert.False(UpdateService.TryExtractSha256FromSums(hashC + "  AwaLens.zip\n", "AwaLens.exe", out string sha4));
        Assert.Equal(string.Empty, sha4);

        Assert.False(UpdateService.TryExtractSha256FromSums(string.Empty, "AwaLens.exe", out string sha5));
        Assert.Equal(string.Empty, sha5);
    }

    [Fact]
    public async Task DownloadAsync_ChecksumsWithoutAwaLensEntry_FailsBeforeAssetDownload()
    {
        byte[] data = new byte[1024];
        string sums = new string('0', 64) + "  SomethingElse.zip\n";
        string json = ReleaseJson(exeSize: data.Length, digest: null);
        var handler = ReleaseHandler(json, assetBytes: data, sumsText: sums);
        var installer = new FakeInstaller();
        try
        {
            using var svc = new UpdateService(installer, handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());
            await svc.CheckAsync();
            UpdateStatus status = await svc.DownloadAsync();

            Assert.Equal(UpdatePhase.Failed, status.Phase);
            Assert.Contains("校验", status.Message);
            Assert.Contains(handler.Urls, u => u == SumsUrl);
            Assert.DoesNotContain(handler.Urls, u => u == ExeUrl);
        }
        finally
        {
            installer.Cleanup();
        }
    }

    [Theory]
    [InlineData("http://github.com/mrsealhh/awa-lens/releases/download/v1.3.0/AwaLens.exe")]
    [InlineData("https://evil.example.com/AwaLens.exe")]
    [InlineData("https://github.com.evil.example/AwaLens.exe")]
    [InlineData("https://raw.githubusercontent.com.evil.example/AwaLens.exe")]
    [InlineData("not a url")]
    public async Task DownloadAsync_RejectsUntrustedAssetUrl(string url)
    {
        var handler = ReleaseHandler(ReleaseJson(exeUrl: url, exeSize: 1024, digest: "sha256:" + new string('A', 64)));
        var installer = new FakeInstaller();
        try
        {
            using var svc = new UpdateService(installer, handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());
            UpdateStatus check = await svc.CheckAsync();
            UpdateStatus status = await svc.DownloadAsync();

            Assert.Equal(UpdatePhase.Failed, status.Phase);
            Assert.Contains("HTTPS", status.Message);
            Assert.DoesNotContain(handler.Urls, u => u == url);
            string staged = installer.GetStagingPath(check.Latest!);
            Assert.False(File.Exists(staged));
        }
        finally
        {
            installer.Cleanup();
        }
    }

    [Fact]
    public async Task DownloadAsync_RejectsAssetLargerThan120Mb()
    {
        const long tooBig = 121L * 1024 * 1024;
        var handler = ReleaseHandler(ReleaseJson(exeSize: tooBig, digest: "sha256:" + new string('A', 64)));
        var installer = new FakeInstaller();
        try
        {
            using var svc = new UpdateService(installer, handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());
            await svc.CheckAsync();
            UpdateStatus status = await svc.DownloadAsync();

            Assert.Equal(UpdatePhase.Failed, status.Phase);
            Assert.Contains("上限", status.Message);
            Assert.DoesNotContain(handler.Urls, u => u == ExeUrl);
        }
        finally
        {
            installer.Cleanup();
        }
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-5L)]
    public async Task DownloadAsync_RejectsInvalidAssetSize(long size)
    {
        var handler = ReleaseHandler(ReleaseJson(exeSize: size, digest: "sha256:" + new string('A', 64)));
        var installer = new FakeInstaller();
        try
        {
            using var svc = new UpdateService(installer, handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());
            await svc.CheckAsync();
            UpdateStatus status = await svc.DownloadAsync();

            Assert.Equal(UpdatePhase.Failed, status.Phase);
            Assert.Contains("大小", status.Message);
            Assert.DoesNotContain(handler.Urls, u => u == ExeUrl);
        }
        finally
        {
            installer.Cleanup();
        }
    }

    [Fact]
    public async Task DownloadAsync_MissingExeAsset_FailsWithChineseMessage()
    {
        var handler = ReleaseHandler(ReleaseJson(exeUrl: null, includeChecksums: true));
        var installer = new FakeInstaller();
        try
        {
            using var svc = new UpdateService(installer, handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());
            UpdateStatus check = await svc.CheckAsync();
            UpdateStatus status = await svc.DownloadAsync();

            Assert.Equal(UpdatePhase.Available, check.Phase);
            Assert.Null(check.Latest!.ExeAsset);
            Assert.Equal(UpdatePhase.Failed, status.Phase);
            Assert.Contains("AwaLens.exe", status.Message);
            Assert.DoesNotContain(handler.Urls, u => u == ExeUrl);
        }
        finally
        {
            installer.Cleanup();
        }
    }

    [Fact]
    public async Task DownloadAsync_NoInstallerBrowser_FailsWithoutNetwork()
    {
        var handler = ReleaseHandler(ReleaseJson());
        using var svc = new UpdateService(null, handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());

        UpdateStatus check = await svc.CheckAsync();
        UpdateStatus status = await svc.DownloadAsync();

        Assert.Equal(UpdatePhase.Available, check.Phase);
        Assert.False(check.CanSelfInstall);
        Assert.Equal(UpdatePhase.Failed, status.Phase);
        Assert.Contains("当前平台不支持直接下载更新", status.Message);
        Assert.DoesNotContain(handler.Urls, u => u == ExeUrl);
    }

    [Fact]
    public async Task DownloadAsync_AssetHttpError_FailsAndLeavesNoFiles()
    {
        var handler = ReleaseHandler(
            ReleaseJson(exeSize: 1024, digest: "sha256:" + new string('A', 64)),
            assetStatus: HttpStatusCode.NotFound);
        var installer = new FakeInstaller();
        try
        {
            using var svc = new UpdateService(installer, handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());
            UpdateStatus check = await svc.CheckAsync();
            UpdateStatus status = await svc.DownloadAsync();

            Assert.Equal(UpdatePhase.Failed, status.Phase);
            Assert.Contains("HTTP 404", status.Message);
            string staged = installer.GetStagingPath(check.Latest!);
            Assert.False(File.Exists(staged));
            Assert.False(File.Exists(staged + ".download"));
        }
        finally
        {
            installer.Cleanup();
        }
    }

    [Fact]
    public async Task DownloadAsync_WhenNotAvailable_ReturnsCurrentStatus()
    {
        var handler = ReleaseHandler(ReleaseJson());
        var installer = new FakeInstaller();
        try
        {
            using var svc = new UpdateService(installer, handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());
            UpdateStatus status = await svc.DownloadAsync();

            Assert.Equal(UpdatePhase.Idle, status.Phase);
            Assert.Empty(handler.Urls);
            Assert.Equal(0, installer.LaunchCalls);
        }
        finally
        {
            installer.Cleanup();
        }
    }

    // ------------------------------------------------------------------ install

    [Fact]
    public async Task InstallAsync_Success_InvokesInstallerAndTransitionsToInstalling()
    {
        await using var fixture = await DownloadedFixture.CreateAsync();
        fixture.Installer.OnLaunch = (path, release, ct) => Task.FromResult(true);

        UpdateStatus status = await fixture.Service.InstallAsync();

        Assert.Equal(UpdatePhase.Installing, status.Phase);
        Assert.Equal("即将退出并重启完成更新…", status.Message);
        Assert.Null(status.Progress);
        Assert.Equal(1, fixture.Installer.LaunchCalls);
        Assert.Equal(fixture.Installer.GetStagingPath(status.Latest!), fixture.Installer.LastStagedPath);
        Assert.Equal("1.3.0", fixture.Installer.LastRelease!.Version);
    }

    [Fact]
    public async Task InstallAsync_InstallerReturnsFalse_FailsFriendly()
    {
        await using var fixture = await DownloadedFixture.CreateAsync();
        fixture.Installer.OnLaunch = (_, _, _) => Task.FromResult(false);

        UpdateStatus status = await fixture.Service.InstallAsync();

        Assert.Equal(UpdatePhase.Failed, status.Phase);
        Assert.Contains("无法启动更新替换程序", status.Message);
        Assert.Equal(1, fixture.Installer.LaunchCalls);
    }

    [Fact]
    public async Task InstallAsync_InstallerThrows_FailsFriendlyWithDetail()
    {
        await using var fixture = await DownloadedFixture.CreateAsync();
        fixture.Installer.OnLaunch = (_, _, _) => Task.FromException<bool>(new InvalidOperationException("磁盘空间不足"));

        UpdateStatus status = await fixture.Service.InstallAsync();

        Assert.Equal(UpdatePhase.Failed, status.Phase);
        Assert.Contains("启动自动更新失败", status.Message);
        Assert.Contains("磁盘空间不足", status.Message);
    }

    [Fact]
    public async Task InstallAsync_CannotSelfInstall_FailsWithManualDownloadMessage()
    {
        await using var fixture = await DownloadedFixture.CreateAsync(canSelfInstall: false);
        fixture.Installer.OnLaunch = (_, _, _) => Task.FromResult(true);

        UpdateStatus status = await fixture.Service.InstallAsync();

        Assert.Equal(UpdatePhase.Failed, status.Phase);
        Assert.Equal("当前运行方式不支持自动替换，请前往 Release 页面手动下载。", status.Message);
        Assert.Equal(0, fixture.Installer.LaunchCalls);
    }

    [Fact]
    public async Task InstallAsync_WithoutReadyDownload_ReturnsCurrentStatus()
    {
        var installer = new FakeInstaller();
        var handler = ReleaseHandler(ReleaseJson());
        try
        {
            using var svc = new UpdateService(installer, handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());
            UpdateStatus status = await svc.InstallAsync();

            Assert.Equal(UpdatePhase.Idle, status.Phase);
            Assert.Equal(0, installer.LaunchCalls);
            Assert.Empty(handler.Urls);
        }
        finally
        {
            installer.Cleanup();
        }
    }

    // ------------------------------------------------------------------ promo

    [Fact]
    public async Task RefreshPromoAsync_ParsesStars_PartialFailure_AndCachesFor10Minutes()
    {
        int mode = 0;
        var handler = new FakeHandler(req =>
        {
            string url = req.RequestUri?.ToString() ?? string.Empty;
            if (url == UpdateService.RepoApiUrl) return JsonResponse("{\"stargazers_count\":123}");
            if (url == UpdateService.AwAuiRepoApiUrl)
                return mode == 0
                    ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    : JsonResponse("{\"stargazers_count\":456}");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        DateTimeOffset now = T0;
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => now, new MemoryPreferencesStore());
        int changeCount = 0;
        svc.Changed += _ => Interlocked.Increment(ref changeCount);

        UpdatePromoInfo info = await svc.RefreshPromoAsync();

        Assert.Equal(123, info.RepoStars);
        Assert.Null(info.AwAuiStars);
        Assert.Equal(UpdateService.GitHubRepoUrl, info.RepoUrl);
        Assert.Equal(UpdateService.AwAuiRepoUrl, info.AwAuiUrl);
        Assert.Equal(T0, info.FetchedAt);
        Assert.Equal(info, svc.Status.Promo);
        Assert.True(changeCount >= 1);
        Assert.Equal(2, handler.Urls.Count);

        // 10 分钟缓存内不再发请求，返回缓存的同一份数据。
        now = T0.AddMinutes(9);
        UpdatePromoInfo cached = await svc.RefreshPromoAsync();
        int countAfterCache = handler.Urls.Count;
        Assert.Equal(2, countAfterCache);
        Assert.Equal(123, cached.RepoStars);
        Assert.Null(cached.AwAuiStars);
        Assert.Equal(T0, cached.FetchedAt);

        // 超过 10 分钟后重新拉取，两边都成功。
        now = T0.AddMinutes(10).AddSeconds(1);
        mode = 1;
        UpdatePromoInfo refreshed = await svc.RefreshPromoAsync();
        Assert.Equal(123, refreshed.RepoStars);
        Assert.Equal(456, refreshed.AwAuiStars);
        Assert.Equal(now, refreshed.FetchedAt);
        Assert.Equal(4, handler.Urls.Count);
        Assert.Equal(refreshed, svc.Status.Promo);
    }

    [Fact]
    public async Task RefreshPromoAsync_BothFail_ReturnsNullsAndNeverThrows()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());

        UpdatePromoInfo info = await svc.RefreshPromoAsync();

        Assert.Null(info.RepoStars);
        Assert.Null(info.AwAuiStars);
        Assert.Equal(UpdateService.GitHubRepoUrl, info.RepoUrl);
        Assert.Equal(UpdateService.AwAuiRepoUrl, info.AwAuiUrl);
        Assert.Equal(T0, info.FetchedAt);
        Assert.Equal(info, svc.Status.Promo);
    }

    [Fact]
    public async Task RefreshPromoAsync_MalformedJson_DoesNotThrow()
    {
        var handler = new FakeHandler(req =>
        {
            string url = req.RequestUri?.ToString() ?? string.Empty;
            if (url == UpdateService.RepoApiUrl) return JsonResponse("{\"stargazers_count\":\"many\"}");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("not json", Encoding.UTF8, "application/json"),
            };
        });
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());

        UpdatePromoInfo info = await svc.RefreshPromoAsync();

        Assert.Null(info.RepoStars);
        Assert.Null(info.AwAuiStars);
    }

    // ------------------------------------------------------------------ auto check

    [Fact]
    public async Task AutoCheck_Disabled_DoesNotHitNetworkAndTogglePersists()
    {
        var prefs = new MemoryPreferencesStore();
        prefs.SetString(UpdateService.PrefAutoCheckKey, "false");
        var handler = ReleaseHandler(ReleaseJson());
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, prefs)
        {
            InitialDelay = TimeSpan.FromMilliseconds(10),
        };

        Assert.False(svc.AutoCheckEnabled);
        await svc.StartAutoCheckAsync();
        await Task.Delay(80);

        Assert.Empty(handler.Urls);
        Assert.Equal(UpdatePhase.Idle, svc.Status.Phase);

        svc.AutoCheckEnabled = true;
        Assert.True(svc.AutoCheckEnabled);
        Assert.Equal("true", prefs.GetString(UpdateService.PrefAutoCheckKey, string.Empty));

        using var fresh = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore());
        Assert.True(fresh.AutoCheckEnabled);
    }

    [Fact]
    public async Task AutoCheck_SuccessAfterSmallDelay_MarksAvailable()
    {
        var handler = ReleaseHandler(ReleaseJson());
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore())
        {
            InitialDelay = TimeSpan.FromMilliseconds(10),
        };

        await svc.StartAutoCheckAsync();

        Assert.Equal(UpdatePhase.Available, svc.Status.Phase);
        Assert.True(svc.Status.UpdateAvailable);
        Assert.Equal("1.3.0", svc.Status.Latest!.Version);
        Assert.Contains(handler.Urls, u => u == UpdateService.LatestReleaseApiUrl);
    }

    [Fact]
    public async Task AutoCheck_AlreadyChecked_DoesNotRepeatRequest()
    {
        var handler = ReleaseHandler(ReleaseJson());
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore())
        {
            InitialDelay = TimeSpan.FromMilliseconds(10),
        };

        await svc.CheckAsync();
        int requestsAfterManual = handler.Urls.Count;

        await svc.StartAutoCheckAsync();

        Assert.Equal(requestsAfterManual, handler.Urls.Count);
        Assert.Equal(UpdatePhase.Available, svc.Status.Phase);
    }

    [Fact]
    public async Task AutoCheck_Failure_IsSilentAndKeepsFailedStatus()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        using var svc = new UpdateService(new FakeInstaller(), handler, UpdateService.CurrentAppVersion, () => T0, new MemoryPreferencesStore())
        {
            InitialDelay = TimeSpan.FromMilliseconds(10),
        };

        await svc.StartAutoCheckAsync();

        Assert.Equal(UpdatePhase.Failed, svc.Status.Phase);
        Assert.Contains("500", svc.Status.Message);
        int requests = handler.Urls.Count;
        Assert.Equal(1, requests);

        // 第二次调用不会再次发起请求，也不会抛出异常。
        await svc.StartAutoCheckAsync();
        Assert.Equal(requests, handler.Urls.Count);
    }

    // ------------------------------------------------------------------ helpers / fakes

    static FakeHandler ReleaseHandler(
        string releaseJson,
        byte[]? assetBytes = null,
        string? sumsText = null,
        HttpStatusCode assetStatus = HttpStatusCode.OK)
    {
        return new FakeHandler(req =>
        {
            string url = req.RequestUri?.ToString() ?? string.Empty;
            if (url == UpdateService.LatestReleaseApiUrl) return JsonResponse(releaseJson);
            if (url == ExeUrl)
            {
                if (assetStatus != HttpStatusCode.OK) return new HttpResponseMessage(assetStatus);
                return assetBytes is not null ? BytesResponse(assetBytes) : new HttpResponseMessage(HttpStatusCode.NotFound);
            }
            if (url == SumsUrl)
            {
                return sumsText is not null ? TextResponse(sumsText) : new HttpResponseMessage(HttpStatusCode.NotFound);
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
    }

    static string ReleaseJson(
        string tag = "v1.3.0",
        string? name = "AwaLens 1.3.0",
        string body = "Release notes",
        string htmlUrl = "https://github.com/mrsealhh/awa-lens/releases/tag/v1.3.0",
        string publishedAt = "2026-01-02T03:04:05Z",
        string? exeUrl = ExeUrl,
        long exeSize = 16,
        string? digest = null,
        bool includeChecksums = true,
        string? sumsUrl = SumsUrl,
        long sumsSize = 128)
    {
        var assets = new List<Dictionary<string, object?>>();
        if (exeUrl is not null)
        {
            assets.Add(new Dictionary<string, object?>
            {
                ["name"] = "AwaLens.exe",
                ["size"] = exeSize,
                ["browser_download_url"] = exeUrl,
                ["digest"] = digest,
            });
        }
        if (includeChecksums && sumsUrl is not null)
        {
            assets.Add(new Dictionary<string, object?>
            {
                ["name"] = "SHA256SUMS.txt",
                ["size"] = sumsSize,
                ["browser_download_url"] = sumsUrl,
                ["digest"] = null,
            });
        }
        var payload = new Dictionary<string, object?>
        {
            ["tag_name"] = tag,
            ["name"] = name,
            ["body"] = body,
            ["published_at"] = publishedAt,
            ["html_url"] = htmlUrl,
            ["assets"] = assets,
        };
        return JsonSerializer.Serialize(payload);
    }

    static HttpResponseMessage JsonResponse(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    static HttpResponseMessage TextResponse(string text) =>
        new(HttpStatusCode.OK) { Content = new StringContent(text, Encoding.UTF8, "text/plain") };

    static HttpResponseMessage BytesResponse(byte[] bytes) =>
        new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };

    sealed class FakeHandler : HttpMessageHandler
    {
        readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _respond;
        readonly object _sync = new();
        readonly List<string> _urls = new();
        readonly List<string> _userAgents = new();
        readonly List<string> _accepts = new();

        public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
            : this((request, _) => Task.FromResult(respond(request)))
        {
        }

        public FakeHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        {
            _respond = respond;
        }

        public List<string> Urls
        {
            get { lock (_sync) return new List<string>(_urls); }
        }

        public List<string> UserAgents
        {
            get { lock (_sync) return new List<string>(_userAgents); }
        }

        public List<string> Accepts
        {
            get { lock (_sync) return new List<string>(_accepts); }
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri?.ToString() ?? string.Empty;
            string userAgent = request.Headers.TryGetValues("User-Agent", out IEnumerable<string>? ua) ? string.Join(" ", ua) : string.Empty;
            string accept = request.Headers.TryGetValues("Accept", out IEnumerable<string>? acc) ? string.Join(",", acc) : string.Empty;
            lock (_sync)
            {
                _urls.Add(url);
                _userAgents.Add(userAgent);
                _accepts.Add(accept);
            }
            return await _respond(request, cancellationToken).ConfigureAwait(false);
        }
    }

    sealed class FakeInstaller : IUpdateInstaller
    {
        readonly string _root = Path.Combine(Path.GetTempPath(), "awalens-update-tests", Guid.NewGuid().ToString("N"));

        public bool CanSelfInstall { get; set; } = true;
        public int LaunchCalls;
        public string? LastStagedPath;
        public UpdateReleaseInfo? LastRelease;
        public Func<string, UpdateReleaseInfo, CancellationToken, Task<bool>>? OnLaunch;

        public string GetStagingPath(UpdateReleaseInfo release) =>
            Path.Combine(_root, "updates", release.Version, "AwaLens.exe.new");

        public Task<bool> LaunchReplaceAsync(string stagedExePath, UpdateReleaseInfo release, CancellationToken ct)
        {
            LaunchCalls++;
            LastStagedPath = stagedExePath;
            LastRelease = release;
            return OnLaunch is not null ? OnLaunch(stagedExePath, release, ct) : Task.FromResult(true);
        }

        public void Cleanup()
        {
            try
            {
                if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
            }
            catch
            {
                // 临时目录清理失败不影响断言结果。
            }
        }
    }

    /// <summary>准备一个已完成“检查更新 + 下载校验”的服务实例（ReadyToInstall），Dispose 时清理临时目录。</summary>
    sealed class DownloadedFixture : IAsyncDisposable
    {
        public FakeInstaller Installer { get; }
        public UpdateService Service { get; }

        DownloadedFixture(FakeInstaller installer, UpdateService service)
        {
            Installer = installer;
            Service = service;
        }

        public static async Task<DownloadedFixture> CreateAsync(bool canSelfInstall = true, string currentVersion = UpdateService.CurrentAppVersion)
        {
            byte[] data = new byte[2048];
            new Random(11).NextBytes(data);
            string sha = Convert.ToHexString(SHA256.HashData(data));
            string json = ReleaseJson(exeSize: data.Length, digest: "sha256:" + sha);
            var handler = ReleaseHandler(json, assetBytes: data);
            var installer = new FakeInstaller { CanSelfInstall = canSelfInstall };
            var prefs = new MemoryPreferencesStore();
            var service = new UpdateService(installer, handler, currentVersion, () => T0, prefs);
            await service.CheckAsync();
            UpdateStatus downloaded = await service.DownloadAsync();
            if (downloaded.Phase != UpdatePhase.ReadyToInstall)
                throw new InvalidOperationException("fixture download failed: " + downloaded.Message);
            return new DownloadedFixture(installer, service);
        }

        public ValueTask DisposeAsync()
        {
            Service.Dispose();
            Installer.Cleanup();
            return ValueTask.CompletedTask;
        }
    }
}
