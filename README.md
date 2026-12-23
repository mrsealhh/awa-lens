<p align="center">
  <img src="docs/assets/icon.png" width="104" alt="AwaLens 图标" />
</p>

<h1 align="center">AwaLens · 数据透视镜</h1>

<p align="center">
  <b>把 CSV 拖进来，30 秒看懂一份数据；再把多条曲线叠起来，看清节奏、差异与重合度。</b><br/>
  用纯 C# + AwAUI 打造的本地优先数据分析台：自动体检、自动洞察、零代码透视、多指标趋势与多时段叠加，数据全程不离开你的设备。
</p>

<p align="center">
  <img alt=".NET" src="https://img.shields.io/badge/.NET-10%20%2F%20C%2314-512bd4?style=flat-square" />
  <img alt="AwAUI" src="https://img.shields.io/badge/AwAUI-0.3.8-1b6fc9?style=flat-square" />
  <img alt="platform" src="https://img.shields.io/badge/platform-Desktop%20%7C%20WebAssembly-0f766e?style=flat-square" />
  <img alt="tests" src="https://img.shields.io/badge/tests-325%20core%20%2B%20101%20UI-22a06b?style=flat-square" />
  <img alt="NativeAOT" src="https://img.shields.io/badge/NativeAOT-19.82%20MB-d97706?style=flat-square" />
  <img alt="license" src="https://img.shields.io/badge/license-MIT-f0a24a?style=flat-square" />
</p>

> 🌐 **在线试玩（免安装，数据只在你的浏览器里处理）**：<https://mrsealhh.github.io/awa-lens/>
> 📈 **在线直看趋势对比**：<https://mrsealhh.github.io/awa-lens/?sample=live&tab=trend&trendDays=1&light=1>
> ⬇️ **Windows 便携版（NativeAOT 单文件，约 19.8 MB，免安装）**：<https://github.com/mrsealhh/awa-lens/releases/latest/download/AwaLens.exe>
> 🏆 参赛作品 · **AwAUI 24 小时 AI 造物赛**（2026-12-23 ~ 12-24）· 当前 **v1.2.2**

![AwaLens 桌面端 · 总览（数据体检报告）](docs/assets/screenshot-overview-light.png)

## 这是什么

**AwaLens** 是一款本地优先、离线可用的 CSV / TSV / Excel 数据分析、透视与时间序列对比工具。把任意一份带表头的 CSV、TSV、XLSX 或 XLS 粘贴 / 选择进来，它会立刻完成：

1. **自动体检** —— 识别列类型（整数 / 小数 / 日期时间 / 布尔 / 文本）、缺失率、唯一值、Top 高频值、12 桶分布直方图、重复行，并给出 0–100 的数据质量分；
2. **自动洞察** —— 用确定性规则引擎直接说出「华东贡献了 42% 的销售额」「3 月销售额较 2 月下降 25%」「单价有 12 个离群值」这类结论，而不是丢给你一张空表格；
3. **零代码透视** —— 行维度 × 列维度 × 度量 × 聚合（求和 / 平均 / 计数 / 最小 / 最大）自由组合，热力着色透视表 + 柱状 / 折线 / 环形图实时联动；
4. **趋势对比（v1.1 新增）** —— 选一列作为时间 X 轴、任意多个数值列作为 Y 轴画线；支持**归一化曲线看形态**、**桶内聚合**、**随缩放自动细化的 LOD 粒度（分钟 / 小时 / 天 / 周 / 月）**、**滚轮 / 放大缩小与左右平移按钮 / 快捷时间范围 / 双击重置** 的完整 ZOOM 体验；还能把**同一活动 / 节日的多个时段叠加对齐**（相对位置 / 同钟点·同历日 / 同月份），并用「**形态重合度 + Pearson 相关系数**」量化每对曲线是同频还是背离；
5. **筛选、搜索与导出** —— 按列构建条件筛选（AND 组合），数据表支持排序、全列搜索与分页；筛选后的原始数据或透视结果可一键导出 CSV / JSON / TSV。

它不是静态效果图，也不是 WebView 套壳：同一份 **纯 C# 共享 UI 核心** 同时驱动 **Windows 桌面端（NativeAOT 单文件）** 与 **浏览器端（WebAssembly）**，两边功能一致、界面一致。所有解析、统计、图表都在本地完成，**不上传任何数据**；唯一的对外网络访问是 v1.2 的「检查更新 / 获取 GitHub 星标数」（可在「关于与更新」关闭自动检查，分析过程本身零网络请求）。

### v1.2.2 重点更新（已保存视图 + 趋势区间修复）

- **已保存视图可切回导入数据集**：导入数据集获得唯一会话 ID（`custom-<8位十六进制>`）并保留在会话内缓存（最近 6 份）；点击已保存视图会恢复其导入数据集、页签、筛选、透视 / 趋势配置；旧版 `DatasetId=custom` 的视图按列匹配兼容；数据集已不在会话时给出「请重新导入原文件后再应用」的明确提示（不再误报「与当前数据集不匹配」）。
- **清理筛选器残留草稿**：切换示例 / 导入数据集 / 应用其他数据集视图时同步清空筛选构建器的列 / 值草稿，不再出现天气数据下仍显示「销售额」的情况。
- **趋势快捷日期区间修复**：`TrendQuickRange` 统一走单一 `Reactive.Batch` 入口（窗口 + 选中状态一次更新、只重算 / 渲染一次）；区间覆盖全部数据时（如 live 3 天点「近 90 天」）被点击芯片仍正确高亮；重复点击同一芯片不重复计算；缩放 / 平移 / 滚轮 / 粒度 / 模式切换均清零快捷选中态；120,000 行 × 4 列 × 3 指标实测 5 次真实点击总耗时 < 1.2 s。
- **新增测试 11 条**：`SavedViewFixTests` 6 条（导入视图恢复、多导入独立缓存、旧版 custom 兼容与清晰提示、示例视图切换、草稿重置、真实 UI 点击）+ `TrendQuickRangeFixTests` 5 条（天气 905 行真实点击 90/30/7/1/全部、live 全覆盖选中、重复点击不重算、各交互清零、120k 行性能与 active 状态）。

