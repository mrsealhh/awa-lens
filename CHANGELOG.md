# Changelog

## v1.2.2 — 2026-12-23

缺陷修复：已保存视图无法切回导入数据集；趋势快捷日期区间在大数据量下卡顿 / 选中态丢失。

### 修复 · 已保存视图无法切回查看

- 根因：所有导入数据集沿用 Core 的常量 `Id = "custom"`；`ApplyView` 只重新加载内置示例，非示例 `DatasetId` 一律拒绝，而切到示例后导入数据集被丢弃，保存的导入视图永远无法恢复；切换数据集也未清理筛选草稿。
- 导入数据集在 `LensStore` 分配唯一会话 ID（`custom-<8位十六进制>`），并保留最近 6 份到会话内缓存 `_importedCache`（不写磁盘，保持隐私约定）；重复导入 / 多个导入互不覆盖。
- `ApplyView`：内置示例视图继续自动加载示例；缓存命中的导入数据集直接恢复到 `Data.Value` 并重置搜索 / 排序 / 分页 / 筛选 / 透视 / 趋势 / 草稿后再应用视图；旧版 `DatasetId="custom"` 视图在当前为导入数据时按列校验兼容应用；数据已不在当前会话时提示「视图「xxx」对应的导入数据已不在当前会话，请重新导入原文件后再应用」，列不匹配单独提示，不再误报「与当前数据集不匹配」。
- 新增 `ResetDraftFilter`：`ApplyDataset` / `ApplyView` 切换数据集时清空 `DraftColumn` / `DraftValue` 并重置操作符，修复天气数据下筛选栏仍残留「销售额」的问题。

### 修复 · 趋势快捷日期区间卡顿与选中态

- 根因 1：快捷区间覆盖完整数据范围时（如 live 3 天点「近 90 天」）`TrendResetZoom → TrendSetWindow(0,1)` 因窗口未变 early-return，`TrendQuickDays` 停在 0，芯片一直显示「全部」。
- 根因 2：原 `TrendQuickRange` 先在 `TrendSetWindow` 的 `Reactive.Batch` 内重算 + 渲染一次，再在 batch 外写 `TrendQuickDays` 触发第二次渲染，大数据量下选中态闪烁且每次点击约双倍开销。
- 根因 3：模式 / 时间列 / 粒度 / 对齐切换与数据集重置归零视窗时未清 `QuickDays`，会残留旧选中态。
- 新增 `NormalizeTrendWindow` 与统一入口 `ApplyTrendWindow(start, end, quickDays, force)`：单个 `Reactive.Batch` 同步写 `TrendViewStart / TrendViewEnd / TrendQuickDays` 并只调用一次 `RefreshTrend`；同一芯片重复点击 no-op 且不重算；仅 `QuickDays` 变化（全范围区间 / 回「全部」）只更新状态不重算；缩放 / 平移 / 滚轮 / 重置 / 显式设窗 / 粒度 / 模式均清零 `QuickDays=0`；`TrendQuickRange` 对所有有效天数都设置 `QuickDays=days`（全覆盖时窗口 0–1 但被点击芯片保持 active）。Core 二分查找查询实测非瓶颈，未改 Core。
- 实测（Release，120,000 行 × 4 列分钟级 + 3 指标）：修复前近 90 天 `QuickDays=0` 且 active 仍为「全部」；修复后 store 调用 1–3.5 ms/次且只渲染一次，5 次真实点击 + 渲染总耗时 < 1.2 s（测试门限）。

### 质量

- Core 测试 **325 / 325** 通过（未改 Core）。
- 无头 UI 测试 **101 / 101** 通过（+11：`SavedViewFixTests` 6 条 + `TrendQuickRangeFixTests` 5 条）。
- NativeAOT `AwaLens.exe` **19.82 MB**（20,782,592 bytes，SHA-256 `3f9d0010d105d17570193ed32eda827e0bb81a4218c04d7b3dc60e4720ac606c`）；GitHub Pages 在线版已部署 v1.2.2。

## v1.2.1 — 2026-12-23

