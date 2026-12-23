using AwaLens.Updates;

namespace AwaLens;

/// <summary>
/// 平台宿主在启动时注册 <see cref="UpdateService"/>（桌面端带真实安装器，浏览器端带 null 安装器）；
/// 共享 UI 只通过该入口访问更新服务，Headless 测试未注册时不会发起任何网络请求。
/// </summary>
public static class UpdateHost
{
    public static UpdateService? Service { get; private set; }

    public static bool IsConfigured => Service is not null;

    public static void Configure(UpdateService service)
    {
        Service?.Dispose();
        Service = service;
    }

    public static void ResetForTests()
    {
        Service?.Dispose();
        Service = null;
    }
}
