# PERSONAL.md

个人偏好（使用者维护）。

## 开发流

- 本地：主工作区直接开发；需要隔离时开分支（`git switch -c <名字>`）。
- 远端：`main` 对其他人要求 PR；仓库管理员保留直接推送权限。
- 建好 GitHub 仓库后运行 `scripts/Enable-BranchProtection.ps1 -Repo <owner>/<repo>` 应用保护。
