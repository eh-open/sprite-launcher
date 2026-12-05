# 安全政策

## 支持范围

只维护 `main` 分支的最新代码。

## 报告漏洞

请通过 GitHub 的私密漏洞报告功能提交：

https://github.com/eh-open/resolution-launcher/security/advisories/new

不要在公开 Issue 中披露漏洞细节。报告时请附上：

- 受影响的版本 / 提交
- 复现步骤
- 影响范围（例如权限提升、任意文件写入）
- 你建议的修复方式（可选）

## 工具的安全边界

本项目（应用名 `ResolutionLauncher`）是本地 Windows 工具，不联网、不自动提权。它只通过公开的 `user32.dll` 窗口 API 操作**本次直接启动的进程**的可见顶层窗口；不注入 DLL、不读写游戏内存、不修改游戏文件或注册表。任何声称突破这些边界的报告都欢迎。
