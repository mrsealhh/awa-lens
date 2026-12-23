using System.Threading.Tasks;
using AwaLens.Updates;
using AwAUI.Browser;

namespace AwaLens.Browser;

public static class Program
{
    // wwwroot/index.html 里 id 为 app 的 canvas 由 AwAUI.Browser 托管；默认 WebGL2，可加 ?renderer=software 强制软件渲染。
    public static Task<int> Main(string[] args)
    {
        // 浏览器端不提供安装器：更新检查仍可用，发现新版本后引导前往 GitHub Release 下载桌面版 / 刷新页面。
        UpdateHost.Configure(new UpdateService(null));

        return BrowserAppBuilder.Create()
#if DEBUG
            .UseDevToolsPanel()
#endif
            // 浏览器端只打包我们自己的中文字体子集（fonts/ 目录由 tools/subset_font.py 生成）：
            .UseFallbackFont("fonts/NotoSansSC-Medium.ttf")
            .RunApplicationAsync(new App("WebAssembly") { StartArgs = args }, args);
    }
}
