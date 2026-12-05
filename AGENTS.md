# AGENTS.md

## 项目

sprite-launcher（游戏窗口设置台，应用名 `sprite-launcher`）：独立 Windows 小工具，把游戏窗口客户区调整为默认 2520×1080，并带桌面宠物启动器。

## 常用命令

- 构建：`powershell -NoProfile -File .\build.ps1`
- 构建 + 冒烟测试：`powershell -NoProfile -File .\build.ps1 -Test`
- 本地发布包 + 清理产物：`powershell -NoProfile -File .\release.ps1`

## 硬约束

- 只使用 Windows 自带 .NET Framework 4.x 的 `csc.exe` 编译；不引入 .NET SDK、NuGet 或第三方依赖。
- 只使用公开的 Win32 窗口 API；不注入 DLL、不读写游戏内存、不修改游戏文件或注册表、不自动提权。
- 提交前运行 `build.ps1 -Test`。

## 场景

- 需要本机习惯（开发流等） → `PERSONAL.md`（存在才读）
- 贡献流程与代码约束 → `CONTRIBUTING.md`
