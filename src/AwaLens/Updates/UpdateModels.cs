using System;

namespace AwaLens.Updates;

/// <summary>自动更新状态机的阶段。</summary>
public enum UpdatePhase
{
    Idle,
    Checking,
    UpToDate,
    Available,
    Downloading,
    Verifying,
    ReadyToInstall,
    Installing,
    Failed,
}

/// <summary>GitHub Release 中的单个发布资产。</summary>
public sealed record UpdateAssetInfo(string Name, string DownloadUrl, long Size, string? DigestSha256);

/// <summary>解析后的 GitHub 最新发布信息。</summary>
public sealed record UpdateReleaseInfo(
    string Version,
    string TagName,
    string Title,
    string Notes,
    DateTimeOffset? PublishedAt,
    string ReleaseUrl,
    UpdateAssetInfo? ExeAsset,
    UpdateAssetInfo? ChecksumsAsset);

/// <summary>仓库与 AwAUI 的 GitHub 星标推广信息。</summary>
public sealed record UpdatePromoInfo(int? RepoStars, int? AwAuiStars, string RepoUrl, string AwAuiUrl, DateTimeOffset FetchedAt);

/// <summary>不可变的更新状态快照，通过 <see cref="UpdateService.Changed"/> 发布。</summary>
public sealed record UpdateStatus(
    UpdatePhase Phase,
    string Message,
    string CurrentVersion,
    UpdateReleaseInfo? Latest = null,
    bool UpdateAvailable = false,
    bool Skipped = false,
    double? Progress = null,
    bool CanSelfInstall = false,
    DateTimeOffset? LastCheckedAt = null,
    UpdatePromoInfo? Promo = null)
{
    public bool IsBusy => Phase is UpdatePhase.Checking or UpdatePhase.Downloading or UpdatePhase.Verifying or UpdatePhase.Installing;

    /// <summary>可选错误详情（额外补充属性）：Phase=Failed 时由 UpdateService 同步为 Message，其余阶段为 null。</summary>
    public string? Error { get; init; }
}
