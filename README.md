<p align="center">
  <img src="docs/assets/icon.png" width="104" alt="AwaLens 图标" />
</p>

<h1 align="center">AwaLens · 数据透视镜</h1>

<p align="center">
  <b>把 CSV 拖进来，30 秒看懂一份数据。</b><br/>
  用纯 C# + AwAUI 打造的本地优先数据分析台：自动体检、自动洞察、零代码透视与图表，数据全程不离开你的设备。
</p>

<p align="center">
  <img alt=".NET" src="https://img.shields.io/badge/.NET-10%20%2F%20C%2314-512bd4?style=flat-square" />
  <img alt="AwAUI" src="https://img.shields.io/badge/AwAUI-0.3.8-1b6fc9?style=flat-square" />
  <img alt="platform" src="https://img.shields.io/badge/platform-Desktop%20%7C%20WebAssembly-0f766e?style=flat-square" />
  <img alt="tests" src="https://img.shields.io/badge/tests-193%20core%20%2B%2016%20UI-22a06b?style=flat-square" />
  <img alt="NativeAOT" src="https://img.shields.io/badge/NativeAOT-12.12%20MB-d97706?style=flat-square" />
  <img alt="license" src="https://img.shields.io/badge/license-MIT-f0a24a?style=flat-square" />
</p>

> 🌐 **在线试玩（免安装，数据只在你的浏览器里处理）**：<https://mrsealhh.github.io/awa-lens/>
> ⬇️ **Windows 便携版（NativeAOT 单文件，约 12.1 MB，免安装）**：<https://github.com/mrsealhh/awa-lens/releases/latest/download/AwaLens.exe>
> 🏆 参赛作品 · **AwAUI 24 小时 AI 造物赛**（2026-12-23 ~ 12-24）

![AwaLens 桌面端 · 总览（数据体检报告）](docs/assets/screenshot-overview-light.png)

## 这是什么

**AwaLens** 是一款本地优先、离线可用的 CSV / TSV 数据分析与透视工具。把任意一份带表头的 CSV 粘贴或选择进来，它会立刻完成：

1. **自动体检** —— 识别列类型（整数 / 小数 / 日期 / 布尔 / 文本）、缺失率、唯一值、Top 高频值、12 桶分布直方图、重复行，并给出 0–100 的数据质量分；
2. **自动洞察** —— 用确定性规则引擎直接说出「华东贡献了 42% 的销售额」「3 月销售额较 2 月下降 25%」「单价有 12 个离群值」这类结论，而不是丢给你一张空表格；
3. **零代码透视** —— 行维度 × 列维度 × 度量 × 聚合（求和 / 平均 / 计数 / 最小 / 最大）自由组合，热力着色透视表 + 柱状 / 折线 / 环形图实时联动；
4. **筛选、搜索与导出** —— 按列构建条件筛选（AND 组合），数据表支持排序、全列搜索与分页；筛选后的原始数据或透视结果可一键导出 CSV / JSON / TSV。

它不是静态效果图，也不是 WebView 套壳：同一份 **纯 C# 共享 UI 核心** 同时驱动 **Windows 桌面端（NativeAOT 单文件）** 与 **浏览器端（WebAssembly）**，两边功能一致、界面一致。所有解析、统计、图表都在本地完成，**不联网、不上传、不依赖任何外部 API**。

## 为什么是它

| 日常痛点 | AwaLens 的答案 |
| --- | --- |
| 打开几万行 CSV 要等 Excel 转圈；表格软件透视表门槛高 | 纯 C# 解析 + 线性扫描，示例 620 行订单约 37 ms 完成解析、画像与洞察；透视是三个下拉框的事 |
| 在线分析工具要求上传文件，业务数据不敢给 | 本地优先：桌面端离线可用，浏览器端只在内存中解析，全程零网络请求 |
| 拿到一份脏数据不知道从哪看起 | 体检报告：质量分、逐列画像直方图、缺失/重复/混合类型/离群值自动点名 |
| 图表工具与表格工具来回倒腾 | 总览、数据表、透视分析同屏切换；筛选同时作用于表格、透视、图表与导出 |
| 小工具界面粗糙 | 「账本纸感 / Night Ledger」双主题、等宽数字排版、克制的入场动效与完整空态 |