超大样本自适应与滚动条适配（v1.2.0 同日补丁版）：避免高列数 / 高基数列维度 / 长列表把页面无限拉长或撑爆内存。

### 新增 · 自适应上限与滚动容器

- **字段画像上限**：总览页默认渲染前 15 张画像卡片，放在限高 560px 的 `.profile-scroll` 纵向滚动区；可「再显示 15 列」最多渲染 60 张，超过 60 列给出「最多渲染前 60 列画像」说明（其余列在数据表 / 导出中完整保留）；支持「收起字段画像」，切换数据集自动收敛。
- **透视列维度硬上限**：`QueryImpl.Pivot` 对列维度限制最多 24 列（非日期按聚合值 Top 24、日期按时间前 24 列），只计算选中列键的交叉格与列合计；`GrandTotal` / `RowTotals` / 分组统计仍基于全部数据。新增 `PivotResult.TruncatedColumns`，透视备注显示「列维度仅显示前 24 列，其余 N 列已折叠」；CSV / JSON / TSV 透视导出与界面保持一致。
- **图表元素上限**：柱状图 / 折线图最多 8 个系列（前 8 个列键）、每系列最多 12 个分类（前 12 个行键）；环形图正值切片超过 8 个时按值保留前 8 个，其余合并为「其他」；图注明确说明截断 / 合并数量，透视表仍展示全部 Top N 行与全部 24 列。
- **滚动条适配**：透视表 `.pivot-scroll` 限高 520px、双向滚动 + 表头吸附；数据表 `.table-scroll` 限高 560px、50 行分页内部双向滚动 + 表头吸附（分页栏固定可见）；筛选芯片 `.filter-chips` 限高 68px 纵向滚动；趋势指标芯片单行横向滚动；趋势图例限高 72px、形态重合度卡片 `.sim-scroll` 限高 440px；侧栏 / 主内容 / 弹层 / 选择器统一细滚动条样式与 `overscroll-behavior: contain`；1180px 以下窄屏进一步压缩各滚动区高度。
- **UI 细节**：图表卡片增加高度保护（`max-height: 400px` + `overflow: hidden`），避免 AwAUI 图表自带图例把卡片撑得过高。

### 质量

- Core 测试 **325 / 325** 通过（+5 `PivotAdaptiveTests`：非日期 Top 24 与 60 键排序 / 36 个月日期列前 24 / 无列维度 / 正好 24 列不折叠 / 2,000 个唯一列键压力用例 < 1 s）。
- 无头 UI 测试 **90 / 90** 通过（+6 `AdaptiveTests`：画像 15→60 分页与收起、数据表滚动容器 50 行、透视折叠 / 图表上限 / 环形图「其他」、24 列边界、趋势滚动容器、筛选芯片区域）。
- **真实更新链路实测**：从 GitHub Release v1.2.0 桌面版启动 → 自动检测到 v1.2.1 → 应用内下载 20.7 MB 并通过 SHA-256 校验 → 点击「立即重启更新」→ PowerShell 替换助手等待旧进程退出 / 备份 / 替换 / 复验 / 重启成功；升级后 exe 文件版本 `1.2.1.0`、SHA-256 与 v1.2.1 Release 资产一致（`%LocalAppData%\AwaLens\updates\update.log` 记录 `update to 1.2.1 succeeded`）。
- NativeAOT `AwaLens.exe` **19.81 MB**（20,775,424 bytes，SHA-256 `6bf975a11eb8fe3f27e096ef6a50c4e05401dcfaed3d36cb63bbddbc38179340`）；GitHub Pages 在线版已部署 v1.2.1。

## v1.2.0 — 2026-12-23

产品化冲刺：自动更新与项目推广、Excel 导入、保存视图 / 数据入口优化与性能可见（在 v1.1.0 基础上同日发布）。

### 新增 · 自动检测更新与「关于与更新」

