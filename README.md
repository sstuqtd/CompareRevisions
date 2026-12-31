# CompareRevisions
A cross-platform SVN revision comparison tool with smart filtering, visual diffs, and selective file export.

A cross-platform desktop tool for comparing SVN revisions, featuring binary, CRC, and rule-based comparison, customizable ignore filters, side-by-side text and image previews, and selective export of changed files.

[English guide](README.en.md) · [开发指南](DEVELOPMENT.md)

## 下载 v1.0.3

选择对应平台的压缩包，解压后运行。请另行安装 SVN 命令行工具，推荐 1.14。

| 平台 | 下载 |
| --- | --- |
| Windows x64 | [ZIP](https://github.com/sstuqtd/CompareRevisions/releases/download/v1.0.3/CompareRevisions-win-x64.zip) |
| macOS 14+ · Apple Silicon | [ZIP](https://github.com/sstuqtd/CompareRevisions/releases/download/v1.0.3/CompareRevisions-osx-arm64.zip) |
| macOS 14+ · Intel | [ZIP](https://github.com/sstuqtd/CompareRevisions/releases/download/v1.0.3/CompareRevisions-osx-x64.zip) |
| Linux x64 | [TAR.GZ](https://github.com/sstuqtd/CompareRevisions/releases/download/v1.0.3/CompareRevisions-linux-x64.tar.gz) |

[版本说明](https://github.com/sstuqtd/CompareRevisions/releases/tag/v1.0.3) · [SHA-256 校验值](https://github.com/sstuqtd/CompareRevisions/releases/download/v1.0.3/SHA256SUMS.txt)

<!-- languages -->
## 界面语言与快速入门

Windows、macOS 和 Linux 版均内置 **48 种界面语言**。在右上角选择语言，或选择「跟随系统」。新增翻译包含机器初译，欢迎校对。

**想改一个词，或找不到你的语言？** 打开 **设置 → 打开语言目录**，编辑或放入 JSON 文件，再点 **重新加载翻译**。无需编译或重启。

[修改现有翻译](#修改现有翻译) · [添加新语言](#添加新语言) · [丹麦语示例文件](docs/examples/da-DK.json)

[简体中文](#快速开始) · [English](README.en.md#run)

[Русский](docs/i18n/ru-RU.md) · [한국어](docs/i18n/ko-KR.md) · [Français](docs/i18n/fr-FR.md) · [Deutsch](docs/i18n/de-DE.md) · [日本語](docs/i18n/ja-JP.md) · [Español](docs/i18n/es-ES.md) · [Português](docs/i18n/pt-BR.md) · [हिन्दी](docs/i18n/hi-IN.md) · [العربية](docs/i18n/ar-SA.md) · [Indonesia](docs/i18n/id-ID.md) · [বাংলা](docs/i18n/bn-BD.md) · [Tiếng Việt](docs/i18n/vi-VN.md) · [Türkçe](docs/i18n/tr-TR.md) · [Italiano](docs/i18n/it-IT.md) · [Українська](docs/i18n/uk-UA.md) · [Polski](docs/i18n/pl-PL.md) · [فارسی](docs/i18n/fa-IR.md) · [اردو](docs/i18n/ur-PK.md) · [ไทย](docs/i18n/th-TH.md) · [Nederlands](docs/i18n/nl-NL.md) · [ਪੰਜਾਬੀ](docs/i18n/pa-IN.md) · [Kiswahili](docs/i18n/sw-KE.md) · [తెలుగు](docs/i18n/te-IN.md) · [मराठी](docs/i18n/mr-IN.md) · [தமிழ்](docs/i18n/ta-IN.md) · [Filipino](docs/i18n/fil-PH.md) · [ગુજરાતી](docs/i18n/gu-IN.md) · [ಕನ್ನಡ](docs/i18n/kn-IN.md) · [മലയാളം](docs/i18n/ml-IN.md) · [Melayu](docs/i18n/ms-MY.md) · [Română](docs/i18n/ro-RO.md) · [Čeština](docs/i18n/cs-CZ.md) · [Magyar](docs/i18n/hu-HU.md) · [Ελληνικά](docs/i18n/el-GR.md) · [Svenska](docs/i18n/sv-SE.md) · [עברית](docs/i18n/he-IL.md) · [नेपाली](docs/i18n/ne-NP.md) · [Oʻzbek](docs/i18n/uz-UZ.md) · [Azərbaycan](docs/i18n/az-AZ.md) · [Қазақша](docs/i18n/kk-KZ.md) · [አማርኛ](docs/i18n/am-ET.md) · [ଓଡ଼ିଆ](docs/i18n/or-IN.md) · [မြန်မာ](docs/i18n/my-MM.md) · [ខ្មែរ](docs/i18n/km-KH.md) · [සිංහල](docs/i18n/si-LK.md) · [繁體中文](docs/i18n/zh-TW.md)
<!-- end languages -->

## 中文说明

浏览 SVN 日志，比较两个已提交的版本，按相对目录导出差异文件。支持工作副本目录、单个已版本化文件和 SVN 仓库 URL。

右上角可切换语言或跟随系统。系统语言不受支持时使用英文。语言切换不会重新下载文件，仓库中的原始日志、作者、文件名及文件内容保持不变。主窗口使用纯英文原生标题 `CompareRevisions`，避免跨系统标题栏编码问题。

## 界面预览

示例仓库中，A 为 r2，B 为 r5。下方列出 12 项差异，可按新增、修改、删除或属性变化筛选。

![简体中文界面，SVN 提交日志与差异文件列表](docs/screenshots/compare-zh.png)

<details>
<summary>English interface</summary>

![English revision history and comparison results](docs/screenshots/compare-en.png)

</details>

## 快速开始

1. Windows 双击 `CompareRevisions.exe`。Mac 解压对应芯片的包并打开 `CompareRevisions.app`。Linux 解压后运行 `./CompareRevisions/CompareRevisions`。
2. 将工作副本拖进窗口，或点击 **浏览**。也可以输入 SVN URL，按 Enter 加载日志。
3. 右键点击日志行，分别选择 **设为版本 A** 或 **设为版本 B**，也可以直接输入版本号。设置一端会保留另一端，单击浏览日志不会改变 A、B。按住 Ctrl（macOS 用 ⌘）多选可同时设置两端，取最小和最大版本号。双击单行可立即与上一版本比较。
4. 点击 **规则与忽略** 设置过滤条件，选择比较方式，点击 **开始比较**。默认逐字节比较。A 是起点，B 是终点，交换按钮可反向查看。
5. 双击差异打开左右对照。图片会直接显示 A、B 两个版本。查看文本时，按 F7 / Shift+F7 跳到下一处 / 上一处。右键可复制路径、查看 SVN 属性或快速忽略。
6. 点击 **导出差异文件**，选择范围、导出版本和已有的目标目录。**已删除的文件和目录自动跳过**。完成后可从窗口底部打开导出目录。

### 环境

发布包内置 .NET 10 运行时。每台电脑仍需能执行 Subversion 命令行客户端，推荐 SVN 1.14。程序会检查 PATH、Windows 的 TortoiseSVN 安装目录以及 macOS 的 Homebrew 常用目录。自定义位置可设置环境变量 `COMPARE_REVISIONS_SVN`，值为可执行文件的绝对路径。

| 平台 | 发行包和说明 |
|---|---|
| Windows x64 | `CompareRevisions.exe` 或 `CompareRevisions-win-x64.zip`。TortoiseSVN 安装程序中勾选命令行工具。 |
| macOS Apple Silicon | `CompareRevisions-osx-arm64.zip`。使用 M 系列芯片，目标为 macOS 14 及以上。 |
| macOS Intel | `CompareRevisions-osx-x64.zip`。目标为 macOS 14 及以上。 |
| Linux x64 | `CompareRevisions-linux-x64.tar.gz`。需要 glibc、X11 或 XWayland、fontconfig 和中文字体。 |

Mac 可用 `brew install subversion`。Mac 包由 Windows 交叉构建，未经 Apple Developer ID 签名及公证，系统可能阻止启动。可在目标 Mac 上从源代码构建。Windows 包也未做商业代码签名。

Ubuntu 桌面环境可安装 `subversion fonts-noto-cjk libfontconfig1 libx11-6 libice6 libsm6 libxi6 libxrandr2 libxcursor1 libxext6 libxfixes3`。Linux 若无图形文件夹选择器，可直接输入路径。文件夹拖放和最近访问列表同样可用。

首次连接私有仓库，请先在本机用同一套 `svn` 工具完成认证和证书检查。应用复用系统 SVN 凭据缓存，不接收带密码或查询参数的 URL，也不会自动信任证书。可以将工作副本路径或 URL 作为程序的第一个参数。

## 历史路径和设置

- 单击路径框右侧的下拉箭头，或在路径框按 Alt + ↓。列表跟随输入框的宽度，长路径会自动换行。拖动右下角可以调整宽度和高度，点击 **自动大小** 可还原。
- 单击一条路径加载日志。右侧按钮依次用于上移、下移、复制完整路径、编辑和从列表移除。点 **+** 可以手动添加地址。编辑只修改本机历史，保存后再点路径才会加载。移除后可点 **撤销**，不会删除文件或改动 SVN。
- 手动调整顺序后会固定排序。在右上角 **设置** 中关闭 **保持手动排序**，可让最近使用的路径自动排到最前。最多保留 12 条历史路径。
- **设置** 里可以分别控制 A/B 交换动画和切换音，拖动音量条后点 **预览切换** 试听。预览使用示例版本号，不会改变当前结果。动画与声音默认开启，应用内音量为 35%。音频不可用时仍然可以正常比较。
- 交换音效随应用内置，播放无需联网。Windows 使用系统音频，macOS 使用系统 afplay，Linux 使用 PulseAudio 或提供 PulseAudio 接口的 PipeWire（Ubuntu 依赖 `libpulse0`）。

## 日志与比较

- 每次加载 100 条记录，**加载更多** 继续向前翻页。搜索框只过滤已加载的版本、作者、本地时间和日志文字。F5 刷新 HEAD。
- 工作副本只用于定位 SVN URL。比较的是两个已提交快照之间的净变化。本地未提交修改、未版本化文件及独立 externals 工作副本不在范围内。
- 通过 `svn diff --summarize --xml` 获取候选路径，先应用忽略规则，再读取需要比较的文件。新增和删除直接判定，预览或导出时才下载内容。可沿 SVN 复制历史定位旧路径。文件移动通常显示为删除旧路径和新增新路径。
- “相同”只列出 SVN 报告变动后，按所选方式判为相同的候选项。两个快照中未变化的文件不会全部列出。仅 SVN 属性变化单列，内容和属性都变化时标注在结果中。失败项单列可查原因。
- 拖动提交日志下方的分隔条可调整列表高度。Esc 取消正在进行的加载、比较或导出。

| 方式 | 判定和界面 |
|---|---|
| 二进制比较 | 按字节流比较，显示第一个不同字节的十六进制偏移。完整性要求高时建议使用。 |
| CRC 比较 | 同时比较文件长度和标准 CRC-32，显示两侧的值。不同内容仍可能有相同 CRC。 |
| 基于规则的比较 | 支持换行符、行尾空白、行内空白、空行、大小写、编码/BOM 和逐行正则排除。默认忽略换行形式及行尾空白。非文本、解码失败或超长单行时使用逐字节比较，并在结果中标明。 |

文本支持 UTF-8 和带 BOM 的 UTF-16/32。常见文本格式在 UTF-8 识别失败后默认尝试 GB18030。可在“规则与忽略”选择仅限 Unicode 或指定 GB18030、Big5、Shift-JIS、CP949、Windows-1252、Windows-1251 作为回退编码。不同语言的源文件可共存，建议优先用 UTF-8。操作系统仍需安装对应语言的字体。

行内空白和大小写规则也会影响字符串字面量。正则逐行应用，移除匹配片段，完整匹配非空行时跳过该行。例如 `^build:\s*\d+$` 可排除单独的构建号行。预览可取消“应用规则”查看原文，或打开“显示空白符”。文本预览有行数和长度上限，截断时提示，十六进制视图每页 4096 字节。预览上限不限制文件导出。

## 图片对照

双击差异列表中的 PNG、JPEG、WebP、BMP、GIF 或 ICO 文件，左右两侧会显示版本号、图片格式、像素尺寸和文件大小。棋盘格表示透明区域，动图显示首帧。新增图片只显示 B，删除图片只显示 A。删除项仍会从导出中排除。

滚动鼠标滚轮可同时缩放两张图，按住左键拖动可同步平移。**适应窗口** 使用相同比例展示两侧，**100%** 按原始像素查看。也可切换到 **十六进制** 或 **SVN 属性**。

图片预览不改变比较方式和导出内容。每侧最多解码 33,554,432 像素，单边最长 32,768 像素。遇到损坏或超出上限的图片，对应一侧会显示提示。

## 忽略规则

### 按变更类型

打开 **规则与忽略 → 忽略变更类型**，独立勾选 **新增、删除、修改、仅属性**，再点 **保存并应用**。勾选表示排除，可同时选多项。已有结果会自动重新比较。类型开关默认全关，按仓库路径保存，适用于二进制、CRC 和基于规则的比较。

| 目标 | 勾选要忽略的类型 |
|---|---|
| 只看修改 | 新增、删除、仅属性 |
| 只看新增 | 删除、修改、仅属性 |
| 保留新增和修改 | 删除、仅属性 |
| 恢复全部类型 | 取消所有类型勾选，保留其他路径和文本规则 |

新增与删除按 **A → B** 判断，交换后方向反转。“修改”指 SVN 报告内容变更的文件，包括同时变更属性的文件。“仅属性”也覆盖按文本规则比较后只剩属性变化的项目。

被排除的项目可在 **已忽略** 中查看路径和原因，不计入差异，也不进入导出文件和清单。差异列表里的分类按钮只切换查看范围。即使没有勾选“删除”，导出仍会自动跳过删除项。

### 按文件、文件夹或后缀

每行一条，留空即不忽略。默认不区分大小写，可单独开启。`*` 匹配一个路径段内的任意字符，`?` 匹配单个字符，`**` 可跨目录。支持正斜杠和反斜杠。

| 输入栏 | 示例 | 作用 |
|---|---|---|
| 文件 | `local.ini` | 任意目录中名为 local.ini 的文件 |
| 文件 | `/README.md` | 仅比较根目录中的 README.md |
| 文件 | `Assets/Config/**/*.bak` | 配置目录及子目录中的 .bak 文件 |
| 文件夹 | `Library` | 所有名为 Library 的目录和子项 |
| 文件夹 | `Assets/Temp` | 只排除这个相对目录及其子项 |
| 文件后缀 | `.meta` 或 `*.meta` 或 `meta` | 排除所有 .meta 文件 |
| 文件后缀 | `tar.gz` | 排除以 .tar.gz 结尾的文件 |

快速忽略会保存并重新比较。恢复某个文件时，打开“规则与忽略”删除对应条目。配置按所选仓库 URL 分开保存。

## 导出差异

导出范围可选全部可导出项、当前筛选、手动选中。已选中差异时默认导出选中项，按 Ctrl / ⌘ + E 打开导出。手动选择新增目录会包含该目录下符合条件的新增子项。相同、忽略和读取失败项不导出。

**删除项只在比较列表显示。** 所有导出方式都会跳过 A 中有、B 中没有的文件和目录，包括仅 A 版及双份导出。CSV 和 JSON 同样排除删除记录。只选删除项时不会生成空目录。交换 A 和 B 后，新增和删除按新的方向重新判定。

每次在所选位置下新建 `Compare_r起点_r终点_时间` 目录。不会覆盖已有目录，也不会把删除记录应用到你的工作副本。出现错误或取消时会清理本次新建的临时目录。

- 默认导出 B，也可导出 A、A 和 B 两份，或仅导出清单。`A_r119/` 和 `B_r120/` 内保留相对路径。新增文件只在 B 中存在。
- `changes.csv` 可用 Excel 打开，表头及说明跟随界面语言。`manifest.json` 保存版本、规则、状态、路径和数量，字段名固定。
- 文件内容取自 `svn cat --ignore-keywords`。文本比较规则不会改写导出的文件。属性变化会列入清单，SVN 元数据、可执行位及属性值不会作为工作副本还原。目标文件系统不支持的路径会报告失败。
- 清单中可能包含私有仓库地址、路径和排除规则，对外分享前请检查。

## 本地数据

应用只调用只读 SVN 命令。可设置 `COMPARE_REVISIONS_HOME` 指定配置目录。默认在系统本地应用数据目录的 `CompareRevisions/settings.json` 保存最近路径、过滤设置、比较方式及上次导出目录。下载的内容仅在当前进程使用临时缓存，正常退出时清理。缓存目标为 512 MiB，正在读取的文件可能暂时超出该容量。

## 修改现有翻译

1. 在主窗口右上角选好语言。打开 **设置 → 界面语言 → 打开语言目录**。首次打开会生成当前语言的副本，例如 `zh-CN.json`。已有文件会保留。
2. 用文本编辑器打开该文件，只改右侧文字，按 UTF-8 保存。下面是一个只改两项的完整示例。也可以在原文件里找到对应的键，直接替换值。

```json
{
  "SearchFiles": "查找文件或路径",
  "Loaded": "已读取 {0} 条提交记录"
}
```

3. 点击 **重新加载翻译**，关闭设置。在差异列表的搜索框里就能看到新提示。省略的键沿用内置翻译。要恢复默认文字，把本地副本移出语言目录，再重新加载。

![设置窗口底部的打开语言目录和重新加载翻译按钮](docs/screenshots/languages-zh.png)

## 添加新语言

1. 下载 [丹麦语示例](docs/examples/da-DK.json)，或从解压后的 `docs/examples` 复制 `da-DK.json`。把文件直接放入 **设置 → 打开语言目录** 打开的文件夹。不要放进子目录。
2. 点击 **重新加载翻译**，关闭设置，在主窗口右上角选 **Dansk (da-DK)**。比较按钮会显示 **Sammenlign**。这是一个部分翻译示例，未翻译的项目显示英文。下次启动会记住选择。
3. 要制作自己的语言包，用语言代码命名文件，例如 `da-DK.json` 或 `sr-Latn-RS.json`。把 `NativeName` 设为该语言的自称。可以先翻译几个键，也可以切换到 English，打开语言目录，再复制 `en-US.json` 作为完整模板。与内置语言同名的文件会修改原语言。

**文件没有生效时**，检查设置窗口中的文件名和报错。使用 UTF-8 JSON 对象，每个键只能出现一次。保留 `{0}`、`{1}`、`{0:X}` 等占位符，可以调整位置。单个文件上限为 1 MiB。某个文件出错时，程序会保留本次运行内上次有效的翻译，其他有效文件仍可加载。

移走自定义语言包后重新加载即可移除它。若正在使用该语言，会切回「跟随系统」。分享翻译时只需提供语言 JSON 文件，无需发送包含历史路径的 `settings.json`。

## 从源码构建

需要 .NET 10 SDK。自动化检查还需要 `svn` 和 `svnadmin`。测试会在系统临时目录创建独立的 `file://` 仓库，只向这个临时仓库提交测试数据。

```sh
dotnet build CompareRevisions.slnx -c Release
dotnet run --project src/CompareRevisions -c Release
dotnet run --project tests/CompareRevisions.Checks -c Release
dotnet run --project tests/CompareRevisions.UiChecks -c Release -- artifacts/ui
```

UI 测试需要可用的图形桌面。发布脚本需 Python 3.11+，可运行 `python build/package.py` 生成全部四个包，或用 `python build/package.py --rid osx-arm64` 单独发布一个架构。校验值写在 `dist/SHA256SUMS.txt`。源代码目录中的 `build/Icons` 用于重新生成应用图标。