## 界面截图

### 桌面端（Windows 11 实机运行 · NativeAOT 发布版）

| 总览 · 数据体检报告（浅色 · 账本纸感） | 透视分析 · 热力透视表 + 柱状图 |
| --- | --- |
| ![总览浅色](docs/assets/screenshot-overview-light.png) | ![透视分析](docs/assets/screenshot-pivot-light.png) |

| 数据表 · 排序 / 全列搜索 / 筛选 / 分页 | 总览 · 深色主题（Night Ledger） |
| --- | --- |
| ![数据表](docs/assets/screenshot-table-light.png) | ![深色总览](docs/assets/screenshot-overview-dark.png) |

| 环形图视图（占比） | SaaS 订阅 · 折线图 + 深色主题 |
| --- | --- |
| ![环形图](docs/assets/screenshot-pie-light.png) | ![SaaS 折线](docs/assets/screenshot-saas-dark.png) |

### 浏览器端（WebAssembly · GitHub Pages 在线版）

| 总览（实时在线版） | 透视分析（URL 直达 `?tab=pivot`） |
| --- | --- |
| ![浏览器总览](docs/assets/screenshot-browser-overview.png) | ![浏览器透视](docs/assets/screenshot-browser-pivot.png) |

> 浏览器端与桌面端共用 100% 相同的 `AwaLens` UI 项目与 `AwaLens.Core` 分析核心，仅宿主入口不同。

## 功能一览

- **导入**：内置 3 套示例数据（电商订单 / SaaS 订阅月报 / 城市气温）；支持选择本地 CSV 文件或直接粘贴 CSV / TSV 文本；自动识别分隔符（`,` `Tab` `;` `|`）、BOM、双引号转义与字段内换行；列数不齐的行会被修复并计入解析提示；上限 6 MB / 10 万行，超出或空内容给出中文错误提示。
- **总览**：标题与数据集元信息、数据质量环形分（0–100 与「优秀 / 良好 / 一般 / 需清洗」）、自动洞察卡片（最多 5 条，含趋势、集中度、离群值、相关性、数据质量）、每列画像卡片（类型徽章、直方图、范围、统计、唯一值、缺失、质量标记），点列卡片上的筛选图标可直接跳到数据表并预选该列。
- **数据表**：任意列升降序排序（数值按数值、日期按时间、缺失值永远置后）、全列关键字搜索、每页 50 行分页、等宽数字右对齐、缺失显示为 `—`。
- **筛选**：列 + 运算符 + 值构建条件，运算符随列类型自适应（数值支持大于/小于等比较，文本支持包含，日期支持比较）；条件芯片可单个移除或全部清空；同时作用于数据表、透视表、图表与 CSV 导出。
- **透视分析**：1 个行维度 + 可选 1 个列维度 + 1 个度量 + 5 种聚合；日期列支持按日 / 按周 / 按月粒度；行维度按合计取 Top N（5–30 可调）；热力着色透视表含行 / 列 / 总计；图表支持柱状、折线、环形三种视图并按数据自动推荐。
- **导出**：当前筛选后的数据表导出 CSV；透视结果导出 CSV / JSON；复制透视表 TSV 可直接粘贴进 Excel / 飞书表格。桌面端优先使用系统保存对话框，浏览器端不可用时自动回退到剪贴板。
- **已保存视图**：把当前数据集、筛选条件、透视配置与图表类型保存为命名视图，侧栏一键恢复；通过 `Platform.Preferences` 持久化，重启后仍在。
- **主题与细节**：浅色「账本纸感」/ 深色「Night Ledger」实时切换并记忆；入场与图表动效；`prefers-reduced-motion` 下关闭动画；窄屏（≤ 980px）隐藏侧栏、卡片降列。
- **分享链接（浏览器端）**：`?sample=orders&tab=pivot&chart=pie&dark=1`（`sample` / `tab=overview|table|pivot` / `chart=bar|line|pie` / `topn` / `dark=1|light=1`）可直达指定视图。
- **桌面端启动参数**：`--sample orders|saas|weather`、`--tab overview|table|pivot`、`--chart bar|line|pie`、`--dark` / `--light`、`--topn N`；Debug 构建支持 F12 DevTools 面板。