- 启动约 3 秒后静默检查 GitHub Releases 最新版本（`https://api.github.com/repos/mrsealhh/awa-lens/releases/latest`）；发现新版本时侧栏版本号出现提示点、弹出轻提示；可在「关于与更新」中关闭自动检查。
- 「关于与更新」弹窗：当前版本、更新状态（空闲 / 检查中 / 已是最新 / 可更新 / 下载中 / 校验中 / 待安装 / 失败）、最新 Release 标题 / 版本 / 日期 / 说明摘录 / 安装包大小与校验信息、「检查更新」「下载并验证更新」「跳过此版本 / 取消跳过」「安装并重启」「前往 Release」。
- 桌面发布版更新链路：`UpdateService` 共享状态机 + `IUpdateInstaller` 平台接口；`DesktopUpdateInstaller` 生成纯 ASCII PowerShell 5.1 替换助手（等待旧进程退出 → 备份 → 替换 → SHA-256 复验 → 启动新版本 → 2.5 秒内异常退出自动回滚旧版本；日志写入 `%LocalAppData%\AwaLens\updates\update.log`）。
- 下载校验：仅允许 HTTPS 的 `github.com` / `*.githubusercontent.com` 资源，单包上限 120 MB；优先使用 Release 资产 `digest`，缺失时回退下载 `SHA256SUMS.txt`；流式下载进度 + 大小与 SHA-256 双重校验，不匹配自动删除临时文件并提示。
- 跳过版本（`awalens.update.skip.v1`）、自动检查开关、上次检查时间持久化到本机 Preferences；所有网络 / 解析失败转为友好中文状态，不抛出、不阻塞界面。开发构建与浏览器端不提供自替换，只引导前往 Release 页面。
- 项目推广入口：侧栏底部常驻「★ Star 支持」（AwaLens 星标数 + 在线版链接）与版本按钮；「关于与更新」展示 AwaLens / AwAUI 星标数（缓存 10 分钟）及「Star 本项目 / 在线版 / AwAUI 框架」按钮。浏览器端与桌面端共用同一套 `UpdateService`，仅在宿主 `Program.cs` 注入安装器。

### 新增 · Excel 导入（XLSX / XLS）

- 统一导入入口：`LensStore.ImportBytes(bytes, fileName, name)` → `LensWorkbook.DetectFormat / ListSheets / Parse`，支持 `.csv / .tsv / .xlsx / .xls`；保持 16 MB / 20 万行上限，空文件 / 超大 / 损坏 / 加密 / 旧版 BIFF5 均给出中文错误且不替换当前数据。
- XLSX：纯 C# `ZipArchive` + `XmlReader`/`XDocument`（禁用 DTD、空 `XmlResolver`）；支持共享字符串（富文本合并、忽略拼音 `rPh`）、内联字符串、公式缓存值、布尔 / 错误单元格、稀疏行列、合并单元格取左上角、1900 与 1904 日期系统、内置与自定义日期样式、隐藏 / 很深隐藏工作表（默认读取首个可见表，`activeTab` 标记当前表）、`_rels/.rels` 非标准工作簿路径；单条目解压上限 64 MB、单元格上限 30 万。
- XLS：纯 C# OLE2/CFB（512 / 4096 扇区、DIFAT/FAT 链、目录、mini-stream / miniFAT） + BIFF8 解析：SST + CONTINUE（跨记录长字符串）、FORMAT / XF 自定义日期格式、DATEMODE 1904、多表与隐藏表、LABELSST / LABEL / RSTRING / NUMBER / RK / MULRK / FORMULA 缓存值（数值 / 字符串 / 布尔）/ BOOLERR。
- **零新增第三方依赖**，NativeAOT 与 WASM 均可用；XLSX/XLS 复用 CSV 的类型推断、列画像、质量分与洞察管线，徽标显示 `Excel`。
- 导入弹窗升级：明确列出 CSV / TSV / XLSX / XLS、Excel 默认首表与日期保留规则；总览页空态与主视觉新增「导入我的 CSV / Excel」按钮；桌面选择器与浏览器上传共用同一路径。

### 增强 · 保存视图与数据入口

