using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AwaLens.Updates;

namespace AwaLens.Desktop.Updates;

/// <summary>
/// 桌面端自动更新安装器：写入 PowerShell 5.1 兼容的替换助手脚本并启动，
/// 由助手等待旧进程退出、备份并替换 AwaLens.exe、校验 SHA-256/大小、启动新版本，失败时回滚重启旧版本。
/// 仅桌面头项目引用（可使用 Process / IO / Crypto）；共享 UI 程序集只依赖 IUpdateInstaller。
/// </summary>
public sealed class DesktopUpdateInstaller : IUpdateInstaller
{
    /// <summary>更新暂存与日志根目录：%LocalAppData%\AwaLens\updates。</summary>
    public static string UpdateRootDirectory => Path.Combine(LocalAppDataDirectory, "AwaLens", "updates");

    /// <summary>更新助手日志：%LocalAppData%\AwaLens\updates\update.log。</summary>
    public static string LogFilePath => Path.Combine(UpdateRootDirectory, "update.log");

    static string LocalAppDataDirectory
    {
        get
        {
            string dir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(dir))
                dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "Local");
            if (string.IsNullOrWhiteSpace(dir)) dir = Path.GetTempPath();
            return dir;
        }
    }

    /// <summary>
    /// 仅当当前进程是发布的 AwaLens.exe（Windows、非 dotnet 宿主、不在 bin\Debug 或 bin\Release 下、文件存在）时返回其完整路径。
    /// 开发构建（dotnet run / bin\Debug / bin\Release / 测试宿主）返回 null，不允许自我替换。
    /// </summary>
    public static string? ResolveCurrentExe()
    {
        try
        {
            if (!OperatingSystem.IsWindows()) return null;
            string? path = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(path)) return null;
            if (!File.Exists(path)) return null;
            string fileName = Path.GetFileName(path);
            if (fileName.Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase)) return null;
            if (!string.Equals(Path.GetExtension(fileName), ".exe", StringComparison.OrdinalIgnoreCase)) return null;
            if (!fileName.Equals("AwaLens.exe", StringComparison.OrdinalIgnoreCase)
                && !fileName.Equals("AwaLens.Desktop.exe", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
            string normalized = path.Replace('/', '\\');
            if (normalized.Contains(@"\bin\Debug\", StringComparison.OrdinalIgnoreCase)
                || normalized.Contains(@"\bin\Release\", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
            return Path.GetFullPath(path);
        }
        catch
        {
            return null;
        }
    }

    public bool CanSelfInstall => ResolveCurrentExe() is not null;

    /// <summary>%LocalAppData%\AwaLens\updates\&lt;version&gt;\AwaLens.exe.new。</summary>
    public string GetStagingPath(UpdateReleaseInfo release)
    {
        string version = SanitizeVersionSegment(release?.Version);
        return Path.Combine(UpdateRootDirectory, version, "AwaLens.exe.new");
    }

    /// <summary>
    /// 写入 %TEMP%\awalens-update-&lt;guid&gt;.ps1 并启动隐藏的 powershell.exe 运行替换助手。
    /// 启动成功后约 600ms 在后台调用 Environment.Exit(0)，让助手得以替换当前 exe 并重启新版本。
    /// 无法解析当前发布 exe / 暂存文件缺失时返回 false；无法写入脚本或启动 powershell 时抛出带中文说明的异常。
    /// </summary>
    public async Task<bool> LaunchReplaceAsync(string stagedExePath, UpdateReleaseInfo release, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        string? currentExe = ResolveCurrentExe();
        if (currentExe is null) return false;
        if (string.IsNullOrWhiteSpace(stagedExePath)) return false;
        string targetExe = Path.GetFullPath(currentExe);
        string stagedExe = Path.GetFullPath(stagedExePath);
        if (!File.Exists(stagedExe)) return false;
        if (string.Equals(targetExe, stagedExe, StringComparison.OrdinalIgnoreCase)) return false;

        string stagedSha256;
        long stagedLength;
        try
        {
            await using var stream = new FileStream(stagedExe, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, useAsync: true);
            stagedLength = stream.Length;
            if (stagedLength <= 0) return false;
            byte[] hash = await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false);
            stagedSha256 = Convert.ToHexString(hash);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return false;
        }

        string newVersion = SanitizeVersionForScript(release?.Version);
        string oldVersion = TryReadOldVersion(targetExe);
        string scriptPath = Path.Combine(Path.GetTempPath(), "awalens-update-" + Guid.NewGuid().ToString("N") + ".ps1");
        try
        {
            Directory.CreateDirectory(UpdateRootDirectory);
            File.WriteAllText(scriptPath, HelperScript, Encoding.ASCII);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("无法写入更新替换脚本：" + ex.Message, ex);
        }

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = Path.GetTempPath(),
            };
            startInfo.ArgumentList.Add("-NoProfile");
            startInfo.ArgumentList.Add("-ExecutionPolicy");
            startInfo.ArgumentList.Add("Bypass");
            startInfo.ArgumentList.Add("-WindowStyle");
            startInfo.ArgumentList.Add("Hidden");
            startInfo.ArgumentList.Add("-File");
            startInfo.ArgumentList.Add(scriptPath);
            startInfo.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
            startInfo.ArgumentList.Add(targetExe);
            startInfo.ArgumentList.Add(stagedExe);
            startInfo.ArgumentList.Add(newVersion);
            startInfo.ArgumentList.Add(stagedSha256);
            startInfo.ArgumentList.Add(oldVersion);

            using Process? helper = Process.Start(startInfo);
            if (helper is null) throw new InvalidOperationException("无法启动更新替换进程。");
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("无法启动更新替换程序：" + ex.Message, ex);
        }

        // 助手按 PID 等待本进程退出后再替换 exe；留出约 600ms 让助手完成启动，然后退出当前进程。
        _ = Task.Run(async () =>
        {
            try { await Task.Delay(600).ConfigureAwait(false); } catch { }
            Environment.Exit(0);
        });
        return true;
    }

    static string SanitizeVersionSegment(string? version)
    {
        if (string.IsNullOrWhiteSpace(version)) return "latest";
        var builder = new StringBuilder();
        foreach (char c in version.Trim())
        {
            if (char.IsLetterOrDigit(c) || c is '.' or '-' or '_') builder.Append(c);
            else builder.Append('_');
            if (builder.Length >= 48) break;
        }
        string value = builder.ToString().Trim('.', ' ');
        if (value.Length == 0 || value is "." or "..") return "latest";
        return value;
    }

    static string SanitizeVersionForScript(string? version)
    {
        if (string.IsNullOrWhiteSpace(version)) return string.Empty;
        var builder = new StringBuilder();
        foreach (char c in version.Trim())
        {
            if (char.IsLetterOrDigit(c) || c is '.' or '-' or '_') builder.Append(c);
            if (builder.Length >= 48) break;
        }
        return builder.ToString();
    }

    static string TryReadOldVersion(string targetExe)
    {
        try
        {
            FileVersionInfo info = FileVersionInfo.GetVersionInfo(targetExe);
            string raw = info.ProductVersion ?? info.FileVersion ?? string.Empty;
            int plus = raw.IndexOf('+');
            if (plus >= 0) raw = raw[..plus];
            return SanitizeVersionForScript(raw);
        }
        catch
        {
            return string.Empty;
        }
    }

    /// <summary>
    /// PowerShell 5.1 兼容、纯 ASCII 的替换助手脚本。
    /// 参数：&lt;pid&gt; &lt;currentExe&gt; &lt;stagedExe&gt; &lt;newVersion&gt; &lt;sha256&gt; &lt;oldVersion&gt;。
    /// </summary>
    const string HelperScript = """
        param(
            [Parameter(Position = 0)][string]$OldPid = '0',
            [Parameter(Position = 1)][string]$TargetExe = '',
            [Parameter(Position = 2)][string]$StagedExe = '',
            [Parameter(Position = 3)][string]$NewVersion = '',
            [Parameter(Position = 4)][string]$ExpectedSha256 = '',
            [Parameter(Position = 5)][string]$OldVersion = ''
        )

        $ErrorActionPreference = 'Stop'

        $logDir = Join-Path $env:LOCALAPPDATA 'AwaLens\updates'
        $logFile = Join-Path $logDir 'update.log'
        try { New-Item -ItemType Directory -Force -Path $logDir | Out-Null } catch { }

        function Write-Log {
            param([string]$Message)
            try {
                $line = '[' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '] ' + $Message
                Add-Content -LiteralPath $logFile -Value $line -Encoding UTF8
            } catch { }
        }

        function Start-App {
            param([string]$Path, [string]$FromVersion)
            $dir = Split-Path -Parent $Path
            if ([string]::IsNullOrWhiteSpace($FromVersion)) {
                Start-Process -FilePath $Path -WorkingDirectory $dir | Out-Null
            } else {
                Start-Process -FilePath $Path -ArgumentList @('--updated-from', $FromVersion) -WorkingDirectory $dir | Out-Null
            }
        }

        Write-Log ('helper start: pid=' + $OldPid + ' target=' + $TargetExe + ' staged=' + $StagedExe + ' new=' + $NewVersion + ' old=' + $OldVersion)

        if ([string]::IsNullOrWhiteSpace($TargetExe) -or [string]::IsNullOrWhiteSpace($StagedExe)) {
            Write-Log 'missing required arguments; aborting'
            exit 2
        }

        $targetPid = 0
        [void][int]::TryParse($OldPid, [ref]$targetPid)
        if ($targetPid -gt 0) {
            $deadline = (Get-Date).AddSeconds(45)
            while ($true) {
                $proc = Get-Process -Id $targetPid -ErrorAction SilentlyContinue
                if ($null -eq $proc) { break }
                if ((Get-Date) -ge $deadline) {
                    Write-Log ('old process ' + $targetPid + ' did not exit within 45s; aborting')
                    exit 1
                }
                Start-Sleep -Milliseconds 200
            }
            Write-Log 'old process exited'
        }

        if (-not (Test-Path -LiteralPath $StagedExe)) {
            Write-Log ('staged file not found: ' + $StagedExe + '; restarting current app')
            try { Start-App -Path $TargetExe -FromVersion '' } catch { Write-Log ('restart failed: ' + $_.Exception.Message) }
            exit 1
        }

        $backup = $TargetExe + '.bak'
        $tempNew = $TargetExe + '.newtmp'
        $replaced = $false
        try {
            if (-not (Test-Path -LiteralPath $TargetExe)) { throw ('target executable not found: ' + $TargetExe) }
            Copy-Item -LiteralPath $TargetExe -Destination $backup -Force
            try { Set-ItemProperty -LiteralPath $TargetExe -Name IsReadOnly -Value $false -ErrorAction SilentlyContinue } catch { }
            for ($i = 0; $i -lt 20; $i++) {
                try {
                    Copy-Item -LiteralPath $StagedExe -Destination $tempNew -Force
                    Move-Item -LiteralPath $tempNew -Destination $TargetExe -Force
                    $replaced = $true
                    break
                } catch {
                    Write-Log ('replace attempt ' + ($i + 1) + ' failed: ' + $_.Exception.Message)
                    try { if (Test-Path -LiteralPath $tempNew) { Remove-Item -LiteralPath $tempNew -Force -ErrorAction SilentlyContinue } } catch { }
                    Start-Sleep -Milliseconds 250
                }
            }
            if (-not $replaced) { throw 'replace failed after retries' }

            $actualLen = (Get-Item -LiteralPath $TargetExe).Length
            $expectedLen = (Get-Item -LiteralPath $StagedExe).Length
            if ($actualLen -ne $expectedLen) { throw ('size mismatch: expected ' + $expectedLen + ' but got ' + $actualLen) }

            if ($ExpectedSha256 -and ($ExpectedSha256.Length -eq 64)) {
                $actualHash = (Get-FileHash -LiteralPath $TargetExe -Algorithm SHA256).Hash
                if ($actualHash.ToUpperInvariant() -ne $ExpectedSha256.ToUpperInvariant()) {
                    throw ('sha256 mismatch: expected ' + $ExpectedSha256 + ' but got ' + $actualHash)
                }
            }
        } catch {
            Write-Log ('replace failed: ' + $_.Exception.Message + '; rolling back')
            try {
                if (Test-Path -LiteralPath $backup) {
                    try { if (Test-Path -LiteralPath $TargetExe) { Set-ItemProperty -LiteralPath $TargetExe -Name IsReadOnly -Value $false -ErrorAction SilentlyContinue } } catch { }
                    Copy-Item -LiteralPath $backup -Destination $TargetExe -Force
                    Write-Log 'backup restored'
                }
            } catch {
                Write-Log ('restore failed: ' + $_.Exception.Message)
            }
            try { if (Test-Path -LiteralPath $TargetExe) { Start-App -Path $TargetExe -FromVersion '' } } catch { Write-Log ('restart old failed: ' + $_.Exception.Message) }
            exit 1
        }

        try {
            $newProc = $null
            if ([string]::IsNullOrWhiteSpace($OldVersion)) {
                $newProc = Start-Process -FilePath $TargetExe -WorkingDirectory (Split-Path -Parent $TargetExe) -PassThru
            } else {
                $newProc = Start-Process -FilePath $TargetExe -ArgumentList @('--updated-from', $OldVersion) -WorkingDirectory (Split-Path -Parent $TargetExe) -PassThru
            }
            if ($null -eq $newProc) { throw 'new process did not start' }
            if ($newProc.WaitForExit(2500)) {
                if ($newProc.ExitCode -ne 0) { throw ('new process exited early with code ' + $newProc.ExitCode) }
            }
        } catch {
            Write-Log ('launch new version failed: ' + $_.Exception.Message + '; rolling back')
            try {
                if (Test-Path -LiteralPath $backup) {
                    try { if (Test-Path -LiteralPath $TargetExe) { Set-ItemProperty -LiteralPath $TargetExe -Name IsReadOnly -Value $false -ErrorAction SilentlyContinue } } catch { }
                    Copy-Item -LiteralPath $backup -Destination $TargetExe -Force
                    Write-Log 'backup restored'
                }
            } catch {
                Write-Log ('restore failed: ' + $_.Exception.Message)
            }
            try { if (Test-Path -LiteralPath $TargetExe) { Start-App -Path $TargetExe -FromVersion '' } } catch { Write-Log ('restart old failed: ' + $_.Exception.Message) }
            exit 1
        }

        Write-Log ('update to ' + $NewVersion + ' succeeded')
        try { if (Test-Path -LiteralPath $StagedExe) { Remove-Item -LiteralPath $StagedExe -Force -ErrorAction SilentlyContinue } } catch { }
        try { if (Test-Path -LiteralPath $tempNew) { Remove-Item -LiteralPath $tempNew -Force -ErrorAction SilentlyContinue } } catch { }
        try { if (Test-Path -LiteralPath $backup) { Remove-Item -LiteralPath $backup -Force -ErrorAction SilentlyContinue } } catch { }
        try { if ($PSCommandPath -and (Test-Path -LiteralPath $PSCommandPath)) { Remove-Item -LiteralPath $PSCommandPath -Force -ErrorAction SilentlyContinue } } catch { }
        exit 0
        """;
}
