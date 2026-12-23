using System.Threading;
using System.Threading.Tasks;

namespace AwaLens.Updates;

/// <summary>
/// 平台相关的更新安装能力：共享 UI 程序集只依赖该接口，桌面头项目提供 PowerShell 替换助手，
/// 浏览器/无安装器场景下 <see cref="CanSelfInstall"/> 为 false。
/// </summary>
public interface IUpdateInstaller
{
    bool CanSelfInstall { get; }

    /// <summary>例如 %LocalAppData%\AwaLens\updates\&lt;version&gt;\AwaLens.exe.new。</summary>
    string GetStagingPath(UpdateReleaseInfo release);

    /// <summary>
    /// 启动后台替换助手：等待当前进程退出、备份当前 exe、换入 <paramref name="stagedExePath"/>，
    /// 校验 SHA-256/大小后启动新版本，失败时回滚并重启旧版本。无法启动时返回 false 或抛出带中文说明的异常。
    /// </summary>
    Task<bool> LaunchReplaceAsync(string stagedExePath, UpdateReleaseInfo release, CancellationToken ct);
}
