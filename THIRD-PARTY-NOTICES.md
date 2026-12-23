# Third-party notices / 第三方组件声明

AwaLens 的应用逻辑、分析核心、界面、示例数据、图标与截图均为本项目在 AwAUI 24 小时 AI 造物赛期间新写 / 新生成，未拷贝、Fork 或套壳任何现有项目。运行与开发依赖以下第三方组件，其版权归各自作者所有：

| 组件 | 版本 / 来源 | 许可 | 用途 |
| --- | --- | --- | --- |
| **AwAUI** 官方包：`AwAUI`、`AwAUI.Markup`、`AwAUI.Shadcn`、`AwAUI.Tailwind`、`AwAUI.Icons.Lucide`、`AwAUI.Charts`、`AwAUI.Desktop.App`、`AwAUI.Browser.App`、`AwAUI.Headless`、`AwAUI.DevTools`（仅 Debug）及其传递依赖 | 0.3.8 · <https://github.com/AwAUI/AwAUI> | 遵循 AwAUI 官方仓库许可 | 跨平台原生 UI 栈、CSS/Tailwind 引擎、矢量图表、桌面 / WebAssembly 宿主、无头测试与 DevTools |
| **Noto Sans SC** 两份静态子集：浏览器端 `NotoSansSC-Medium.ttf`（界面 + 示例字符，约 303 KB）与桌面端内嵌 `src/AwaLens.Desktop/Assets/NotoSansSC-Medium.ttf`（额外并入 GB2312 全部 6763 个汉字，共 6966 字符，约 2.18 MB） | 由系统 `NotoSansSC-VF.ttf` 经 `tools/subset_font.py` 实例化为 wght=500 并用 fontTools 按项目字符裁剪；Google / Adobe | SIL Open Font License 1.1（全文：`src/AwaLens.Browser/wwwroot/fonts/OFL.txt`） | 浏览器端与桌面端统一中文界面 / 数据列渲染，离线可用、小字号清晰 |
| **Lucide** 图标造型参考 | <https://lucide.dev> · ISC License | ISC | `src/AwaLens/Components/AppIcon.awaui` 中手写 SVG 路径的造型参考（未直接拷贝图标字体或图标包文件） |
| **xUnit**、`xunit.runner.visualstudio`、`Microsoft.NET.Test.Sdk` | NuGet | Apache-2.0 / MIT | 仅开发 / 测试期使用，不随应用发布 |

## 外部服务与隐私

- **AwaLens 不包含任何统计 / 追踪 / 遥测 SDK。** 数据文件只在本机（桌面端）或本机浏览器（WebAssembly）内解析，不上传任何用户数据。
- **自动检查更新与项目推广**（v1.2 新增）：应用启动约 3 秒后以及手动点击「检查更新」时，会直接请求 GitHub REST API（`api.github.com/repos/mrsealhh/awa-lens/releases/latest`，以及 `mrsealhh/awa-lens`、`AwAUI/AwAUI` 的星标数）。下载更新时只访问 GitHub Releases 的 `github.com` / `*.githubusercontent.com` HTTPS 资源，并在本机做 SHA-256 校验。该功能可在「关于与更新」中关闭自动检查；不登录、不收集设备信息、不发送任何本地数据。GitHub API 受其未认证访问限额约束（每 IP 每小时 60 次）。
- Excel 导入（XLSX / XLS）全部由本项目纯 C# 代码实现，**未引入任何新的第三方库**（仅使用 BCL 的 `System.IO.Compression` 与 `System.Xml`）。

## 素材与数据

- **示例数据**（`src/AwaLens.Core/SampleData/*.csv`）：由 `tools/gen_samples.py` 以固定随机种子在本项目内生成，内容为虚构数据，不含真实用户 / 订单 / 气象数据；生成脚本随仓库提供以便复现。
- **应用图标与 PWA 图标**（`assets/*`、`src/AwaLens.Browser/wwwroot/icons/*`、`favicon.ico`）：由 `tools/make_icon.py` 使用 Pillow 在本项目内绘制，无第三方图片素材。
- **启动页**（`src/AwaLens.Browser/wwwroot/index.html`）：本项目原创 CSS / 内联 SVG；无外部 CDN、无网络字体、无统计脚本。
- **README 截图**（`docs/assets/*.png`）：来自本项目桌面发布版真机窗口、GitHub Pages 在线版浏览器截图，或由项目脚本生成的图标；未使用任何第三方截图。

## 许可

AwaLens 自身代码以 **MIT License** 发布（见 `LICENSE`）。第三方组件按各自许可分发；桌面端分发包内嵌的 `Noto Sans SC Medium` 子集同属 SIL OFL 1.1，若需再分发请保留 `OFL.txt` 许可文本。
