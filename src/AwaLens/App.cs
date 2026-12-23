using AwAUI;
using AwAUI.Platform;
using AwAUI.Shadcn;
using AwAUI.UI;
using AwaLens.Pages;

namespace AwaLens;

/// <summary>
/// 应用入口：Desktop / Browser 以及后续移动端头项目都复用同一个 Application 与 MainPage。
/// </summary>
public sealed class App : Application
{
    public string PlatformLabel { get; }
    public string[] StartArgs { get; set; } = [];

    public App(string platformLabel = "Cross-Platform") => PlatformLabel = platformLabel;

    public App() : this("Cross-Platform")
    {
    }

    public override void Initialize()
    {
        ShadcnTheme.Register();
    }

    protected override Node CreateMainView() => new MainPage { PlatformLabel = PlatformLabel, StartArgs = StartArgs };

    protected override void ConfigureMainWindow(WindowOptions options)
    {
        options.Title = "AwaLens · 数据透视镜";
        options.Size = new Size(1440, 900);
        // 桌面端小字号中文在默认 Grayscale 下会发虚：Auto 让平台选择最清晰的字形抗锯齿（Windows 走 ClearType）。
        options.TextAntialiasing = TextAntialiasingMode.Auto;
    }
}
