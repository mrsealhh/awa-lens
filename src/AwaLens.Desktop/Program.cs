using System;
using AwAUI.Desktop;

namespace AwaLens.Desktop;

public static class Program
{
    public static int Main(string[] args) =>
        AwAppBuilder.Create()
#if DEBUG
            // DevTools 仅在 Debug 构建中启用：F12 拾取、Ctrl+Shift+I 面板、--devtools 启动即开
            .UseDevToolsPanel()
#endif
            .RunApplication(new App("Desktop") { StartArgs = args }, args);
}
