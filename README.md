# sprite-launcher · 游戏窗口设置台

独立 Windows 小工具，默认把游戏窗口的**客户区**（不含边框、标题栏）调到 **2520 × 1080 像素**。不需要先启动 CollapseLauncher。

![设置页](assets/screenshots/settings.png)

| 游戏口袋 | 泡泡星 |
| --- | --- |
| ![游戏口袋](assets/screenshots/pocket.png) | ![泡泡星](assets/viewport.png) |

## 特性

- 零依赖：只用 Windows 自带的 .NET Framework `csc.exe` 编译，不需要 .NET SDK 或 NuGet。
- 五款游戏预设 + 通用窗口模式；启动时传入窗口参数，并在启动后核对客户区。
- 桌面宠物交互：拖动、贴边偷看、托盘常驻、长按启动、双击关闭。
- 只使用公开的 Win32 窗口 API：不注入 DLL、不读写游戏内存、不修改游戏文件或注册表、不自动提权。

## 快速开始

从 [GitHub Releases](https://github.com/eh-open/sprite-launcher/releases/latest) 下载 **sprite-launcher.exe**，双击运行，无需安装。需要 Windows 10/11 x64 和系统自带的 .NET Framework。EXE 未做代码签名，Windows 可能提示未知发布者；可用发布页的 `SHA256SUMS.txt` 校验文件：

```powershell
Get-FileHash -Algorithm SHA256 .\sprite-launcher.exe
```

想从源码运行？见[构建与测试](#构建与测试)。

## 使用

1. 打开 `sprite-launcher.exe`（从源码构建时位于 `bin/`）。桌面右下角会出现可拖动的蓝色精灵「泡泡星」。右键打开它左侧的游戏口袋（空间不足时换边）；按住游戏条目满 0.5 秒启动，提前松开或移出取消。双击条目只请求正常关闭本工具本次启动的该游戏，不强制结束。键盘可用 Enter 打开口袋、Tab 选游戏、长按空格启动、Delete 请求关闭、Esc 收起菜单。点「窗口设置」进入原设置页面。
2. 从左侧选择游戏，右侧可以调整宽高并立即看到比例示意。点击「选择 EXE…」，选择**游戏本体 EXE**，不要选择官方启动器。首次使用建议先在游戏设置里切到**窗口模式**并退出游戏。
3. 点击「启动游戏」；路径和尺寸自动按游戏保存。之后从这里启动，就会再次应用该游戏的设置。也可以只点「保存配置」。
4. 等状态显示「已确认游戏窗口客户区」。工具只在启动阶段检查；「停止调整」不会关闭游戏。

精灵本身不占任务栏，托盘图标始终存在。单击精灵会眨眼回弹，拖动不会触发点按动作。拖到当前显示器工作区的任意一边松手，鼠标离开约 0.65 秒后，泡泡星会缩到边缘，只探出半张脸偷看。把鼠标移到露出的精灵上，它就会滑回桌面。点「收起精灵」或设置页的最小化会完全隐藏窗口；点击托盘图标可恢复。游戏口袋的状态反馈和操作说明使用临时提示，不占列表空间。关掉设置页只返回精灵；要退出工具，请右键托盘选择「退出泡泡星」。Windows 可能把通知区域图标放在 `^` 里。

| 游戏 | 启动方式 |
| --- | --- |
| 崩坏3、崩坏：星穹铁道、绝区零、原神 | 传入窗口模式和宽高，随后核对并尝试调整窗口。 |
| 星布谷地 | 通用模式；不传推测的参数，只尝试调整所选 EXE 对应的窗口。尚未验证实机兼容性。 |

绝区零的「窗口设置 → 使用 DirectX 12」默认关闭；勾选并保存（或直接启动）后仅为绝区零追加 `-use-d3d12`，取消勾选则恢复游戏默认。

用户配置位于 `%LOCALAPPDATA%\sprite-launcher\profiles.json`。如果尚未保存过新版配置，工具会读取旧版 `ResolutionLauncher` 目录的配置，不修改旧文件。工具只处理**本次直接启动的进程**的可见顶层窗口，不会去调整官方启动器启动的子进程或另一个已经运行的游戏。最多等待 90 秒，首次匹配后继续观察 30 秒，以应对游戏启动时的重置。工具使用普通进程启动和公开的 `user32.dll` 窗口 API：不注入 DLL、不读取或修改游戏内存、不改游戏文件或注册表、不自动提权。

如果显示器工作区放不下目标客户区，窗口可能会超出屏幕，或被游戏限制在更小的尺寸。独占全屏、最大化、需要更高权限的窗口都不是受支持场景。「已确认」只表示 Windows 测得的客户区符合目标，不代表游戏的内部渲染分辨率。实际客户端的兼容性需要逐款验证。

如果提示「游戏需要管理员权限」，先退出设置台（已最小化时，从托盘右键退出），再右键设置台 EXE 选择「以管理员身份运行」。这是由 Windows 处理的手动提权；工具不会自动提权，也不会修改游戏权限。

应用、标题栏和托盘共用 [泡泡星图标](assets/viewport.ico)。[SVG 源稿](assets/viewport.svg) · [透明 PNG](assets/viewport.png)

## 构建与测试

在 Windows 10/11 x64、带有系统 .NET Framework 的环境下，在仓库根目录运行：

```powershell
powershell -NoProfile -File .\build.ps1
powershell -NoProfile -File .\build.ps1 -Test
```

不需要 .NET SDK、NuGet 或 Collapse 子模块。产物在 `bin/sprite-launcher.exe`。测试会检查界面与配置切换，并用临时窗口模拟游戏重置尺寸，不启动真正的游戏。界面截图保存在 `bin/studio-preview.png`。

## 项目结构

```text
src/            WinForms 源码
tests/          冒烟测试
assets/         泡泡星图标与 README 截图
build.ps1       零依赖构建脚本（调用系统 csc.exe）
release.ps1     打包、生成校验和并清理测试产物
app.manifest    DPI 感知与权限清单
```

## 贡献

欢迎 Issue 和 PR。提交前请：

1. 运行 `powershell -NoProfile -File .\build.ps1 -Test`，确保全部冒烟测试通过。
2. 涉及启动参数或窗口调整的改动，请在真实游戏上验证，并注明游戏与 Windows 版本。
3. 本工具只使用公开的 Win32 窗口 API；超出「不注入 DLL、不读写游戏内存、不修改游戏文件或注册表、不自动提权」范围的需求不会被接受。

`main` 分支对普通贡献者要求 PR；维护者保留直接推送权限。详见 [CONTRIBUTING.md](CONTRIBUTING.md)。

## 安全

如果你发现安全问题，请不要公开开 Issue，按 [SECURITY.md](SECURITY.md) 的方式私下报告。

## 许可证

本项目（包括 `src/`、`tests/`、`build.ps1` 以及 `assets/` 下的图标和截图）统一采用 [MIT License](LICENSE)。

Copyright © 2026 ember-hearted
