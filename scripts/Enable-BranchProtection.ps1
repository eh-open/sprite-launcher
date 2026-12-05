#!/usr/bin/env pwsh
<#
.SYNOPSIS
  为 main 分支开启 GitHub ruleset 保护。

.DESCRIPTION
  - 禁止删除、禁止 force-push
  - 其他人必须走 PR（0 个必需评审，可自行合并）
  - 仓库管理员（RepositoryRole 5）可以绕过，直接 push

.EXAMPLE
  pwsh -File .\scripts\Enable-BranchProtection.ps1 -Repo eh-open/resolution-launcher
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$Repo
)

$ErrorActionPreference = 'Stop'

$ruleset = @'
{
  "name": "protect-main",
  "target": "branch",
  "enforcement": "active",
  "conditions": {
    "ref_name": {
      "include": ["refs/heads/main"],
      "exclude": []
    }
  },
  "bypass_actors": [
    {
      "actor_id": 5,
      "actor_type": "RepositoryRole",
      "bypass_mode": "always"
    }
  ],
  "rules": [
    { "type": "deletion" },
    { "type": "non_fast_forward" },
    {
      "type": "pull_request",
      "parameters": {
        "required_approving_review_count": 0,
        "dismiss_stale_reviews_on_push": false,
        "require_code_owner_review": false,
        "require_last_push_approval": false,
        "required_review_thread_resolution": false
      }
    }
  ]
}
'@

$rulesets = gh api "repos/$Repo/rulesets" | ConvertFrom-Json
if ($LASTEXITCODE -ne 0) {
    throw "无法读取 $Repo 的 rulesets。请确认仓库已创建、gh 已登录，并且你有管理员权限。"
}

$existing = $rulesets | Where-Object { $_.name -eq 'protect-main' } | Select-Object -First 1
$temp = [System.IO.Path]::GetTempFileName()

try {
    Set-Content -LiteralPath $temp -Value $ruleset -Encoding ascii

    if ($existing) {
        gh api --method PUT "repos/$Repo/rulesets/$($existing.id)" --input $temp | Out-Null
        if ($LASTEXITCODE -ne 0) { throw '更新 ruleset 失败。' }
        Write-Host "已更新 $Repo 的 main 分支保护：其他人必须 PR，管理员可直推。"
    }
    else {
        gh api --method POST "repos/$Repo/rulesets" --input $temp | Out-Null
        if ($LASTEXITCODE -ne 0) { throw '创建 ruleset 失败。' }
        Write-Host "已开启 $Repo 的 main 分支保护：其他人必须 PR，管理员可直推。"
    }
}
finally {
    Remove-Item -LiteralPath $temp -ErrorAction SilentlyContinue
}
