# 贡献指南

感谢提交 Issue 或 PR。

## 开发环境

- Windows 10/11 x64
- 系统自带的 .NET Framework 4.x（`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`）
- 不需要 .NET SDK、NuGet 或 Collapse 子模块

## 构建与测试

在仓库根目录运行：

```powershell
powershell -NoProfile -File .\build.ps1
powershell -NoProfile -File .\build.ps1 -Test
```

`-Test` 会运行 4 组冒烟测试，并把报告和界面截图写到 `bin/`。提交 PR 前请确保全部通过。

## 代码约束

- 源码必须能被系统自带的 `csc.exe` 编译（C# 5 / .NET Framework 4.x），不要引入 NuGet 包或需要 .NET SDK 的语法、工具。
- 只使用公开的 Win32 窗口 API；不注入 DLL、不读写游戏内存、不修改游戏文件或注册表、不自动提权。
- 不要提交 `bin/` 下的构建产物。

## 提交 PR

1. 从 `main` 开分支，PR 目标为 `main`。
2. 说明改动内容、原因和验证方式。
3. 涉及启动参数或窗口调整的改动，请在真实游戏上验证，并注明游戏和 Windows 版本。
4. 界面改动请附截图。

`main` 分支已开启保护：普通贡献者必须通过 PR 合入；维护者保留直接推送权限。

## 发布（维护者）

1. 更新 `src/AssemblyInfo.cs` 的版本，运行 `build.ps1 -Test`，并确认该提交在 `main` 上通过 GitHub 检查。
2. 给该提交打对应的 `vX.Y.Z` 标签并推送（例如 `git tag v0.1.0`、`git push origin v0.1.0`）。
3. 标签触发的工作流会重新构建并运行冒烟测试，仅在测试通过且 EXE 内嵌版本与标签一致时发布 GitHub Release，附件为测试构建产出的 `sprite-launcher.exe` 和 `SHA256SUMS.txt`。

## 许可证

提交的代码与素材默认按 [MIT License](LICENSE) 授权。