- 任意页签均可保存当前视图：顶栏新增书签按钮、侧栏「已保存视图 +」、空态提示均可打开保存弹窗；总览页保存时记录页签、筛选、透视配置或趋势配置。
- 保存视图新增第 12 个编码字段 `trendField`：记录趋势对比的**模式（多指标 / 时段叠加）、时间列、数值列、粒度、聚合、归一化、时段（起止 + 单独/全部）、对齐方式、缩放视窗与快捷天数**；应用视图时完整恢复趋势页状态。兼容旧的 11 字段视图编码。
- 保存弹窗显示「页签」标签与自动生成名称，并在保存前展示将记录的配置摘要。

### 增强 · 性能可见

- `LensStore` 新增 `ParsePerf / PivotPerf / TrendPerf`（`Stopwatch` 实测）：总览页事实条显示「解析 xx ms」，透视备注与趋势快捷行显示最近一次「计算 x ms」，导入 Toast 同步显示解析耗时。

### 质量

- Core 测试 **320 / 320** 通过（+52：Workbook*Tests，含 21 份真实 `.xlsx / .xls` 夹具、损坏 / 加密 / BIFF5 / 非标准路径 / 日期系统 / 2,000 行 XLSX 性能门禁）。
- 无头 UI / 更新服务测试 **84 / 84** 通过（+61：ProductTests 9 条 + UpdateServiceTests 52 条，全部使用假 `HttpMessageHandler` 与假安装器，零真实网络 / 进程）。
- NativeAOT `AwaLens.exe` **19.79 MB**（20,755,456 bytes，SHA-256 `f165598cc68a7bd72f5203b350285775efafa413d2f79ef604e1b94708836372`）；GitHub Pages 在线版已部署 v1.2.0（浏览器字体子集更新为 992 字符 / 302.7 KB）。

## v1.1.0 — 2026-12-23

客户反馈驱动的功能与体验迭代（在 v1.0.0 基础上同日发布）。

### 新增 · 趋势对比页（多指标同轴 + 时段叠加 + ZOOM）

- **多指标同轴**：任选日期 / 日期时间列作为 X 轴，多选最多 8 个数值列作为 Y 轴折线；5 种桶内聚合（求和 / 平均 / 计数 / 最小 / 最大）；自动 / 分钟 / 小时 / 天 / 周 / 月粒度。
- **LOD 自动细化**：`TimeSeriesSource` 一次解析排序，查询时按时间窗二分定位并分桶；Auto 粒度从最小时间步推导并按桶数上限自动粗化，缩放后按窗口自动细化（3 天分钟流水：全览按小时 72 点 → 近 1 天按分钟 1440 点）。
- **时段叠加**：一个度量 + 最多 4 个可编辑时段；对齐方式支持「相对位置（第 N 个桶）」与「同钟点（0–23 时）/ 同历日（MM-dd）/ 同月份（1–12 月）」；分钟 / 周粒度对 Clock 自动回退相对位置并提示；只写日期时结束日期按全天处理。
- **ZOOM 交互**：放大 / 缩小 / 左移 / 右移 / 重置按钮、快捷范围（全部 / 近 90 天 / 近 30 天 / 近 7 天 / 近 1 天）、滚轮缩放（`PreventDefault` 阻止页面跟随滚动）、双击重置；图表下方视窗条实时显示当前视窗位置与宽度。
- **形态对比**：原始值 / 归一化 0–100 / Z-Score；`TimeSeriesMath` 提供归一化、Pearson r 与形态重合度 0–100%（去量纲配对 Min-Max 后平均绝对差）；重合度卡片给出判断（高度重合 / 较为同步 / 部分相似 / 走势分化 / 反向背离）、综合同步度与平均 r。
- **第 4 个内置示例 `live`**：门店流水 · 分钟级明细，2025-06-18 ~ 06-20，4,320 行 × 5 列（时间、销售额、客流量、客单价、促销标识），618 大促与周末脉冲，固定种子生成。
- 浏览器端 URL 分享参数扩展：`trendMode` / `trendGrain` / `trendNormalize` / `trendAlign` / `trendDays`；桌面端启动参数对应 `--trend-mode` / `--trend-grain` / `--trend-normalize` / `--trend-align` / `--trend-days`。

### 修复 · 桌面端中文小字发虚

