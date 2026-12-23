using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AwAUI.Platform;

namespace AwaLens.Updates;

/// <summary>
/// AwaLens 自动更新状态机（共享 UI 程序集）：检查 GitHub Releases、跳过版本、下载并校验
/// AwaLens.exe（SHA-256）、调用平台安装器、拉取仓库星标推广信息。
/// 仅依赖 HTTP / JSON / System.IO，不包含 Process / Registry / 启动外部程序等桌面专属 API，
/// 因此可同时用于桌面端与浏览器 WebAssembly 构建。
/// </summary>
public sealed class UpdateService : IDisposable
{
    public const string CurrentAppVersion = "1.2.2";
    public const string RepoOwner = "mrsealhh";
    public const string RepoName = "awa-lens";
    public const string GitHubRepoUrl = "https://github.com/mrsealhh/awa-lens";
    public const string PagesUrl = "https://mrsealhh.github.io/awa-lens/";
    public const string AwAuiRepoUrl = "https://github.com/AwAUI/AwAUI";

    public const string ReleasesPageUrl = GitHubRepoUrl + "/releases";
    public const string RepoApiUrl = "https://api.github.com/repos/" + RepoOwner + "/" + RepoName;
    public const string LatestReleaseApiUrl = RepoApiUrl + "/releases/latest";
    public const string AwAuiRepoApiUrl = "https://api.github.com/repos/AwAUI/AwAUI";

    public const string ExeAssetName = "AwaLens.exe";
    public const string ChecksumsAssetName = "SHA256SUMS.txt";
    public const long MaxUpdateBytes = 120L * 1024 * 1024;
    public const int MaxChecksumsBytes = 64 * 1024;
    public const int MaxNotesLength = 4000;

    /// <summary>是否自动检查更新（"true"/"false"），默认 true。</summary>
    public const string PrefAutoCheckKey = "awalens.update.auto.v1";
    /// <summary>已跳过的版本号（规范化后的版本文本）。</summary>
    public const string PrefSkipVersionKey = "awalens.update.skip.v1";
    /// <summary>最近一次检查时间（ISO 8601）。</summary>
    public const string PrefLastCheckedKey = "awalens.update.lastcheck.v1";

    static readonly TimeSpan DefaultRequestTimeout = TimeSpan.FromSeconds(15);
    static readonly TimeSpan PromoRequestTimeout = TimeSpan.FromSeconds(10);
    static readonly TimeSpan PromoCacheDuration = TimeSpan.FromMinutes(10);

    readonly IUpdateInstaller? _installer;
    readonly HttpClient _http;
    readonly string _currentVersion;
    readonly Func<DateTimeOffset> _clock;
    readonly PreferencesStore? _prefs;
    readonly CancellationTokenSource _lifetime = new();
    readonly object _gate = new();

    UpdateStatus _status;
    int _busy;
    int _autoCheckScheduled;
    bool _disposed;
    bool _autoCheckFallback = true;
    string? _stagedExePath;
    UpdatePromoInfo? _promoCached;

    /// <summary>
    /// 创建更新服务。<paramref name="preferences"/> 为 null 时会尝试使用 AwAUI 桌面平台首选项
    /// （失败/浏览器环境则仅保存在内存中）；<paramref name="clock"/> 仅用于测试缓存与时间戳。
    /// </summary>
    public UpdateService(
        IUpdateInstaller? installer = null,
        HttpMessageHandler? handler = null,
        string currentVersion = CurrentAppVersion,
        Func<DateTimeOffset>? clock = null,
        PreferencesStore? preferences = null)
    {
        _installer = installer;
        _currentVersion = string.IsNullOrWhiteSpace(currentVersion) ? CurrentAppVersion : currentVersion.Trim();
        _clock = clock ?? (static () => DateTimeOffset.UtcNow);
        _prefs = preferences ?? TryResolvePlatformPreferences();
        _http = new HttpClient(handler ?? new HttpClientHandler(), disposeHandler: true)
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
        _status = new UpdateStatus(
            UpdatePhase.Idle,
            "尚未检查更新",
            _currentVersion,
            CanSelfInstall: SafeCanSelfInstall(),
            LastCheckedAt: TryReadLastChecked());
    }

    public UpdateStatus Status => Volatile.Read(ref _status);

    public event Action<UpdateStatus>? Changed;

    /// <summary>自动检查开关，持久化到 Preferences 键 <see cref="PrefAutoCheckKey"/>，默认 true。</summary>
    public bool AutoCheckEnabled
    {
        get
        {
            if (_prefs is not null)
            {
                string? raw = ReadPref(PrefAutoCheckKey);
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    return !string.Equals(raw.Trim(), "false", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(raw.Trim(), "0", StringComparison.OrdinalIgnoreCase);
                }
            }
            lock (_gate) return _autoCheckFallback;
        }
        set
        {
            lock (_gate) _autoCheckFallback = value;
            WritePref(PrefAutoCheckKey, value ? "true" : "false");
        }
    }

    /// <summary>启动后自动检查前的等待时间，默认 3 秒。</summary>
    public TimeSpan InitialDelay { get; set; } = TimeSpan.FromSeconds(3);