### 三个内置示例（数据均为自生成，故意带“脏数据”）

| ID | 数据集 | 规模 | 质量分 | 典型洞察 |
| --- | --- | --- | --- | --- |
| `orders` | 电商订单 · 区域销售（2025 上半年） | 620 行 × 12 列 | 85 良好 | 备注缺失 18%，另有 6 行重复；3 月销售额较 2 月下降 25%；华东贡献了 42% 的销售额；单价有 12 个离群值 |
| `saas` | SaaS 订阅 · 区域月报 | 72 行 × 9 列 | 90 优秀 | NPS 存在缺失；4 月 MRR 较 3 月下降 14%；旗舰版贡献了 51% 的 MRR；工单数有 10 个离群值；工单数与首响分钟高度相关 (r=0.99) |
| `weather` | 城市气温 · 2025 上半年 | 905 行 × 8 列 | 92 优秀 | 空气质量缺失 7.6%；3 月最高温较 2 月增长 86%；广州贡献了 29% 的最高温；降水量有 108 个离群值；最低温与最高温高度相关 (r=0.96) |

示例数据由 [`tools/gen_samples.py`](tools/gen_samples.py) 固定种子生成，可复现。

## 运行步骤

### 环境要求

- **.NET SDK 10**（`dotnet --list-sdks` 应包含 `10.0.x`；项目目标框架为 `net10.0` / `net10.0-browser`）
- 桌面端：Windows 10 / 11 x64（本次在 Windows 11 实机验证；同一头项目也面向 macOS / Linux，但未实机验证）
- 浏览器端（可选，自行构建时需要）：`dotnet workload install wasm-tools-net10`

### 1. 桌面端（开发运行）

```powershell
git clone https://github.com/mrsealhh/awa-lens.git
cd awa-lens
dotnet run --project src/AwaLens.Desktop/AwaLens.Desktop.csproj -c Release
```