- 桌面端通过 `AwAppBuilder.ConfigureFonts` 注册内嵌 `Noto Sans SC Medium`（GB2312 全部 6763 个汉字 + 界面字符，6966 字符 / 7391 字形 / 2.18 MB），解决小字号回退 Microsoft YaHei Regular 在 125% DPI 下发虚的问题；与浏览器端同源字体，清晰度一致。
- `WindowOptions.TextAntialiasing = TextAntialiasingMode.Auto`。
- `tools/subset_font.py` 支持双端字体子集生成（`--target both|browser|desktop`）。

### 增强 · 大数据量导入

- CSV 上限提升至 **16 MB / 20 万行**（原 6 MB / 10 万行），界面提示动态读取上限常量。
- 日期解析扩展到分钟 / 秒 / 毫秒与 `yyyy-M-d`、斜杠、`T` 分隔、中文日期时间等写法；数值解析容忍空格、千分位逗号、`¥ ￥ $` 前缀。
- 性能：12 万行 × 4 列解析 486 ms + 趋势建源 113 ms + 查询 7 ms + 时段对齐 3 ms ≈ 610 ms（Release）。

### 质量

- Core 测试 **268 / 268** 通过（+75：TimeSeries 74 + live/上限等）；无头 UI 测试 **23 / 23** 通过（+7 趋势页）。
- NativeAOT `AwaLens.exe` 14.71 MB（15,424,512 bytes）；GitHub Pages 在线版验证通过。

## v1.0.0 — 2026-12-23

AwAUI 24 小时 AI 造物赛参赛版本（初始公开版）。

### 新增

- **分析核心（AwaLens.Core）**
  - RFC 4180 CSV / TSV 解析：自动识别分隔符（`, \t ; |`）、BOM、引号转义、嵌入换行；列数不齐的行自动修复并计数；6 MB / 10 万行上限与中文错误提示。
  - 类型推断（整数 / 小数 / 日期 / 布尔 / 文本）与列画像：12 桶归一化直方图、Top 高频值、范围、均值 / 中位、缺失率、唯一值、质量标记。
  - 数据质量评分（0–100）与确定性洞察引擎：数据质量合并洞察、时间趋势、类别集中度、IQR 离群值、Pearson 相关性。
  - 过滤（等值 / 不等 / 包含 / 大小比较，AND 组合）、透视（行维度 × 可选列维度 × 度量 × 五种聚合，日期粒度按日 / 周 / 月，Top N）、导出（原始行 CSV、透视矩阵 CSV / JSON）。
  - 内置三套固定种子示例数据：电商订单（620×12）、SaaS 订阅（72×9）、城市气温（905×8）。
- **共享 UI（AwaLens）**
  - 「账本纸感 / Night Ledger」双主题设计系统（自定义 CSS 变量 + Tailwind v4 入口）。
  - 总览页：质量分环、自动洞察卡片、逐列画像卡片（直方图 + 质量标记 + 快速筛选入口）。
  - 数据表：排序、全列搜索、筛选条件构建器、条件芯片、分页。
  - 透视分析页：行 / 列 / 度量 / 聚合 / Top N 配置与 `AwAUI.Charts` 柱状 / 折线 / 环形图、热力着色透视表。
  - 导入弹窗（文件选择 + 粘贴文本 + 名称）、导出菜单（CSV / JSON / 复制 TSV）、已保存视图（保存 / 应用 / 删除 / 持久化）。
  - URL 分享参数（浏览器端）与命令行启动参数（桌面端）直达指定数据集 / 页签 / 图表 / 主题。
- **双端宿主**
  - 桌面端：`AwAUI.Desktop.App`，Debug 带 DevTools；NativeAOT 单文件发布 `AwaLens.exe`（12.12 MB）。
  - 浏览器端：`AwAUI.Browser.App` + 中文启动页（离线字体子集、无外部请求），部署至 GitHub Pages。
- **质量与工程**
  - 193 条核心单元测试、16 条无头 UI 测试（含 `InputManager.DispatchClick` 点击链路）。
  - `scripts/release-desktop.ps1`、`scripts/deploy-browser.ps1`、GitHub Actions CI、字体子集脚本、图标生成脚本、示例数据生成脚本。