    // ------------------------------------------------------------------ check

    /// <summary>
    /// 检查 GitHub Releases 最新版本。任何错误都会转换为 <see cref="UpdatePhase.Failed"/> + 中文 Message，
    /// 不会向调用方抛出异常。手动/自动使用相同状态，自动检查由 <see cref="StartAutoCheckAsync"/> 控制静默。
    /// </summary>
    public async Task<UpdateStatus> CheckAsync(bool manual = true, CancellationToken ct = default)
    {
        _ = manual;
        if (_disposed || Interlocked.CompareExchange(ref _busy, 1, 0) != 0) return Status;
        bool refreshPromo = false;
        try
        {
            Update(s => s with
            {
                Phase = UpdatePhase.Checking,
                Message = "正在检查 GitHub Releases 最新版本…",
                UpdateAvailable = false,
                Skipped = false,
                Progress = null,
            });

            FetchResult result;
            try
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _lifetime.Token);
                result = await FetchLatestReleaseAsync(linked.Token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                result = new FetchResult(null, "检查更新失败：" + FriendlyError(ex));
            }

            if (_disposed) return Status;

            DateTimeOffset now = _clock();
            WritePref(PrefLastCheckedKey, now.ToString("O", CultureInfo.InvariantCulture));

            if (result.Release is null)
            {
                string message = string.IsNullOrWhiteSpace(result.Error) ? "检查更新失败，请稍后重试。" : result.Error!;
                Update(s => s with
                {
                    Phase = UpdatePhase.Failed,
                    Message = message,
                    UpdateAvailable = false,
                    Skipped = false,
                    Progress = null,
                    LastCheckedAt = now,
                });
            }
            else
            {
                UpdateReleaseInfo release = result.Release;
                string? skippedVersion = ReadPref(PrefSkipVersionKey);
                bool isNewer = IsNewerThanCurrent(release.Version);
                bool skipped = isNewer && IsSameVersion(skippedVersion, release.Version, release.TagName);
                if (isNewer)
                {
                    Update(s => s with
                    {
                        Phase = UpdatePhase.Available,
                        Latest = release,
                        UpdateAvailable = !skipped,
                        Skipped = skipped,
                        Progress = null,
                        Message = skipped ? "已跳过该版本" : $"发现新版本 v{release.Version}",
                        LastCheckedAt = now,
                    });
                }
                else
                {
                    Update(s => s with
                    {
                        Phase = UpdatePhase.UpToDate,
                        Latest = release,
                        UpdateAvailable = false,
                        Skipped = false,
                        Progress = null,
                        Message = $"当前已是最新版本 v{_currentVersion}",
                        LastCheckedAt = now,
                    });
                }
                refreshPromo = true;
            }
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                DateTimeOffset now = _clock();
                WritePref(PrefLastCheckedKey, now.ToString("O", CultureInfo.InvariantCulture));
                Update(s => s with
                {
                    Phase = UpdatePhase.Failed,
                    Message = "检查更新失败：" + FriendlyError(ex),
                    UpdateAvailable = false,
                    Skipped = false,
                    Progress = null,
                    LastCheckedAt = now,
                });
            }
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }

        // 星标推广为尽力而为：放在更新检查 busy 锁之外，失败绝不影响检查结果。
        if (refreshPromo && !_disposed)
        {
            try
            {
                using var promoLink = CancellationTokenSource.CreateLinkedTokenSource(ct, _lifetime.Token);
                await RefreshPromoAsync(promoLink.Token).ConfigureAwait(false);
            }
            catch
            {
                // ignore promo failures
            }
        }
        return Status;
    }

    // ------------------------------------------------------------------ skip / auto-check

    /// <summary>
    /// 跳过当前检测到的新版本：持久化到 Preferences 键 <see cref="PrefSkipVersionKey"/>，
    /// 状态变为 Skipped=true、UpdateAvailable=false、Message="已跳过该版本"（Phase 保持 Available）。
    /// </summary>
    public void SkipLatest()
    {
        UpdateReleaseInfo? latest;
        lock (_gate) latest = _status.Latest;
        if (latest is null || !IsNewerThanCurrent(latest.Version)) return;
        WritePref(PrefSkipVersionKey, latest.Version);
        Update(s => s.Phase is UpdatePhase.Available or UpdatePhase.UpToDate
            ? s with
            {
                Phase = UpdatePhase.Available,
                Skipped = true,
                UpdateAvailable = false,
                Message = "已跳过该版本",
            }
            : s);
    }

    /// <summary>取消跳过当前最新版本，并恢复 Available / UpdateAvailable=true 状态。</summary>
    public void ClearSkip()
    {
        RemovePref(PrefSkipVersionKey);
        bool hasLatest;
        lock (_gate) hasLatest = _status.Latest is not null;
        if (!hasLatest) return;
        Update(s =>
        {
            if (s.Latest is null) return s with { Skipped = false };
            bool newer = IsNewerThanCurrent(s.Latest.Version);
            if (!newer) return s with { Skipped = false, UpdateAvailable = false };
            if (s.Phase is UpdatePhase.Available or UpdatePhase.UpToDate)
            {
                return s with
                {
                    Phase = UpdatePhase.Available,
                    Skipped = false,
                    UpdateAvailable = true,
                    Message = $"发现新版本 v{s.Latest.Version}",
                };
            }
            return s with { Skipped = false, UpdateAvailable = true };
        });
    }

    /// <summary>
    /// 启动延迟自动检查：等待 <see cref="InitialDelay"/> 后调用 <see cref="CheckAsync"/>（manual:false）。
    /// 若 AutoCheckEnabled=false、状态已非 Idle（已检查/已有可用更新/正忙）则直接返回；永不抛出异常。
    /// 自动检查失败时 Status 仍会进入 Phase=Failed 并带中文 Message（不弹通知、不抛异常），
    /// 打开更新中心时由 UI 发起手动检查重试。
    /// </summary>
    public async Task StartAutoCheckAsync()
    {
        try
        {
            if (_disposed || !AutoCheckEnabled) return;
            UpdateStatus snapshot = Status;
            if (snapshot.IsBusy || snapshot.Phase != UpdatePhase.Idle) return;
            if (Interlocked.Exchange(ref _autoCheckScheduled, 1) != 0) return;

            TimeSpan delay = InitialDelay;
            if (delay > TimeSpan.Zero)
            {
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
                    await Task.Delay(delay, cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
            }

            if (_disposed || !AutoCheckEnabled) return;
            snapshot = Status;
            if (snapshot.IsBusy || snapshot.Phase != UpdatePhase.Idle) return;
            await CheckAsync(manual: false, CancellationToken.None).ConfigureAwait(false);
        }
        catch
        {
            // 自动检查永不向调用方抛出异常。
        }
    }

    // ------------------------------------------------------------------ download

    /// <summary>
    /// 下载并校验 AwaLens.exe。要求 Phase=Available 且存在 ExeAsset；下载到 stagingPath+".download"，
    /// 校验 SHA-256（asset digest 优先，否则读取 SHA256SUMS.txt）与大小后移动到 stagingPath。
    /// </summary>
    public async Task<UpdateStatus> DownloadAsync(CancellationToken ct = default)
    {
        if (_disposed || Interlocked.CompareExchange(ref _busy, 1, 0) != 0) return Status;
        string? tempPath = null;
        try
        {
            UpdateStatus snapshot = Status;
            if (snapshot.Phase != UpdatePhase.Available) return snapshot;
            if (snapshot.Latest is not { } release)
                return FailDownload("尚未获取到可下载的版本信息，请先检查更新。");
            if (release.ExeAsset is not { } asset)
                return FailDownload("该版本未提供 AwaLens.exe 更新包，请前往 GitHub Releases 手动下载。");
            if (_installer is null)
                return FailDownload("当前平台不支持直接下载更新，请前往 Release 页面手动下载。");
            if (!IsTrustedDownloadUri(asset.DownloadUrl, out Uri? assetUri) || assetUri is null)
                return FailDownload("更新包下载地址不是受信任的 GitHub HTTPS 地址，已拒绝下载。");
            if (asset.Size <= 0)
                return FailDownload("更新包大小信息无效，已拒绝下载。");
            if (asset.Size > MaxUpdateBytes)
                return FailDownload("更新包体积超出安全上限（120 MB），已拒绝下载。");

            string stagingPath;
            try
            {
                stagingPath = _installer.GetStagingPath(release);
                if (string.IsNullOrWhiteSpace(stagingPath))
                    throw new InvalidOperationException("staging path is empty");
            }
            catch (Exception ex)
            {
                return FailDownload("无法确定更新包的保存位置：" + FriendlyError(ex));
            }

            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _lifetime.Token);
            CancellationToken token = linked.Token;
            if (token.IsCancellationRequested)
                return FailDownload(ct.IsCancellationRequested ? "下载更新已取消。" : "下载更新包失败：已取消。");

            string? expectedSha = IsSha256Hex(asset.DigestSha256) ? asset.DigestSha256!.ToUpperInvariant() : null;
            if (expectedSha is null)
            {
                string? sumsError = null;
                expectedSha = await TryFetchChecksumAsync(release, asset, token, msg => sumsError = msg).ConfigureAwait(false);
                if (expectedSha is null)
                {
                    if (_disposed) return Status;
                    return FailDownload(sumsError ?? "发布缺少 SHA-256 校验信息，已拒绝自动更新，请前往 GitHub Releases 手动下载。");
                }
            }
            if (_disposed) return Status;

            try
            {
                string? dir = Path.GetDirectoryName(stagingPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            }
            catch (Exception ex)
            {
                return FailDownload("无法创建更新目录：" + FriendlyError(ex));
            }

            tempPath = stagingPath + ".download";
            DeleteFileQuietly(tempPath);

            Update(s => s with
            {
                Phase = UpdatePhase.Downloading,
                Progress = 0,
                Message = $"正在下载更新 v{release.Version}（AwaLens.exe）…",
            });

            long received = 0;
            bool failed = false;
            string? failMessage = null;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, assetUri);
                AddCommonHeaders(request, acceptJson: false);
                using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    failed = true;
                    failMessage = $"下载更新包失败：GitHub 返回 HTTP {(int)response.StatusCode}。";
                }
                else
                {
                    long contentLength = response.Content.Headers.ContentLength ?? -1;
                    if (contentLength > MaxUpdateBytes)
                    {
                        failed = true;
                        failMessage = "更新包体积超出安全上限（120 MB），已中止下载。";
                    }
                    else
                    {
                        long totalForProgress = contentLength > 0 ? contentLength : asset.Size;
                        using var source = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                        using var target = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 64 * 1024, useAsync: true);
                        byte[] buffer = new byte[64 * 1024];
                        long lastReportedBytes = 0;
                        double lastFraction = 0;
                        int read;
                        while ((read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), token).ConfigureAwait(false)) > 0)
                        {
                            received += read;
                            if (received > MaxUpdateBytes || received > asset.Size)
                            {
                                failed = true;
                                failMessage = $"更新包体积超过发布声明的大小（{asset.Size} 字节），已中止下载。";
                                break;
                            }
                            await target.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
                            double fraction = Math.Clamp((double)received / totalForProgress, 0, 1);
                            if (received - lastReportedBytes >= 64 * 1024 || fraction - lastFraction >= 0.02 || received >= asset.Size)
                            {
                                lastReportedBytes = received;
                                lastFraction = fraction;
                                double reported = fraction;
                                Update(s => s with { Progress = reported });
                            }
                        }
                        if (!failed) await target.FlushAsync(token).ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                DeleteFileQuietly(tempPath);
                tempPath = null;
                if (_disposed) return Status;
                return FailDownload(ct.IsCancellationRequested ? "下载更新已取消。" : "下载更新包失败：连接 GitHub 超时，请检查网络后重试。");
            }
            catch (Exception ex)
            {
                DeleteFileQuietly(tempPath);
                tempPath = null;
                return FailDownload("下载更新包失败：" + FriendlyError(ex));
            }

            if (failed)
            {
                DeleteFileQuietly(tempPath);
                tempPath = null;
                return FailDownload(string.IsNullOrEmpty(failMessage) ? "下载更新包失败。" : failMessage!);
            }
            if (received == 0)
            {
                DeleteFileQuietly(tempPath);
                tempPath = null;
                return FailDownload("下载到的更新包为空，请稍后重试。");
            }
            if (received != asset.Size)
            {
                DeleteFileQuietly(tempPath);
                tempPath = null;
                return FailDownload($"更新包大小与发布信息不一致（预期 {asset.Size} 字节，实际 {received} 字节），已删除下载文件。");
            }
            if (_disposed)
            {
                DeleteFileQuietly(tempPath);
                tempPath = null;
                return Status;
            }

            Update(s => s with
            {
                Phase = UpdatePhase.Verifying,
                Progress = null,
                Message = "正在校验更新包 SHA-256…",
            });

            string actualSha;
            try
            {
                actualSha = await ComputeFileSha256Async(tempPath, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                DeleteFileQuietly(tempPath);
                tempPath = null;
                if (_disposed) return Status;
                return FailDownload(ct.IsCancellationRequested ? "下载更新已取消。" : "校验更新包超时，请重试。");
            }
            catch (Exception ex)
            {
                DeleteFileQuietly(tempPath);
                tempPath = null;
                return FailDownload("校验更新包失败：" + FriendlyError(ex));
            }

            if (!string.Equals(actualSha, expectedSha, StringComparison.OrdinalIgnoreCase))
            {
                DeleteFileQuietly(tempPath);
                tempPath = null;
                return FailDownload("SHA-256 校验失败，更新包可能已损坏，已删除下载文件。");
            }

            try
            {
                File.Move(tempPath, stagingPath, overwrite: true);
                tempPath = null;
            }
            catch (Exception ex)
            {
                DeleteFileQuietly(tempPath);
                tempPath = null;
                return FailDownload("保存更新包失败：" + FriendlyError(ex));
            }

            lock (_gate) _stagedExePath = stagingPath;
            return Update(s => s with
            {
                Phase = UpdatePhase.ReadyToInstall,
                Progress = 1.0,
                UpdateAvailable = true,
                Skipped = false,
                Message = "更新已下载并通过 SHA-256 校验",
            });
        }
        catch (Exception ex)
        {
            if (tempPath is not null) DeleteFileQuietly(tempPath);
            if (_disposed) return Status;
            return FailDownload("下载更新包失败：" + FriendlyError(ex));
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    // ------------------------------------------------------------------ install

    /// <summary>
    /// 仅在 Phase=ReadyToInstall 时调用平台安装器替换当前 exe。成功后进入 Installing
    /// （桌面安装器约 600ms 后退出进程，由更新助手完成替换与重启）。
    /// </summary>
    public async Task<UpdateStatus> InstallAsync(CancellationToken ct = default)
    {
        if (_disposed || Interlocked.CompareExchange(ref _busy, 1, 0) != 0) return Status;
        try
        {
            UpdateStatus snapshot = Status;
            if (snapshot.Phase == UpdatePhase.Installing) return snapshot;
            if (snapshot.Phase != UpdatePhase.ReadyToInstall || snapshot.Latest is not { } release) return snapshot;

            string? stagedPath;
            lock (_gate) stagedPath = _stagedExePath;
            if (string.IsNullOrWhiteSpace(stagedPath) || !File.Exists(stagedPath))
                return FailInstall("已下载的更新文件不存在，请重新下载更新。");
            if (_installer is null)
                return FailInstall("当前运行方式不支持自动替换，请前往 Release 页面手动下载。");

            bool canSelfInstall;
            try { canSelfInstall = _installer.CanSelfInstall; }
            catch { canSelfInstall = false; }
            if (!canSelfInstall)
                return FailInstall("当前运行方式不支持自动替换，请前往 Release 页面手动下载。");
            if (ct.IsCancellationRequested)
                return FailInstall("安装更新已取消。");

            bool launched;
            try
            {
                launched = await _installer.LaunchReplaceAsync(stagedPath, release, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return FailInstall("安装更新已取消。");
            }
            catch (Exception ex)
            {
                return FailInstall("启动自动更新失败：" + FriendlyError(ex));
            }

            if (!launched)
                return FailInstall("无法启动更新替换程序，请前往 Release 页面手动下载。");

            return Update(s => s with
            {
                Phase = UpdatePhase.Installing,
                Progress = null,
                Message = "即将退出并重启完成更新…",
            });
        }
        catch (Exception ex)
        {
            return FailInstall("安装更新失败：" + FriendlyError(ex));
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    // ------------------------------------------------------------------ promo

    /// <summary>
    /// 拉取 mrsealhh/awa-lens 与 AwAUI/AwAUI 的 GitHub 星标数，结果缓存 10 分钟。
    /// 任一请求失败只影响对应字段（为 null），永不抛出异常；更新 Status.Promo 并触发 Changed。
    /// </summary>
    public async Task<UpdatePromoInfo> RefreshPromoAsync(CancellationToken ct = default)
    {
        try
        {
            UpdatePromoInfo? cached;
            lock (_gate) cached = _promoCached;
            DateTimeOffset now = _clock();
            if (cached is not null && now >= cached.FetchedAt && now - cached.FetchedAt < PromoCacheDuration)
            {
                ApplyPromo(cached);
                return cached;
            }

            UpdatePromoInfo info = await FetchPromoAsync(ct).ConfigureAwait(false);
            bool cacheable = info.RepoStars.HasValue || info.AwAuiStars.HasValue;
            if (cacheable && !_disposed)
            {
                lock (_gate)
                {
                    if (_promoCached is { } existing && existing.FetchedAt > info.FetchedAt)
                    {
                        info = new UpdatePromoInfo(
                            info.RepoStars ?? existing.RepoStars,
                            info.AwAuiStars ?? existing.AwAuiStars,
                            GitHubRepoUrl,
                            AwAuiRepoUrl,
                            existing.FetchedAt);
                    }
                    else
                    {
                        _promoCached = info;
                    }
                }
            }
            ApplyPromo(info);
            return info;
        }
        catch
        {
            var fallback = new UpdatePromoInfo(null, null, GitHubRepoUrl, AwAuiRepoUrl, _clock());
            ApplyPromo(fallback);
            return fallback;
        }
    }

    void ApplyPromo(UpdatePromoInfo info)
    {
        if (_disposed) return;
        Update(s => s with { Promo = info });
    }

    async Task<UpdatePromoInfo> FetchPromoAsync(CancellationToken ct)
    {
        DateTimeOffset now = _clock();
        Task<int?> repoTask = FetchStarCountAsync(RepoApiUrl, ct);
        Task<int?> awTask = FetchStarCountAsync(AwAuiRepoApiUrl, ct);
        try
        {
            await Task.WhenAll(repoTask, awTask).ConfigureAwait(false);
        }
        catch
        {
            // FetchStarCountAsync 自身已捕获全部异常，这里仅兜底。
        }
        int? repoStars = repoTask.Status == TaskStatus.RanToCompletion ? repoTask.Result : null;
        int? awStars = awTask.Status == TaskStatus.RanToCompletion ? awTask.Result : null;
        return new UpdatePromoInfo(repoStars, awStars, GitHubRepoUrl, AwAuiRepoUrl, now);
    }

    async Task<int?> FetchStarCountAsync(string url, CancellationToken ct)
    {
        if (_disposed) return null;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            AddCommonHeaders(request, acceptJson: true);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct, _lifetime.Token);
            timeout.CancelAfter(PromoRequestTimeout);
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            string json = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
            if (!doc.RootElement.TryGetProperty("stargazers_count", out var stars)) return null;
            if (stars.ValueKind != JsonValueKind.Number) return null;
            if (stars.TryGetInt32(out int value)) return value;
            if (stars.TryGetInt64(out long longValue)) return longValue > int.MaxValue ? int.MaxValue : (int)longValue;
            return null;
        }
        catch
        {
            return null;
        }
    }

    // ------------------------------------------------------------------ dispose

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _lifetime.Cancel(); } catch { }
        try { _http.Dispose(); } catch { }
        try { _lifetime.Dispose(); } catch { }
    }

    // ------------------------------------------------------------------ HTTP / parsing helpers

    async Task<FetchResult> FetchLatestReleaseAsync(CancellationToken ct)
    {
        if (ct.IsCancellationRequested) return new FetchResult(null, "检查更新已取消。");
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApiUrl);
            AddCommonHeaders(request, acceptJson: true);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(DefaultRequestTimeout);
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            int code = (int)response.StatusCode;
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests || code == 429)
                return new FetchResult(null, "GitHub API 访问受限（请求过于频繁），请稍后重试或前往 GitHub Releases 手动下载。");
            if (response.StatusCode == HttpStatusCode.NotFound)
                return new FetchResult(null, "尚未在 GitHub 找到公开发布版本，请稍后重试或前往 GitHub Releases 查看。");
            if (!response.IsSuccessStatusCode)
                return new FetchResult(null, $"检查更新失败：GitHub 返回 HTTP {code}，请稍后重试。");
            string json = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
            return ParseLatestRelease(json);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return new FetchResult(null, "检查更新已取消。");
        }
        catch (OperationCanceledException)
        {
            return new FetchResult(null, "检查更新失败：无法连接 GitHub（请求超时），请检查网络后重试。");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            return new FetchResult(null, "检查更新失败：无法连接 GitHub，请检查网络后重试。");
        }
        catch (Exception ex)
        {
            return new FetchResult(null, "检查更新失败：" + FriendlyError(ex));
        }
    }

    FetchResult ParseLatestRelease(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new FetchResult(null, "检查更新失败：GitHub 返回了无法识别的版本信息。");

            string tag = GetString(root, "tag_name").Trim();
            if (tag.Length == 0)
                return new FetchResult(null, "检查更新失败：GitHub 返回的版本信息缺少版本号。");
            if (!TryParseNumericVersion(tag, out _, out _, out _))
                return new FetchResult(null, $"检查更新失败：无法解析版本号“{tag}”。");

            string version = NormalizeVersionText(tag);
            string name = GetString(root, "name").Trim();
            string title = name.Length > 0 ? name : tag;
            string body = GetString(root, "body");
            string notes = body.Length <= MaxNotesLength ? body : body[..(MaxNotesLength - 1)] + "…";

            DateTimeOffset? publishedAt = null;
            string publishedRaw = GetString(root, "published_at");
            if (publishedRaw.Length > 0 && DateTimeOffset.TryParse(publishedRaw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsedPublished))
                publishedAt = parsedPublished;

            string releaseUrl = GetString(root, "html_url").Trim();
            if (releaseUrl.Length == 0)
                releaseUrl = GitHubRepoUrl + "/releases/tag/" + Uri.EscapeDataString(tag);

            UpdateAssetInfo? exeAsset = null;
            UpdateAssetInfo? checksumsAsset = null;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in assets.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    string assetName = GetString(item, "name").Trim();
                    string assetUrl = GetString(item, "browser_download_url").Trim();
                    if (assetName.Length == 0 || assetUrl.Length == 0) continue;
                    long size = 0;
                    if (item.TryGetProperty("size", out var sizeElement)
                        && sizeElement.ValueKind == JsonValueKind.Number
                        && sizeElement.TryGetInt64(out long parsedSize))
                    {
                        size = parsedSize;
                    }
                    string? digest = ParseDigest(item);
                    var info = new UpdateAssetInfo(assetName, assetUrl, size, digest);
                    if (exeAsset is null && string.Equals(assetName, ExeAssetName, StringComparison.OrdinalIgnoreCase))
                        exeAsset = info;
                    if (checksumsAsset is null && string.Equals(assetName, ChecksumsAssetName, StringComparison.OrdinalIgnoreCase))
                        checksumsAsset = info;
                }
            }

            var release = new UpdateReleaseInfo(version, tag, title, notes, publishedAt, releaseUrl, exeAsset, checksumsAsset);
            return new FetchResult(release, null);
        }
        catch (JsonException)
        {
            return new FetchResult(null, "检查更新失败：GitHub 返回的版本信息格式不正确，请稍后重试。");
        }
        catch (Exception ex)
        {
            return new FetchResult(null, "检查更新失败：" + FriendlyError(ex));
        }
    }

    static string? ParseDigest(JsonElement item)
    {
        if (!item.TryGetProperty("digest", out var digestElement) || digestElement.ValueKind != JsonValueKind.String) return null;
        string raw = (digestElement.GetString() ?? string.Empty).Trim();
        const string prefix = "sha256:";
        if (!raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
        string hex = raw[prefix.Length..].Trim();
        return IsSha256Hex(hex) ? hex.ToUpperInvariant() : null;
    }

    static string GetString(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(property, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    async Task<string?> TryFetchChecksumAsync(
        UpdateReleaseInfo release,
        UpdateAssetInfo exeAsset,
        CancellationToken ct,
        Action<string> onError)
    {
        if (release.ChecksumsAsset is not { } sumsAsset)
        {
            onError("发布缺少 SHA-256 校验信息，已拒绝自动更新，请前往 GitHub Releases 手动下载。");
            return null;
        }
        if (!IsTrustedDownloadUri(sumsAsset.DownloadUrl, out Uri? sumsUri) || sumsUri is null)
        {
            onError("校验文件地址不是受信任的 GitHub HTTPS 地址，已拒绝自动更新。");
            return null;
        }
        if (sumsAsset.Size > MaxChecksumsBytes)
        {
            onError("校验文件体积超过 64 KB 上限，已取消更新。");
            return null;
        }
        if (ct.IsCancellationRequested)
        {
            onError("下载更新已取消。");
            return null;
        }
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, sumsUri);
            AddCommonHeaders(request, acceptJson: false);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(DefaultRequestTimeout);
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                onError($"无法获取校验文件（GitHub 返回 HTTP {(int)response.StatusCode}），已取消更新。");
                return null;
            }
            if (response.Content.Headers.ContentLength is > MaxChecksumsBytes)
            {
                onError("校验文件体积超过 64 KB 上限，已取消更新。");
                return null;
            }

            string text;
            using (var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false))
            using (var memory = new MemoryStream())
            {
                byte[] buffer = new byte[4096];
                int read;
                while ((read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), timeout.Token).ConfigureAwait(false)) > 0)
                {
                    if (memory.Length + read > MaxChecksumsBytes)
                    {
                        onError("校验文件体积超过 64 KB 上限，已取消更新。");
                        return null;
                    }
                    memory.Write(buffer, 0, read);
                }
                text = Encoding.UTF8.GetString(memory.GetBuffer(), 0, (int)memory.Length);
            }

            if (TryExtractSha256FromSums(text, exeAsset.Name, out string sha)) return sha;
            onError("校验文件中未找到 AwaLens.exe 的 SHA-256 校验值，已取消更新。");
            return null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            onError("下载更新已取消。");
            return null;
        }
        catch (OperationCanceledException)
        {
            onError("获取校验文件超时，无法连接 GitHub，请检查网络后重试。");
            return null;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            onError("获取校验文件失败：无法连接 GitHub，请检查网络后重试。");
            return null;
        }
        catch (Exception ex)
        {
            onError("获取校验文件失败：" + FriendlyError(ex));
            return null;
        }
    }

    /// <summary>从 "HASH  [*]filename" 列表中找到以 AwaLens.exe 结尾的条目并返回大写 SHA-256。</summary>
    public static bool TryExtractSha256FromSums(string? sumsText, string assetName, out string sha256)
    {
        sha256 = string.Empty;
        if (string.IsNullOrWhiteSpace(sumsText)) return false;
        string target = string.IsNullOrWhiteSpace(assetName) ? ExeAssetName : assetName.Trim();
        foreach (string rawLine in sumsText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.Trim();
            if (line.Length < 66) continue;
            int split = line.IndexOfAny([' ', '\t']);
            if (split <= 0) continue;
            string hash = line[..split].Trim();
            if (!IsSha256Hex(hash)) continue;
            string name = line[split..].Trim();
            if (name.StartsWith('*')) name = name[1..].TrimStart();
            if (name.Length == 0) continue;
            bool match = name.EndsWith(target, StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(ExeAssetName, StringComparison.OrdinalIgnoreCase);
            if (!match) continue;
            sha256 = hash.ToUpperInvariant();
            return true;
        }
        return false;
    }

    static async Task<string> ComputeFileSha256Async(string path, CancellationToken ct)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, useAsync: true);
        byte[] hash = await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false);
        return Convert.ToHexString(hash);
    }

    void AddCommonHeaders(HttpRequestMessage request, bool acceptJson)
    {
        try { request.Headers.TryAddWithoutValidation("User-Agent", "AwaLens/" + _currentVersion); } catch { }
        if (!acceptJson) return;
        try { request.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json"); } catch { }
    }

    static bool IsTrustedDownloadUri(string? url, out Uri? uri)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? parsed)) return false;
        if (!string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
        string host = parsed.Host;
        bool allowed = string.Equals(host, "github.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase);
        if (!allowed) return false;
        uri = parsed;
        return true;
    }

    static bool IsSha256Hex(string? value)
    {
        if (value is null) return false;
        string hex = value.Trim();
        if (hex.Length != 64) return false;
        for (int i = 0; i < hex.Length; i++)
        {
            if (!Uri.IsHexDigit(hex[i])) return false;
        }
        return true;
    }

    static bool TryParseNumericVersion(string? text, out int major, out int minor, out int patch)
    {
        major = 0;
        minor = 0;
        patch = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        string value = text.Trim();
        if (value.StartsWith('v') || value.StartsWith('V')) value = value[1..];
        int cut = value.IndexOfAny(['-', '+', ' ']);
        if (cut >= 0) value = value[..cut];
        string[] parts = value.Split('.');
        if (parts.Length is < 2 or > 3) return false;
        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out major)) return false;
        if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out minor)) return false;
        if (parts.Length == 3 && !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out patch)) return false;
        return true;
    }

    static int CompareNumericVersions(string? left, string? right)
    {
        if (!TryParseNumericVersion(left, out int l1, out int l2, out int l3)) { l1 = 0; l2 = 0; l3 = 0; }
        if (!TryParseNumericVersion(right, out int r1, out int r2, out int r3)) { r1 = 0; r2 = 0; r3 = 0; }
        int cmp = l1.CompareTo(r1);
        if (cmp != 0) return cmp;
        cmp = l2.CompareTo(r2);
        if (cmp != 0) return cmp;
        return l3.CompareTo(r3);
    }

    static string NormalizeVersionText(string? text)
    {
        string value = (text ?? string.Empty).Trim();
        if (value.StartsWith('v') || value.StartsWith('V')) value = value[1..];
        int plus = value.IndexOf('+');
        if (plus >= 0) value = value[..plus];
        return value;
    }

    bool IsNewerThanCurrent(string version) => CompareNumericVersions(version, _currentVersion) > 0;

    static bool IsSameVersion(string? skippedRaw, string version, string tag)
    {
        if (string.IsNullOrWhiteSpace(skippedRaw)) return false;
        string skipped = skippedRaw.Trim();
        return string.Equals(skipped, version, StringComparison.OrdinalIgnoreCase)
            || string.Equals(skipped, tag, StringComparison.OrdinalIgnoreCase)
            || string.Equals(NormalizeVersionText(skipped), version, StringComparison.OrdinalIgnoreCase);
    }

    static string FriendlyError(Exception ex)
    {
        if (ex is AggregateException agg && agg.InnerException is not null) ex = agg.InnerException;
        if (ex is OperationCanceledException or TimeoutException) return "连接 GitHub 超时，请检查网络后重试。";
        if (ex is HttpRequestException) return "无法连接 GitHub，请检查网络后重试。";
        if (ex is JsonException) return "GitHub 返回的数据格式不正确，请稍后重试。";
        string message = ex.Message;
        return string.IsNullOrWhiteSpace(message) ? "发生未知错误，请稍后重试。" : message;
    }

    static void DeleteFileQuietly(string? path)
    {
        if (string.IsNullOrEmpty(path)) return;
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    // ------------------------------------------------------------------ state / preferences helpers

    UpdateStatus Update(Func<UpdateStatus, UpdateStatus> mutate)
    {
        bool canSelfInstall = SafeCanSelfInstall();
        UpdateStatus next;
        lock (_gate)
        {
            next = mutate(_status) with { CanSelfInstall = canSelfInstall };
            // Error 是 UpdateStatus 的补充属性：失败阶段与 Message 保持同步，其他阶段清空。
            next = next.Phase == UpdatePhase.Failed
                ? next with { Error = next.Message }
                : next with { Error = null };
            _status = next;
        }
        RaiseChanged(next);
        return next;
    }

    void RaiseChanged(UpdateStatus status)
    {
        Action<UpdateStatus>? handlers = Changed;
        if (handlers is null) return;
        foreach (Delegate handler in handlers.GetInvocationList())
        {
            try { ((Action<UpdateStatus>)handler)(status); } catch { }
        }
    }

    UpdateStatus FailDownload(string message) => Update(s => s with
    {
        Phase = UpdatePhase.Failed,
        Message = message,
        Progress = null,
        UpdateAvailable = s.Latest is not null && IsNewerThanCurrent(s.Latest.Version) && !s.Skipped,
    });

    UpdateStatus FailInstall(string message) => Update(s => s with
    {
        Phase = UpdatePhase.Failed,
        Message = message,
        Progress = null,
    });

    bool SafeCanSelfInstall()
    {
        try { return _installer?.CanSelfInstall ?? false; }
        catch { return false; }
    }

    string? ReadPref(string key)
    {
        PreferencesStore? prefs = _prefs;
        if (prefs is null) return null;
        try { return prefs.GetString(key, string.Empty); }
        catch { return null; }
    }

    void WritePref(string key, string value)
    {
        PreferencesStore? prefs = _prefs;
        if (prefs is null) return;
        try { prefs.SetString(key, value); } catch { }
    }

    void RemovePref(string key)
    {
        PreferencesStore? prefs = _prefs;
        if (prefs is null) return;
        try { prefs.Remove(key); } catch { }
    }

    DateTimeOffset? TryReadLastChecked()
    {
        string? raw = ReadPref(PrefLastCheckedKey);
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return DateTimeOffset.TryParse(raw.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset value)
            ? value
            : null;
    }

    static PreferencesStore? TryResolvePlatformPreferences()
    {
        try
        {
            if (OperatingSystem.IsBrowser()) return null;
            PreferencesStore? prefs = DesktopServices.Preferences;
            return prefs is { IsSupported: true } ? prefs : null;
        }
        catch
        {
            return null;
        }
    }

    sealed record FetchResult(UpdateReleaseInfo? Release, string? Error);
}