也可以直接下载发布版：[`AwaLens.exe`](https://github.com/mrsealhh/awa-lens/releases/latest/download/AwaLens.exe)（NativeAOT 单文件，约 12.1 MB，免安装）。运行后即可在左侧切换示例数据，或点击「导入数据」粘贴 / 选择自己的 CSV。

Debug 构建体验 DevTools：

```powershell
dotnet run --project src/AwaLens.Desktop/AwaLens.Desktop.csproj
# F12 拾取元素，Ctrl+Shift+I 开关 DevTools 面板，或加 --devtools 启动即打开
```

### 2. NativeAOT 发布 / 构建浏览器端

```powershell
# 桌面端：输出 artifacts\AwaLens.exe 与 artifacts\SHA256SUMS.txt
powershell -ExecutionPolicy Bypass -File scripts\release-desktop.ps1

# 浏览器端：发布 WASM，并把 wwwroot 部署到 gh-pages 分支
powershell -ExecutionPolicy Bypass -File scripts\deploy-browser.ps1
```

只构建、不部署浏览器端：

```powershell
dotnet publish src/AwaLens.Browser/AwaLens.Browser.csproj -c Release -o artifacts/browser
cd artifacts/browser/wwwroot
python -m http.server 8765
# 打开 http://127.0.0.1:8765/?sample=orders&tab=pivot
```

> 修改了界面文案后，先运行 `python tools/subset_font.py` 重新生成浏览器端中文字体子集（扫描源码中的全部字符，约 4–5 秒）。

### 3. 测试

```powershell
dotnet test tests/AwaLens.CoreTests/AwaLens.CoreTests.csproj -c Release
dotnet test tests/AwaLens.Tests/AwaLens.Tests.csproj -c Release
```

- **Core 测试 193 通过**：CSV 解析（引号 / 嵌入换行 / BOM / 分隔符识别 / 异常行修复 / 上限）、类型推断、列画像、质量分、洞察规则、过滤、透视（分组 / 列拆分 / 五种聚合 / TopN / 日期粒度）、CSV/JSON 导出、示例数据、建议列。
- **无头 UI 测试 16 通过**（`AwAUI.Headless` + xUnit）：真实挂载 `MainView`，覆盖首屏渲染、Tab 切换、搜索/排序/分页、筛选草稿与条件增删、透视配置与图表切换、已保存视图保存/应用/删除、导入成功与友好报错、主题与 Toast，以及**通过 `InputManager.DispatchClick` 模拟点击**打开导入弹窗、导出菜单、透视下拉与保存视图弹窗并断言后续状态。

### 4. 目录结构

```
awa-lens/
├─ src/
│  ├─ AwaLens.Core/        纯 C# 分析核心（零 UI 依赖，NativeAOT / WASM 兼容）
│  │  ├─ Contracts.cs      公共契约：LensDataset / ColumnProfile / PivotResult / FilterCondition ...
│  │  ├─ Internal/         CsvParser、DatasetBuilder、InsightsBuilder、QueryImpl、SampleCatalog ...
│  │  └─ SampleData/       orders.csv / saas.csv / weather.csv（内嵌资源）
│  ├─ AwaLens/             共享 UI（.awaui）：App、Pages/MainPage、Pages/MainView、Components/FilterBar、Components/AppIcon、LensStore、Styles/app.css
│  ├─ AwaLens.Desktop/     桌面宿主（AwAUI.Desktop.App，WinExe，支持 NativeAOT）
│  └─ AwaLens.Browser/     WebAssembly 宿主（AwAUI.Browser.App + wwwroot 启动页 / 字体子集）
├─ tests/
│  ├─ AwaLens.CoreTests/   193 条核心单元测试
│  └─ AwaLens.Tests/       16 条无头 UI 集成 / 点击测试
├─ tools/                  make_icon.py、subset_font.py、gen_samples.py、screenshot-desktop.ps1
├─ scripts/                deploy-browser.ps1、release-desktop.ps1
├─ docs/assets/            README 截图与图标
└─ .github/workflows/ci.yml
```

## 设计语言：Ledger / Night Ledger

- **浅色 · 账本纸感**：暖纸底 `#F7F4EE`、墨字 `#1B1A17`、琥珀强调 `#D97706`，辅以墨青 `#0F766E`、松绿 `#3F7D4E`、砖红 `#B94A3D`；细暖灰描边、纸质层次卡片、等宽数字（`tabular-nums`）。
- **深色 · Night Ledger**：墨黑 `#141413` 底、米白 `#F0EADF` 字、荧光琥珀 `#F0A24A`；热力格与直方图在暗色下重新调过透明度。
- **字体**：正文使用系统中文字体，数据区使用等宽字体栈；浏览器端内嵌 `Noto Sans SC` 子集（约 262 KB）保证离线中文渲染。
- **动效**：视图切换上浮 7px 淡入、洞察卡错峰出现、直方图柱从底部长出、弹窗 200 ms 缩放淡入；均尊重 `prefers-reduced-motion`。

## 技术架构

```
┌──────────────────────────── 共享 UI 层（src/AwaLens）────────────────────────────┐
│  App.cs ─▶ MainPage.cs ─▶ MainView.awaui（总览 / 数据表 / 透视 + 导入/保存弹窗）   │
│                 │                │                                              │
│                 ▼                ├─▶ FilterBar.awaui（筛选条件构建器 + 芯片）     │
│            LensStore.cs          └─▶ AppIcon.awaui（手写 SVG 图标集）             │
│      State<T> 响应式状态 + 命令面（筛选/透视/分页/视图持久化/启动参数）             │
└──────────────────────────────────────────┬──────────────────────────────────────┘
                                           │ 只读调用
                    ┌──────────────────────▼──────────────────────┐
                    │        AwaLens.Core（纯 C#，无 UI）          │
                    │ CSV 解析 → 类型推断 → 列画像 → 洞察 → 查询/透视/导出 │
                    └─────────────────────────────────────────────┘
        ▲                                         ▲
┌───────┴──────────────┐          ┌───────────────┴────────────────┐
│ src/AwaLens.Desktop  │          │ src/AwaLens.Browser            │
│ WinExe · NativeAOT   │          │ net10.0-browser · WASM         │
└──────────────────────┘          └────────────────────────────────┘
```

- **单一事实来源**：所有派生数据（筛选后的行、透视矩阵、分页切片、图表系列）都从 `LensStore` 的状态与方法计算，无副本漂移；`MainView` 只做声明式渲染。
- **响应式要点**：`.awaui` 组件内 `[State]` 字段通过生成属性驱动 UI 重绘；跨多次写入用 `Reactive.Batch` 合并；循环渲染统一稳定 `@key`；自定义 `<svg>` 仅用于静态图标，动态环形图用主题化 CSS 绘制。
- **NativeAOT / WASM 友好**：核心不使用反射 / 动态类型 / JSON 序列化器（导出 JSON 为手写格式化），UI 无运行时 XAML 解析；桌面端最终单文件 **12.12 MB**。
- **零网络**：应用不包含任何 HTTP 调用；浏览器端字体、图标、脚本全部本地打包。

### AwAUI 特性运用

- **`.awaui` 单文件组件**：`MainView.awaui`（页面与交互）、`FilterBar.awaui`、`AppIcon.awaui`；`@if` / `@foreach` / `@for` / `@key`、`@onclick`、`@oninput`、`@onpointerdown`、`[State]`、`State<T>`。
- **`AwAUI.Charts`**：`BarChart`（分组柱状 + 网格）、`LineChart`（多序列折线 + 十字准星）、`PieChart`（环形占比）全部原生矢量渲染，含自动图例与悬停 Tooltip。
- **`AwAUI.Tailwind` + CSS 变量主题**：`Styles/app.css` 以 `@import "tailwindcss"` 与 `@theme inline` 接入，再叠加自定义设计系统与响应式规则；深浅主题通过根节点 CSS 变量整组切换。
- **跨平台双端**：`AwAUI.Desktop.App` 与 `AwAUI.Browser.App` 分别作为宿主，共享同一个 `AwaLens` UI 项目与 `AwaLens.Core`；两端均已在实机 / 在线版截图验证。
- **`AwAUI.Headless`**：16 条 UI 测试真实挂载组件树，通过 `InputManager.DispatchClick` 触发点击并断言可见文本与状态。
- **`AwAUI.DevTools`**：仅 Debug 构建引用，`F12` 拾取、`Ctrl+Shift+I` 面板调试；Release / NativeAOT 自动裁剪，不增加发布体积。
- **`Platform` 统一平台服务**：`Platform.Files`（打开 / 保存对话框，`PickerStatus` 分支 + 剪贴板回退）、`Platform.Clipboard`、`Platform.Preferences`（主题 / 上次数据集 / 已保存视图）。
- **图片与图标**：`AwAUI.Svg` 静态图标 + `AwAUI.Icons.Lucide` 包在依赖中；应用图标、PWA 图标、splash 启动页与中文字体子集全部本地生成。

## 质量验证

| 项目 | 结果 |
| --- | --- |
| `dotnet build src/AwaLens/AwaLens.csproj -c Release` | 0 警告 0 错误 |
| `dotnet test tests/AwaLens.CoreTests -c Release` | **193 / 193** 通过（解析、推断、画像、洞察、过滤、透视、导出、示例） |
| `dotnet test tests/AwaLens.Tests -c Release` | **16 / 16** 通过（含 4 条真实点击链路） |
| 示例数据处理耗时 | orders（620×12）约 37 ms；saas 约 4 ms；weather 约 12 ms |
| NativeAOT 发布 | `AwaLens.exe` 12.12 MB 单文件；Windows 11 实机启动与界面截图验证通过 |
| 浏览器端 | `dotnet publish -c Release` 成功；GitHub Pages 在线版经 Headless Chrome 1440×980 截图验证（总览 / 透视 URL 直达） |
| 真实窗口交互 | 桌面端实机点击验证：Tab 切换、透视下拉选项切换（区域→渠道）、保存视图弹窗、导入弹窗、主题切换、示例切换 |

## 已知限制

- 仅支持 CSV / TSV / 分隔文本（不支持 XLSX、多表 Join、SQL 引擎）；单次导入上限 **6 MB / 10 万行**。
- 透视一次只支持 1 个行维度 × 1 个列维度 × 1 个度量，行维度只取 Top N（最大 30）。
- 自定义导入的数据只保留在当前会话内存中，不写入磁盘（隐私与体积考虑）；持久化的是主题、上次示例数据集与已保存视图配置。
- 浏览器端保存文件依赖浏览器下载；若平台不支持保存对话框会自动复制到剪贴板。
- 本次仅在 Windows 11 x64 实机与 Chrome 内核浏览器验证；macOS / Linux 桌面头未实机验证。
- Toast 轻提示需手动点击关闭（下一次提示会替换它）。

## AI 工具声明

按比赛规则如实说明：

- **AI 编程工具**：OpenCode 智能体环境 + **DeepSeek V4.1 Flash** 模型，使用多个并行子智能体分别完成：核心分析引擎与单元测试、浏览器宿主 / 图标脚本 / 部署脚本、示例数据生成；主智能体负责共享 UI、状态仓库、样式、联调与截屏验收。
- **AI 参与内容**：代码实现、测试用例、示例 CSV 的脚本生成、图标 / 字体子集 / 启动页素材、README 初稿与文案润色。
- **人工负责**：选题与产品定位、功能边界取舍、美术方向（Ledger / Night Ledger）、真实窗口与在线版验收、最终发布与投稿。
- **素材来源**：全部代码为本项目期间新写；图标与截图由本项目脚本生成；示例数据由 `tools/gen_samples.py` 自生成；未使用任何第三方受版权保护的图片 / 音频 / 数据集。

## 第三方与许可

| 组件 | 版本 / 来源 | 许可 | 用途 |
| --- | --- | --- | --- |
| AwAUI 官方包（`AwAUI`、`AwAUI.Markup`、`AwAUI.Shadcn`、`AwAUI.Tailwind`、`AwAUI.Charts`、`AwAUI.Icons.Lucide`、`AwAUI.Desktop.App`、`AwAUI.Browser.App`、`AwAUI.DevTools`、`AwAUI.Headless` 等） | 0.3.8 · <https://github.com/AwAUI/AwAUI> | 遵循 AwAUI 官方仓库许可 | 跨平台原生 UI、布局、图表、双端宿主、DevTools、无头测试 |
| Noto Sans SC（`NotoSansSC-Medium.ttf` 子集） | Google / Adobe · SIL Open Font License 1.1（全文见 `src/AwaLens.Browser/wwwroot/fonts/OFL.txt`） | OFL-1.1 | 浏览器端中文回退字体 |
| Lucide 图标风格参考 | <https://lucide.dev> · ISC | ISC | `AppIcon.awaui` 中手写 SVG 路径的造型参考 |
| xUnit / xunit.runner.visualstudio / Microsoft.NET.Test.Sdk | NuGet | Apache-2.0 / MIT | 单元测试与无头 UI 测试（仅开发期） |

完整声明见 [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md)。本项目代码以 [MIT License](LICENSE) 开源；上述第三方组件仍归各自作者所有。

## 贡献与反馈

- 问题与建议：<https://github.com/mrsealhh/awa-lens/issues>
- 更新记录：[`CHANGELOG.md`](CHANGELOG.md)
- 如果这个工具帮你省下了打开表格软件的时间，欢迎点一个 ⭐ Star。
