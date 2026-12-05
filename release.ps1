[CmdletBinding(DefaultParameterSetName = 'Package')]
param(
    [Parameter(Mandatory, ParameterSetName = 'Publish')]
    [switch]$Publish,
    [Parameter(Mandatory, ParameterSetName = 'Publish')]
    [ValidatePattern('^v[0-9]+\.[0-9]+\.[0-9]+$')]
    [string]$Tag
)
$ErrorActionPreference = 'Stop'

$bin = Join-Path $PSScriptRoot 'bin'
$exeName = 'sprite-launcher.exe'
$exe = Join-Path $bin $exeName
$checksum = Join-Path $bin 'SHA256SUMS.txt'
$stage = $null

# The tag job downloads the EXE from its successful build-and-test job into bin/.
if ($Publish -and ($env:GITHUB_ACTIONS -ne 'true' -or $env:GITHUB_REF -cne "refs/tags/$Tag" -or !$env:GH_REPO)) {
    throw '-Publish is reserved for the GitHub Actions tag job. Push a vX.Y.Z tag to publish.'
}

try {
    $buildExe = $exe
    if (!$Publish) {
        # Do not overwrite a working package if the local build or smoke tests fail.
        $stage = Join-Path ([IO.Path]::GetTempPath()) ('sprite-launcher-' + [Guid]::NewGuid().ToString('N'))
        & (Join-Path $PSScriptRoot 'build.ps1') -Test -OutputDirectory $stage
        $buildExe = Join-Path $stage $exeName
    }

    $version = (Get-Item -LiteralPath $buildExe).VersionInfo.ProductVersion
    if ($version -notmatch '^[0-9]+\.[0-9]+\.[0-9]+$' -or ($Publish -and $Tag -cne "v$version")) {
        throw "Invalid executable version '$version' or mismatch with release tag '$Tag' (expected vX.Y.Z)."
    }

    $sha256 = [Security.Cryptography.SHA256]::Create()
    try {
        $stream = [IO.File]::OpenRead($buildExe)
        try { $hash = [BitConverter]::ToString($sha256.ComputeHash($stream)).Replace('-', '').ToLowerInvariant() }
        finally { $stream.Dispose() }
    }
    finally { $sha256.Dispose() }

    if (!$Publish) {
        New-Item -Path $bin -ItemType Directory -Force | Out-Null
        try { Copy-Item -LiteralPath $buildExe -Destination $exe -Force }
        catch { throw "Cannot replace '$exe'. If sprite-launcher is running, exit it from the system tray and retry. $($_.Exception.Message)" }
    }
    [IO.File]::WriteAllText($checksum, "$hash  $exeName`n", [Text.Encoding]::ASCII)

    if ($Publish) {
        $notes = Join-Path $PSScriptRoot 'scripts/release-notes.md'
        gh release create $Tag $exe $checksum --verify-tag --title "sprite-launcher $Tag" --generate-notes --notes-file $notes
        if ($LASTEXITCODE -ne 0) { throw 'GitHub Release publishing failed.' }
    }

    # Delete only known generated files. Keep any cache/reusable inputs and user files.
    $generated = @(
        'sprite-launcher.SmokeTests.exe', 'smoke-tests.txt',
        'ResolutionLauncher.exe', 'ResolutionLauncher.SmokeTests.exe',
        'studio-preview.png', 'settings-controls-preview.png', 'tray-preview.png', 'pocket-preview.png', 'peek-preview.png'
    )
    foreach ($name in $generated) {
        $path = Join-Path $bin $name
        if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path -Force }
    }
    if ($stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
    Write-Host "Package ready: $exe (v$version)"
    Write-Host "SHA-256: $checksum"
}
catch {
    if ($stage -and (Test-Path -LiteralPath $stage)) { Write-Warning "Build outputs kept for troubleshooting: $stage" }
    throw
}
