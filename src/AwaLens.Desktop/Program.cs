using System;
using System.IO;
using AwAUI.Desktop;
using AwAUI.Text;

namespace AwaLens.Desktop;

public static class Program
{
    public static int Main(string[] args)
    {
        // 桌面端内嵌并注册 Noto Sans SC Medium（与浏览器端子集同源）：
        // 避免小字号中文回退到系统常规字重时发虚，保证 Windows / macOS / Linux 显示一致。
        byte[] fontBytes = LoadEmbeddedFont("AwaLens.Desktop.Assets.NotoSansSC-Medium.ttf");

        return AwAppBuilder.Create()
            .ConfigureFonts(fonts => fonts.Register(FontSource.FromMemory(fontBytes, 0)))
#if DEBUG
            // DevTools 仅在 Debug 构建中启用：F12 拾取、Ctrl+Shift+I 面板、--devtools 启动即开
            .UseDevToolsPanel()
#endif
            .RunApplication(new App("Desktop") { StartArgs = args }, args);
    }

    static byte[] LoadEmbeddedFont(string resourceName)
    {
        using Stream? stream = typeof(Program).Assembly.GetManifestResourceStream(resourceName);
        if (stream is null) return [];
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }
}