### v1.2.1 重点更新（超大样本自适应）

- **字段画像上限 + 滚动**：总览页字段画像默认展示前 15 张卡片，区域限高 560px 纵向滚动，可每次「再显示 15 列」最多渲染 60 张；超过 60 列提示其余列可在数据表 / 导出中查看，切换数据集自动收敛。
- **透视列维度硬上限**：Core 对列维度限制最多 24 列（非日期按聚合值 Top 24、日期按时间前 24 列），新增 `PivotResult.TruncatedColumns` 并在透视备注说明折叠数量；避免上万个列键造成结果矩阵内存与渲染爆炸。
- **图表元素上限**：柱状 / 折线最多 8 个系列、12 个分类；环形图保留前 8 个正值切片，其余合并为「其他」；图注写明截断数量，透视表仍展示全部 Top N 行与 24 列。
- **滚动条适配**：透视表限高 520px 双向滚动 + 表头吸附；数据表 50 行分页限高 560px 内部滚动 + 表头吸附；筛选芯片最多 3 行纵向滚动；趋势指标芯片单行横向滚动；趋势图例 72px、形态重合度卡片 440px 滚动；侧栏 / 主内容 / 弹层统一细滚动条样式。

### v1.2 重点更新（产品化冲刺）

- **自动检测更新 + 更新中心**：启动约 3 秒后静默检查 GitHub Releases 最新版本（可在「关于与更新」关闭自动检查）；发现新版本时左下角版本号出现提示点并弹出轻提示。更新中心展示最新 Release 说明、GitHub 星标与项目链接；桌面发布版支持 **应用内下载 → SHA-256 校验 → 后台替换助手（等待退出 / 备份 / 替换 / 复验 / 失败回滚 / 重启）**，支持「跳过此版本 / 取消跳过」；浏览器端与开发构建自动引导前往 Release 页面。
- **产品推广入口**：侧栏底部常驻「★ Star 支持」与在线版 / 项目主页入口；「关于与更新」弹窗展示 AwaLens 与 AwAUI 的 GitHub 星标数，并提供「Star 本项目 / 在线版 / AwAUI 框架」直达按钮。
- **Excel 导入（XLSX / XLS）**：导入入口升级为统一文件导入，支持 `.csv / .tsv / .xlsx / .xls`。纯 C# 实现 OOXML 解析（共享字符串、内联字符串、公式缓存值、合并单元格、稀疏列、1900/1904 日期系统、内置与自定义日期样式、隐藏表与首可见表、非标准工作簿路径）与 OLE2/CFB + BIFF8 `.xls` 解析（SST + CONTINUE、RK/MULRK、FORMULA 缓存值、日期样式、加密 / BIFF5 友好提示）。**零新增第三方依赖**，NativeAOT 与 WASM 均可用。
- **保存视图与数据入口优化**：任意页签均可通过顶栏书签按钮、侧栏「已保存视图 +」或空态提示保存当前视图；保存视图现在同时记录**趋势对比配置**（模式 / 时间列 / 指标 / 粒度 / 聚合 / 归一化 / 时段 / 对齐 / 缩放）；总览页新增「导入我的 CSV / Excel」主入口，导入弹窗明确列出 CSV / TSV / XLSX / XLS 与 Excel 首表规则。
- **性能可见**：总览页展示「解析 xx ms」，透视与趋势页展示最近一次「计算 x ms」，导入 Toast 同步显示耗时；120,000 行 CSV 与 2,000 行 XLSX 性能均有自动化用例（XLSX 2,000 行 < 2 s 门禁）。

### v1.1 重点更新

