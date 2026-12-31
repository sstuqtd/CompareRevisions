# 开发与验收

CompareRevisions 使用 C#、.NET 10 和 Avalonia 11.3。桌面宿主与比较引擎分开，Windows、Linux 和 macOS 共用一套代码。

## 入口

| 目录或文件 | 用途 |
|---|---|
| `CompareRevisions.slnx` | 解决方案 |
| `src/CompareRevisions` | 主窗口、规则、双栏预览和导出窗口 |
| `src/CompareRevisions.Core/SvnClient.cs` | SVN 命令行适配，限定为 info、log、diff、list、cat、proplist |
| `src/CompareRevisions.Core/ComparisonService.cs` | 先获取变动列表、过滤再比较，最多同时处理三个项目 |
| `src/CompareRevisions.Core/IgnoreMatcher.cs` | 先按 A 到 B 的 SVN 变更类型过滤，再匹配目录、文件和后缀。仅属性过滤也应用于内容比较后只剩属性变更的项目 |
| `src/CompareRevisions.Core/ContentComparer.cs` | 逐字节、CRC-32、按文本规则比较 |
| `src/CompareRevisions/MainWindow.axaml.cs` | 日志选择和 A、B 输入。单行浏览保留两端，右键命令只写入对应输入框 |
| `src/CompareRevisions/RecentPathsPanel.axaml` | 历史列表和路径编辑，按输入框宽度定位，支持手动调整大小 |
| `src/CompareRevisions/SettingsWindow.axaml` | 应用设置、效果预览和历史顺序偏好 |
| `src/CompareRevisions/SwapMotion.cs` | 两个版本号的换位动画，真实输入框立即换值 |
| `src/CompareRevisions/SwapAudio.cs` | 播放内置的 48 kHz 单声道 PCM16 音效，独立调节应用内音量 |
| `src/CompareRevisions/ImagePreview.cs` | 使用 SkiaSharp 读取两个版本的图片，在分配像素缓冲区前检查尺寸 |
| `src/CompareRevisions/PreviewWindow.Images.cs` | 双栏图片、透明棋盘格、同步缩放和拖动 |
| `src/CompareRevisions.Core/Model.cs` | `IsExportable` 统一排除删除、相同、忽略和失败项 |
| `src/CompareRevisions.Core/ExportService.cs` | 在生成文件、目录及清单之前重新过滤，写入独立临时目录，完成后改名 |
| `src/CompareRevisions.Core/Locales` | 多语言 JSON 资源，界面与核心共享 |
| `tests/CompareRevisions.Checks` | 独立 SVN 测试仓库和内容断言 |
| `tests/CompareRevisions.UiChecks` | 原生桌面窗口流程及截图 |
| `build/package.py` | 构建及打包带运行时的四种架构 |
| `build/verify_release.py` | 校验发行包、哈希、文件权限和 Mac 原生库架构 |

## 本地开发

源码包使用 .NET 10 SDK 构建。图标已包含在源码里，不需要单独生成。NuGet 依赖带锁文件。首次还原需要能访问 NuGet 或已有完整缓存。

```sh
dotnet restore CompareRevisions.slnx --locked-mode
dotnet build CompareRevisions.slnx -c Release --no-restore
dotnet run --project src/CompareRevisions -c Release
```

Windows 原始工作区可通过 `.\build.ps1 -Action Build` 使用本地便携 SDK。`Run` 启动程序，`Check` 和 `CheckUI` 分别运行核心和桌面测试，`Publish` 生成发行包。脚本优先使用工作区 `.tools/dotnet` 下的 SDK，再尝试 PATH。便携 SDK 和开发缓存都不进源码包。

统一语言选择保存在应用本地设置中。增加语言时，复制 `Locales/en-US.json`，保留全部键和格式参数，文件名使用区域代码，`NativeName` 使用该语言的自称。重新编译后会自动列在语言菜单中。用户也可以直接从设置打开语言目录，修改当前语言的 JSON 副本。缺少的键沿用内置文本，错误的格式参数会阻止本次重新加载。用英文或其他纯 ASCII 标识作为系统原生窗口标题，多语言路径和标签在窗口内容区绘制。第三方 SVN 输出和系统异常保留原文。

## 回归与发布

```sh
dotnet run --project tests/CompareRevisions.Checks -c Release
dotnet run --project tests/CompareRevisions.UiChecks -c Release -- artifacts/ui
python build/package.py
python build/verify_release.py
```

测试需要可用的 `svn` 和 `svnadmin`，只在自己的临时 `file://` 仓库写入合成数据。UI 测试使用独立的临时设置目录。Linux 验证环境需要 X11 或 XWayland 和相应的多语言字体。发行程序本身不调用 svnadmin，也不向 SVN 提交。

窗口测试覆盖单选、右键分别设置 A 和 B、对端输入框为空或带前导零、菜单取消、多选和双击。图片测试在临时 SVN 仓库追加 r6、r7，校验修改、新增、删除和损坏图片的展示。测试会读取解码后的像素，检查双栏缩放与拖动、切换视图、导出原始字节和删除项过滤。

类型过滤测试覆盖四个开关的 16 种组合、旧配置兼容、A/B 反向、三种比较模式、与路径规则叠加、内容和属性同时变化、导出文件及清单。窗口测试检查保存、取消、恢复默认、语言切换和全忽略时禁止空导出。

历史路径测试将复制文本发送到测试接收器，不修改用户剪贴板。设置测试验证演示版本与真实版本隔离、连续换位、动画和音效开关独立、保存和取消。设置环境变量 `COMPARE_TEST_AUDIO=1` 会额外校验原生音频播放返回值。内置 `Assets/swap.wav` 为 Sound 生成的按键音，剪裁并调整响度后嵌入程序集。

发布脚本支持 `--rid win-x64` 等单个目标。若跨架构发布更新了锁文件，重新运行 `dotnet restore CompareRevisions.slnx` 恢复通用构建锁文件。在 macOS 正式分发之前，应在目标设备上检查窗口启动、svn 命令定位和认证，并用自己的签名身份完成签名及公证。