- **趋势对比页**：多指标同轴 / 多时段叠加 双模式；最多 8 条指标线、4 个对比时段；聚合支持求和 / 平均 / 计数 / 最小 / 最大；归一化支持原始值 / 0–100 归一化 / Z-Score；曲线重合度卡片（0–100% + r 值 + 形态判断 + 综合同步指数）。
- **ZOOM 细节分析**：选中「最近 1 天」后，3 天分钟级流水自动从「按小时 72 点」细化到「按分钟 1440 点」，促销时段的小时级尖峰与分钟级抖动都能看清；`TimeSeriesSource` 只解析一次、按时间窗二分查找后分桶，12 万行 × 4 列解析 + 建源 + 查询 + 时段对齐实测约 **610 ms**。
- **新增第 4 个内置示例 `live`**：门店流水 · 分钟级明细（2025-06-18 ~ 06-20，4,320 行 × 5 列），3 天分钟级销售额 / 客流量 / 客单价 / 促销标识，含 618 大促与周末脉冲，直接用来体验缩放与时段对比。
- **桌面端中文渲染修复**：Windows 桌面端内嵌 Noto Sans SC Medium 字体子集（含 GB2312 全部 6763 个汉字，2.18 MB）+ `TextAntialiasingMode.Auto`，小字号中文不再回退到系统常规字重发虚，与网页端清晰度一致（见[桌面端中文渲染修复](#桌面端中文渲染修复)）。
- **导入上限提升**：16 MB / 20 万行（原 6 MB / 10 万行）；日期解析扩展到分钟 / 秒 / 毫秒精度及常见中英文日期时间写法；数值解析容忍千分位逗号与 `¥ ￥ $` 前缀。

## 为什么是它

| 日常痛点 | AwaLens 的答案 |
| --- | --- |
| 打开几万行 CSV 要等 Excel 转圈；表格软件透视表门槛高 | 纯 C# 解析 + 线性扫描，12 万行 × 4 列解析约 0.5 s；透视是三个下拉框的事 |
| 在线分析工具要求上传文件，业务数据不敢给 | 本地优先：桌面端离线可用，浏览器端只在内存中解析，分析过程零网络请求（仅检查更新时访问 GitHub API，可关闭） |
| 拿到一份脏数据不知道从哪看起 | 体检报告：质量分、逐列画像直方图、缺失 / 重复 / 混合类型 / 离群值自动点名 |
| 图表工具与表格工具来回倒腾 | 总览、数据表、透视分析、趋势对比同屏切换；筛选同时作用于表格、透视、趋势、图表与导出 |
| 「去年大促和今年大促的每小时曲线像不像？哪个环节节奏不同？」 | 时段叠加 + 相对位置 / 同钟点对齐 + 归一化 + 重合度 / r 值；缩放后可逐分钟核对尖峰 |
| 小工具界面粗糙、中文小字发虚 | 「账本纸感 / Night Ledger」双主题、等宽数字排版、内嵌 Noto Sans SC Medium 字体，桌面与网页同样清晰 |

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

### 趋势对比（v1.1 新增）

| 多指标同轴 · 分钟级示例按小时聚合（归一化 0–100） | 缩放到「近 1 天」→ 自动细化到按分钟 1440 点 |
| --- | --- |
| ![趋势对比 - 多指标](docs/assets/screenshot-trend-light.png) | ![趋势对比 - 分钟缩放](docs/assets/screenshot-trend-zoom-light.png) |

| 时段叠加 · 两个 36 小时时段对齐（相对位置 / 同钟点） | 浏览器在线版 · 趋势对比（`?tab=trend&trendDays=1`） |
| --- | --- |
| ![时段叠加](docs/assets/screenshot-trend-periods-light.png) | ![浏览器趋势](docs/assets/screenshot-browser-trend.png) |

> 趋势页读法：左侧大盘底的曲线在「综合重合度 99% · 平均相关系数 +1.00」下说明销售额与客流量几乎同频；切到「时段叠加」后两段 36 小时曲线重合度只有 55%（r = -0.19），一眼看出两天节奏相反，再点「近 1 天」+ 缩放即可检查 618 大促与周末脉冲的分钟级差异。

### 浏览器端（WebAssembly · GitHub Pages 在线版）

| 总览（实时在线版） | 透视分析（URL 直达 `?tab=pivot`） |
| --- | --- |
| ![浏览器总览](docs/assets/screenshot-browser-overview.png) | ![浏览器透视](docs/assets/screenshot-browser-pivot.png) |

> 浏览器端与桌面端共用 100% 相同的 `AwaLens` UI 项目与 `AwaLens.Core` 分析核心，仅宿主入口不同；字体子集（约 303 KB，992 字符）离线内置。

### 产品化界面（v1.2）

| 导入 CSV / Excel 弹窗（统一文件入口） | 关于与更新（v1.2.1 已是最新 + GitHub Star 推广） |
| --- | --- |
| ![导入弹窗](docs/assets/screenshot-import-modal.png) | ![关于与更新](docs/assets/screenshot-update-center.png) |

| 自动更新：v1.2.0 实测检测到 v1.2.1（应用内下载 → SHA-256 校验 → 重启更新） | 更新完成：同一 exe 已升级为 v1.2.1（版本 1.2.1.0，SHA-256 与 Release 一致） |
| --- | --- |
| ![发现新版本](docs/assets/screenshot-update-available.png) | ![更新后重启](docs/assets/screenshot-updated-restarted.png) |

## 桌面端中文渲染修复

**现象（v1.0）**：Windows 桌面端 11–12px 的辅助文字（如「620 行 · 12 列 · 零售」「平均缺失 1.5%」）看上去发虚、发灰，而同一界面在浏览器端清晰锐利。

**原因**：两个平台用的实际字重不同。网页端内置了 `Noto Sans SC Medium` 作为回退字体，桌面端没有注册该字体，小字号中文回退到系统默认的 Microsoft YaHei Regular；在 125% DPI 缩放下细笔画被灰阶抗锯齿摊薄，看上去发虚。

**修复**：
1. `tools/subset_font.py` 现在同时生成两份子集：
   - 浏览器端：仅界面文案 + 示例数据 + 常用符号（约 303 KB）；
   - 桌面端：额外并入 **GB2312 全部 6763 个汉字**（共 6966 字符 / 7391 字形 / 2.18 MB），用户导入的中文 CSV 数据也用同一字体渲染；缺字自动回退系统字体。
2. 桌面入口以 `EmbeddedResource` 内嵌字体，并在 `AwAppBuilder` 启动时 `ConfigureFonts(fonts => fonts.Register(FontSource.FromMemory(...)))` 注册为 `Noto Sans SC`；CSS 字体栈首项即为 `"Noto Sans SC"`，Windows / macOS / Linux 桌面端都会优先命中。
3. `Application.ConfigureMainWindow` 增加 `options.TextAntialiasing = TextAntialiasingMode.Auto`，让平台选择最清晰的字形抗锯齿策略（Windows 走 ClearType）。

**验证**：Windows 11 @125% DPI 实测截图，桌面端 11–12px 辅助文字的字重、对比度、清晰度与浏览器端一致（上表全部桌面截图为修复后重新采集）；AOT 体积从 12.12 MB → 14.71 MB（v1.1 加入字体）→ 19.79 MB（v1.2 加入 Excel 解析、更新与推广模块）→ 19.81 MB（v1.2.1 超大样本自适应）→ 19.82 MB（v1.2.2 视图恢复与趋势区间修复）。其他平台说明：macOS / Linux 桌面宿主共用同一 `ConfigureFonts` 路径，理论上同样命中内嵌字体，但本次未在实机验证；浏览器端原本就使用同一份 Noto Sans SC Medium，无变化。

## 功能一览

- **导入**：内置 4 套示例数据（电商订单 / SaaS 订阅月报 / 城市气温 / 门店分钟级流水）；支持选择本地文件（**CSV / TSV / XLSX / XLS**，Excel 默认读取首个可见工作表并保留日期格式，加密 / BIFF5 等不支持的 XLS 给出中文提示）或直接粘贴 CSV / TSV 文本；自动识别分隔符（`,` `Tab` `;` `|`）、BOM、双引号转义与字段内换行；列数不齐的行会被修复并计入解析提示；上限 **16 MB / 20 万行**，超出或空内容给出中文错误提示。
- **总览**：标题与数据集元信息、数据质量环形分（0–100 与「优秀 / 良好 / 一般 / 需清洗」）、自动洞察卡片（最多 5 条，含趋势、集中度、离群值、相关性、数据质量）、每列画像卡片（类型徽章、直方图、范围、统计、唯一值、缺失、质量标记），点列卡片上的筛选图标可直接跳到数据表并预选该列。
- **数据表**：任意列升降序排序（数值按数值、日期按时间、缺失值永远置后）、全列关键字搜索、每页 50 行分页、等宽数字右对齐、缺失显示为 `—`。
- **筛选**：列 + 运算符 + 值构建条件，运算符随列类型自适应；条件芯片可单个移除或全部清空；同时作用于数据表、透视表、趋势对比、图表与 CSV 导出。
- **透视分析**：1 个行维度 + 可选 1 个列维度 + 1 个度量 + 5 种聚合；日期列支持按日 / 按周 / 按月粒度；行维度按合计取 Top N（5–30 可调）；热力着色透视表含行 / 列 / 总计；图表支持柱状、折线、环形三种视图。
- **趋势对比（新）**：
  - 模式一「**多指标同轴**」：时间列（任意日期 / 日期时间列）+ 多选数值指标（最多 8 条线）+ 粒度（自动 / 分钟 / 小时 / 天 / 周 / 月）+ 桶内聚合（求和 / 平均 / 计数 / 最小 / 最大）。
  - 模式二「**时段叠加**」：一个度量 + 最多 4 个可编辑时段（起止文本；只写日期时结束日期包含全天，带 `HH:mm` 可精确到分钟）+ 对齐方式（相对位置第 N 个桶 / 同钟点 0–23 时 / 同历日月-日 / 同月份 1–12 月）。
  - **LOD 自动粒度**：从数据最小时间间隔推导最细自然粒度；窗口内桶数超过上限自动粗化，缩放到更短时间窗时自动细化回分钟 / 小时。例如 3 天分钟级流水全览按小时（72 点），「近 1 天」按分钟（1440 点）。
  - **缩放与平移**：`＋ / − / ← / → / 重置` 按钮、快捷范围「全部 / 近 90 天 / 近 30 天 / 近 7 天 / 近 1 天」、图表上滚轮缩放（已阻止页面跟随滚动）、双击图表重置、图表下方**视窗条**（实时显示当前视窗位置与宽度）。
  - **形态对比**：原始值 / 归一化 0–100 / Z-Score 三种展示变换；两两曲线计算 **重合度 0–100%**（去量纲后形态贴合度）与 **Pearson r**；给出「高度重合 / 较为同步 / 部分相似 / 走势分化 / 反向背离」判断、综合同步度与平均 r。
  - **曲线图例**：自绘紧凑图例，每条线显示名称、原始量纲的均值与区间；图表支持悬停 Tooltip 与十字准星。
- **导出**：当前筛选后的数据表导出 CSV；透视结果导出 CSV / JSON；复制透视表 TSV 可直接粘贴进 Excel / 飞书表格。桌面端优先使用系统保存对话框，不可用时自动回退到剪贴板。
- **已保存视图**：把当前数据集、筛选条件、透视配置与图表类型保存为命名视图，侧栏一键恢复；通过 `Platform.Preferences` 持久化，重启后仍在。
- **主题与细节**：浅色「账本纸感」/ 深色「Night Ledger」实时切换并记忆；入场与图表动效；`prefers-reduced-motion` 下关闭动画；窄屏（≤ 980px）隐藏侧栏、卡片降列。
- **分享链接（浏览器端）**：`?sample=live&tab=trend&trendMode=periods&trendDays=1&trendNormalize=minmax&trendAlign=clock&light=1` 直达指定数据集 / 页签 / 图表 / 趋势模式与缩放；另支持 `sample` / `tab=overview|table|pivot|trend` / `chart=bar|line|pie` / `topn` / `dark=1|light=1`。
- **桌面端启动参数**：`--sample orders|saas|weather|live`、`--tab overview|table|pivot|trend`、`--chart bar|line|pie`、`--trend-mode metrics|periods`、`--trend-grain auto|minute|hour|day|week|month`、`--trend-normalize raw|minmax|zscore`、`--trend-align relative|clock`、`--trend-days N`、`--dark` / `--light`、`--topn N`；Debug 构建支持 F12 DevTools。

### 四个内置示例（数据均为自生成，故意带“脏数据”或业务脉冲）

| ID | 数据集 | 规模 | 质量分 | 典型洞察 / 特点 |
| --- | --- | --- | --- | --- |
| `orders` | 电商订单 · 区域销售（2025 上半年） | 620 行 × 12 列 | 85 良好 | 备注缺失 18%，另有 6 行重复；3 月销售额较 2 月下降 25%；华东贡献了 42% 的销售额；单价有 12 个离群值 |
| `saas` | SaaS 订阅 · 区域月报 | 72 行 × 9 列 | 90 优秀 | NPS 存在缺失；4 月 MRR 较 3 月下降 14%；旗舰版贡献了 51% 的 MRR；工单数有 10 个离群值；工单数与首响分钟高度相关 (r=0.99) |
| `weather` | 城市气温 · 2025 上半年 | 905 行 × 8 列 | 92 优秀 | 空气质量缺失 7.6%；3 月最高温较 2 月增长 86%；广州贡献了 29% 的最高温；降水量有 108 个离群值；最低温与最高温高度相关 (r=0.96) |
| `live` | 门店流水 · 分钟级明细（2025-06-18 ~ 06-20） | 4,320 行 × 5 列 | 91 优秀 | 618 大促 + 周末分钟级流水：`时间,销售额,客流量,客单价,促销标识`；销售额与客流量相关系数 0.99+，含大促 / 周末脉冲，专为趋势缩放与时段叠加设计 |

示例数据由 [`tools/gen_samples.py`](tools/gen_samples.py) 固定种子生成，可复现（前 3 个 CSV 与 v1.0 字节一致）。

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

也可以直接下载发布版：[`AwaLens.exe`](https://github.com/mrsealhh/awa-lens/releases/latest/download/AwaLens.exe)（NativeAOT 单文件，约 19.8 MB，免安装）。运行后即可在左侧切换 4 个示例数据，或点击「导入数据」/ 总览页「导入我的 CSV / Excel」选择 CSV、TSV、XLSX、XLS 文件或粘贴文本；顶部「趋势对比」页签体验多指标与时段叠加；左下角「v1.2.0」打开「关于与更新」（启动 3 秒后也会自动静默检查更新）。

Debug 构建体验 DevTools：

```powershell
dotnet run --project src/AwaLens.Desktop/AwaLens.Desktop.csproj
# F12 拾取元素，Ctrl+Shift+I 开关 DevTools 面板，或加 --devtools 启动即打开
# 快捷直达趋势：--sample live --tab trend --trend-days 1 --light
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
# 打开 http://127.0.0.1:8765/?sample=live&tab=trend&trendDays=1
```

> 修改了界面文案后，先运行 `python tools/subset_font.py` 重新生成两份中文字体子集（浏览器端 + 桌面端 GB2312，约 4–8 秒）；`tools/subset_font.py --target desktop` 可只重建桌面字体。Excel 回归夹具由 `python tools/gen_workbook_fixtures.py` 生成（`tests/AwaLens.CoreTests/Fixtures/`）。

### 3. 测试

```powershell
dotnet test tests/AwaLens.CoreTests/AwaLens.CoreTests.csproj -c Release
dotnet test tests/AwaLens.Tests/AwaLens.Tests.csproj -c Release
```

- **Core 测试 325 通过**：CSV 解析、类型推断、列画像、质量分、洞察、过滤、透视、导出、示例数据、时间序列 74 项、性能（12 万行 × 4 列 ≈ 610 ms）；v1.2 新增 **Excel 导入 52 项**（含 21 份真实 `.xlsx / .xls` 夹具）：格式识别（含改扩展名）、CSV/TSV 解码、XLSX 类型 / 共享与内联字符串 / 公式缓存 / 稀疏列 / 合并单元格 / 自定义日期样式 / 1900 与 1904 日期系统 / 多表与隐藏表 / 非标准工作簿路径 / 空表 · 损坏 · 缺 workbook 错误、XLS CFB + BIFF8（mini-stream、SST + CONTINUE 长字符串、RK/MULRK、FORMULA 数值/字符串/布尔缓存、日期格式、多表与隐藏表、BIFF5/加密友好提示）、端到端质量分与 2,000 行 XLSX 性能门禁。
- **无头 UI 测试 101 通过**（`AwAUI.Headless` + xUnit）：原有 16 条基础交互 + 7 条趋势对比 + 9 条产品化（性能展示、`ImportBytes` CSV / 真实 XLSX 解析、含趋势配置的保存视图、顶栏 / 侧栏保存入口、导入弹窗格式文案、关于与更新弹窗、GitHub 假数据检查 / 跳过 / 取消跳过）+ **52 条更新服务测试**（SemVer 比较、跳过版本、自动检查、API 403/500/坏 JSON、HTTPS 与域名校验、大小上限、digest 与 SHA256SUMS 校验、下载进度、安装成功 / 失败、推广星标解析与缓存、异常不抛出）+ **6 条超大样本自适应测试**（字段画像 15→60 分页与收起、数据表 50 行滚动容器、透视 24 列折叠与图表 8 系列 / 12 分类 / 环形图合并「其他」提示、24 列边界、趋势滚动容器、筛选芯片区域）+ v1.2.2 新增 **11 条回归测试**：已保存导入视图切回 / 多导入独立缓存 / 旧版 custom 兼容与提示 / 数据集切换草稿重置 / 真实点击视图恢复（6 条），趋势快捷区间天气 905 行真实点击 90→30→7→1→全部 / live 全覆盖选中 / 重复点击不重算 / 缩放清零 / 120k 行性能与 active 状态（5 条）。

### 4. 目录结构

```
awa-lens/
├─ src/
│  ├─ AwaLens.Core/             纯 C# 分析核心（零 UI 依赖，NativeAOT / WASM 兼容）
│  │  ├─ Contracts.cs / TimeSeriesContracts.cs / LensWorkbook.cs  公共契约
│  │  ├─ Internal/              CsvParser、DatasetBuilder、InsightsBuilder、QueryImpl、
│  │  │                         SampleCatalog、TimeSeriesImpl、TimeSeriesMathImpl、CellParsers、
│  │  │                         WorkbookXlsx、WorkbookCfb、WorkbookXls* ...
│  │  └─ SampleData/            orders / saas / weather / live 四份内嵌 CSV
│  ├─ AwaLens/                  共享 UI（.awaui）：App、Pages/MainPage、Pages/MainView、
│  │  │                         Components/FilterBar、Components/AppIcon、LensStore(.Trend)、Styles/app.css、
│  │  │                         UpdateHost + Updates/（UpdateService、状态模型、安装器接口）
│  ├─ AwaLens.Desktop/          桌面宿主（WinExe，支持 NativeAOT；Assets/NotoSansSC-Medium.ttf 内嵌字体；
│  │                            Updates/DesktopUpdateInstaller.cs PowerShell 替换助手）
│  └─ AwaLens.Browser/          WebAssembly 宿主（AwAUI.Browser.App + wwwroot 启动页 / 字体子集）
├─ tests/
│  ├─ AwaLens.CoreTests/        325 条核心单元 / 性能测试（TimeSeriesTests、Workbook*Tests、PivotAdaptiveTests、Fixtures/）
│  └─ AwaLens.Tests/            101 条无头 UI / 更新服务 / 自适应 / 回归测试（MainViewTests、TrendTests、ProductTests、UpdateServiceTests、AdaptiveTests、SavedViewFixTests、TrendQuickRangeFixTests）
├─ tools/                       make_icon.py、subset_font.py（双端字体）、gen_samples.py、screenshot-desktop.ps1
├─ scripts/                     deploy-browser.ps1、release-desktop.ps1
├─ docs/assets/                 README 截图与图标
└─ .github/workflows/ci.yml
```

## 设计语言：Ledger / Night Ledger

- **浅色 · 账本纸感**：暖纸底 `#F7F4EE`、墨字 `#1B1A17`、琥珀强调 `#D97706`，辅以墨青 `#0F766E`、松绿 `#3F7D4E`、砖红 `#B94A3D`；细暖灰描边、纸质层次卡片、等宽数字（`tabular-nums`）。
- **深色 · Night Ledger**：墨黑 `#141413` 底、米白 `#F0EADF` 字、荧光琥珀 `#F0A24A`；热力格、直方图、趋势线与重合度条在暗色下单独调过透明度。
- **字体**：正文与数据区统一 `Noto Sans SC Medium`（桌面内嵌 GB2312 全集子集 / 浏览器内嵌界面子集），数字区叠加 `Cascadia Mono·Consolas` 等宽字体栈；两端口径一致。
- **动效**：视图切换上浮 7px 淡入、洞察卡错峰出现、直方图柱从底部长出、弹窗 200 ms 缩放淡入；均尊重 `prefers-reduced-motion`。

## 技术架构

```
┌──────────────────────────── 共享 UI 层（src/AwaLens）────────────────────────────┐
│  App.cs ─▶ MainPage.cs ─▶ MainView.awaui（总览 / 数据表 / 透视 / 趋势对比 + 弹窗）   │
│                 │                ├─▶ FilterBar.awaui（筛选条件构建器 + 芯片）       │
│            LensStore.cs          └─▶ AppIcon.awaui（手写 SVG 图标集）               │
│      + LensStore.Trend.cs                                                         │
│      State<T> 响应式状态 + 命令面（筛选/透视/趋势/缩放/分页/视图持久化/启动参数）    │
└──────────────────────────────────────────┬──────────────────────────────────────┘
                                           │ 只读调用
                    ┌──────────────────────▼──────────────────────┐
                    │        AwaLens.Core（纯 C#，无 UI）          │
                    │ CSV → 类型推断 → 画像 → 洞察 → 查询/透视/导出  │
                    │ TimeSeriesSource：时间解析 → 排序 → 窗口分桶  │
                    │   → 自动粒度 LOD → 聚合 → 时段对齐           │
                    │ TimeSeriesMath：归一化 / Pearson / 重合度     │
                    └─────────────────────────────────────────────┘
        ▲                                         ▲
┌───────┴──────────────┐          ┌───────────────┴────────────────┐
│ src/AwaLens.Desktop  │          │ src/AwaLens.Browser            │
│ WinExe · NativeAOT   │          │ net10.0-browser · WASM         │
│ 内嵌 Noto Sans SC    │          │ 内嵌 Noto Sans SC 子集          │
└──────────────────────┘          └────────────────────────────────┘
```

- **单一事实来源**：筛选后的行、透视矩阵、分页切片、趋势快照与图表系列都由 `LensStore` 状态与方法计算；`MainView` 只做声明式渲染。
- **趋势引擎**：`TimeSeriesSource.TryBuild` 一次解析时间列与数值列并排序存为平行数组；`Query` 二分定位窗口 → 选粒度（Auto 从最小时间步推导最细粒度，再按桶数上限自动粗化）→ 连续桶聚合；`ComparePeriods` 用同一套分桶对每个时段做相对位置或按自然相位（时 / 月-日 / 月）重分桶；所有重合度基于去量纲形态，量纲不同的指标也能比较。
- **响应式要点**：`.awaui` 组件内 `[State]` 字段通过生成属性驱动重绘（注意使用生成的 PascalCase 属性而不是下划线字段）；跨多次写入用 `Reactive.Batch` 合并；循环渲染统一稳定 `@key`；图表数据按视窗切片，避免整表重建。
- **NativeAOT / WASM 友好**：核心不使用反射 / 动态类型 / JSON 序列化器（导出 JSON 为手写格式化），UI 无运行时 XAML 解析；Excel 解析、时间序列、更新状态机全部纯 BCL 实现；桌面端最终单文件 **19.82 MB**（含 2.18 MB 字体 + 工作簿 / 更新模块 + 自适应上限）。
- **更新链路**：`Updates/UpdateService.cs`（共享状态机：检查 / 跳过 / 下载 / 校验 / 安装）+ `IUpdateInstaller` 平台接口；桌面端 `DesktopUpdateInstaller` 生成纯 ASCII PowerShell 替换助手；浏览器端 `null` 安装器只做检查与引导。更新检查直连 GitHub API，未配置 `UpdateHost` 的 Headless 测试不发起任何网络请求。
- **零网络**：应用不包含任何 HTTP 调用；浏览器端字体、图标、脚本全部本地打包。

### AwAUI 特性运用

- **`.awaui` 单文件组件**：`MainView.awaui`（页面与交互）、`FilterBar.awaui`、`AppIcon.awaui`；`@if` / `@foreach` / `@for` / `@key`、`@onclick`、`@oninput`、`@onwheel`、`@ondblclick`、`[State]`、`State<T>` AwAUI.Charts`**：`BarChart`（分组柱状 + 网格）、`LineChart`（多序列折线 + 十字准星 + Tooltip + `MaxRenderPoints` 抽稀）、`PieChart`（环形占比）全部原生矢量渲染；趋势页用同一 `LineChart` 动态切换 1–8 条序列与视窗切片。
- **`AwAUI.Tailwind` + CSS 变量主题**：`Styles/app.css` 以 `@import "tailwindcss"` 与 `@theme inline` 接入，自定义设计系统与响应式规则；深浅主题通过根节点 CSS 变量整组切换。
- **字体 API**：`AwAppBuilder.ConfigureFonts(fonts => fonts.Register(FontSource.FromMemory(...)))`（桌面）+ 浏览器 `UseFallbackFont`，双端统一字体；`TextAntialiasingMode.Auto`。
- **跨平台双端**：`AwAUI.Desktop.App` 与 `AwAUI.Browser.App` 分别作为宿主，共享同一个 `AwaLens` UI 项目与 `AwaLens.Core`；两端均已在实机 / 在线版截图验证。
- **`AwAUI.Headless`**：101 条 UI / 更新服务 / 自适应 / 回归测试真实挂载组件树，通过 `InputManager.DispatchClick` 触发点击并断言可见文本与状态；更新服务通过假 `HttpMessageHandler` 与假安装器完成全链路测试。
- **`AwAUI.DevTools`**：仅 Debug 构建引用，`F12` 拾取、`Ctrl+Shift+I` 面板调试；Release / NativeAOT 自动裁剪，不增加发布体积。
- **`Platform` 统一平台服务**：`Platform.Files`（打开 / 保存对话框、`PickerStatus` 分支 + 剪贴板回退）、`Platform.Clipboard`、`Platform.Preferences`（主题 / 上次数据集 / 已保存视图）。
- **事件细节**：趋势图滚轮缩放调用 `WheelEvent.PreventDefault()` 避免页面被一起滚走；双击重置通过 `@ondblclick`；平移使用工具条按钮调用 `TrendPanLeft / TrendPanRight`。

## 质量验证

| 项目 | 结果 |
| --- | --- |
| `dotnet build src/AwaLens/AwaLens.csproj -c Release` | 0 警告 0 错误 |
| `dotnet test tests/AwaLens.CoreTests -c Release` | **325 / 325** 通过（+52 Excel 导入、+5 透视自适应） |
| `dotnet test tests/AwaLens.Tests -c Release` | **101 / 101** 通过（主界面 / 趋势 / 产品化 / 更新服务 52 / 自适应 6 / v1.2.2 回归 11） |
| 12 万行 × 4 列性能用例 | Parse 486 ms + TryBuild 113 ms + Auto Query 7 ms + ComparePeriods 3 ms ≈ **610 ms** |
| live 示例加载 | 约 51 ms（4,320 行分钟级） |
| NativeAOT 发布 | `AwaLens.exe` **19.82 MB**（20,782,592 bytes）单文件；Windows 11 实机启动、导入弹窗、关于与更新弹窗与截图验证通过；实机验证趋势「近 90 天」在 live 全覆盖时正确高亮 |
| 浏览器端 | GitHub Pages 在线版经 Headless Chrome 1440×1040 验证：总览 / 透视 / 趋势（`?tab=trend&trendDays=1`）URL 直达；字体与桌面端同样清晰 |
| 真实窗口交互 | 桌面端实机点击验证：4 页签切换、透视下拉、保存视图 / 导入弹窗、示例切换、主题切换、趋势页「近 1 天」快捷缩放（小时→分钟细化）、滚轮缩放且页面不跟随滚动、**关于与更新**自动检查 GitHub Release 成功（展示最新 Release 说明与 AwaLens / AwAUI 星标数）；**真实自动更新链路验证**：从 GitHub Release v1.2.0 启动 → 检测到 v1.2.1 → 应用内下载并 SHA-256 校验 → 点击「立即重启更新」→ 替换助手完成备份 / 替换 / 复验 / 重启，升级后 exe 文件版本 1.2.1.0 且 SHA-256 与 v1.2.1 Release 资产一致 |

## 已知限制

- **数据格式**：支持 CSV / TSV / XLSX / XLS；不支持 XLSB、多表 Join、SQL 引擎；单次导入上限 **16 MB / 20 万行**（Excel 单元格上限 30 万、单条目解压上限 64 MB）。
- 透视一次只支持 1 个行维度 × 1 个列维度 × 1 个度量，行维度只取 Top N（最大 30），列维度最多显示前 24 列（超出部分折叠并在备注说明）；柱状 / 折线图最多绘 8 个系列 × 12 个分类，环形图最多 8 个切片 +「其他」。
- 趋势对比：粒度最小到**分钟**（不支持秒级）；多指标同轴最多 8 条线，时段叠加最多 4 段；多指标同轴所有线共用一个聚合方式（如同时选销售额与客单价求和时口径由用户负责，可切平均）；时段叠加的「同钟点 / 同历日」仅对小时 / 天 / 月粒度有效，分钟 / 周会回退为相对位置并提示。
- 自定义导入的数据只保留在当前会话内存中（最近 6 份缓存，便于已保存视图切回），不写入磁盘（隐私与体积考虑）；应用重启后导入数据需重新导入，此时点击对应保存视图会提示重新导入原文件；持久化的是主题、上次示例数据集与已保存视图配置。
- 浏览器端保存文件依赖浏览器下载；若平台不支持保存对话框会自动复制到剪贴板。
- 本次仅在 Windows 11 x64 实机与 Chrome 内核浏览器验证；macOS / Linux 桌面端与移动端宿主未实机验证。
- **Excel 导入**：XLSX 支持首个可见工作表（也支持 `sheetName` 选择）；公式只读取缓存值、不重新计算；不解析 .xlsb / 加密工作簿 / 图表工作表；日期列依赖单元格日期样式；XLS 仅支持 BIFF8（BIFF5 及更早版本会提示另存为 XLSX）；单元格总数上限 30 万、单条目解压上限 64 MB（防 Zip 炸弹）。
- **自动更新**：仅桌面发布版支持应用内替换（依赖 Windows PowerShell 5.1 替换助手；开发构建与浏览器端只引导前往 Release 页面）；未登录 GitHub API 时限额 60 次/小时（超限会提示「API 访问受限」，稍后再试）；不后台常驻、不静默安装；跳过版本与自动检查开关保存在本机 Preferences。
- **超大样本渲染上限**：总览字段画像最多渲染前 60 列（默认 15 列，可滚动 / 分批展开），其余列在数据表与导出中完整保留；透视列维度超过 24 列时仅计算与展示前 24 列（Top N 与总计仍按全部数据计算）；趋势对比最多 8 条线、时段叠加最多 4 段。
- Toast 轻提示需手动点击关闭（下一次提示会替换它）。

## AI 工具声明

按比赛规则如实说明：

- **AI 编程工具**：OpenCode 智能体环境 + **DeepSeek V4.1 Flash** 模型，使用多个并行子智能体完成：核心分析引擎与单元测试、时间序列引擎 / 第 4 个示例 / 性能用例、浏览器宿主 / 图标脚本 / 部署脚本，以及 v1.2 的 **XLSX/XLS 解析引擎与夹具**、**自动更新 / 安装助手 / 推广服务与 52 项测试**；主智能体负责共享 UI、状态仓库、样式、趋势页交互、字体修复、更新中心 / Excel 导入 / 保存视图入口整合与截屏验收。
- **AI 参与内容**：代码实现、测试用例、示例 CSV 的脚本生成、图标 / 字体子集 / 启动页素材、README 与文案润色。
- **人工负责**：选题与产品定位、客户反馈拆解（字体清晰度、多列 Y 轴重合度、ZOOM 细化、多时段节日对比）、功能边界取舍、美术方向（Ledger / Night Ledger）、真实窗口与在线版验收、最终发布与投稿。
- **素材来源**：全部代码为本项目期间新写；图标与截图由本项目脚本生成；示例数据由 `tools/gen_samples.py` 自生成；未使用任何第三方受版权保护的图片 / 音频 / 数据集。

## 第三方与许可

| 组件 | 版本 / 来源 | 许可 | 用途 |
| --- | --- | --- | --- |
| AwAUI 官方包（`AwAUI`、`AwAUI.Markup`、`AwAUI.Shadcn`、`AwAUI.Tailwind`、`AwAUI.Charts`、`AwAUI.Icons.Lucide`、`AwAUI.Desktop.App`、`AwAUI.Browser.App`、`AwAUI.DevTools`、`AwAUI.Headless` 等） | 0.3.8 · <https://github.com/AwAUI/AwAUI> | 遵循 AwAUI 官方仓库许可 | 跨平台原生 UI、布局、图表、双端宿主、字体注册、DevTools、无头测试 |
| Noto Sans SC（浏览器子集约 303 KB / 桌面内嵌 GB2312 子集 2.18 MB） | Google / Adobe · 由系统 `NotoSansSC-VF.ttf` 经 `tools/subset_font.py` 实例化 wght=500 并裁剪 | SIL Open Font License 1.1（全文见 `src/AwaLens.Browser/wwwroot/fonts/OFL.txt`） | 双端中文界面与数据列渲染 |
| Lucide 图标风格参考 | <https://lucide.dev> · ISC | ISC | `AppIcon.awaui` 中手写 SVG 路径的造型参考 |
| xUnit / xunit.runner.visualstudio / Microsoft.NET.Test.Sdk | NuGet | Apache-2.0 / MIT | 单元测试与无头 UI 测试（仅开发期） |

完整声明见 [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md)。本项目代码以 [MIT License](LICENSE) 开源；上述第三方组件仍归各自作者所有。

## 贡献与反馈

- 问题与建议：<https://github.com/mrsealhh/awa-lens/issues>
- 更新记录：[`CHANGELOG.md`](CHANGELOG.md)
- 如果这个工具帮你省下了打开表格软件的时间，欢迎点一个 ⭐ Star。
