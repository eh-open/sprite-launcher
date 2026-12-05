param([switch]$Test, [string]$OutputDirectory = (Join-Path $PSScriptRoot 'bin'))
$ErrorActionPreference = 'Stop'

# The Windows inbox .NET Framework compiler is sufficient; no SDK or NuGet packages are needed.
$framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
if (!(Test-Path -LiteralPath $csc)) { throw 'The Windows .NET Framework x64 compiler was not found.' }

$bin = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
New-Item -Path $bin -ItemType Directory -Force | Out-Null
$manifest = Join-Path $PSScriptRoot 'app.manifest'
$icon = Join-Path $PSScriptRoot 'assets/viewport.ico'
$sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' | ForEach-Object FullName)
$common = @('/nologo', '/noconfig', '/utf8output', '/codepage:65001', '/warnaserror+', '/optimize+', '/target:winexe', ('/win32manifest:' + $manifest), ('/win32icon:' + $icon))
foreach ($name in @('viewport','blink')) {
    $asset = Join-Path $PSScriptRoot ("assets/$name.png")
    $common += ('/resource:' + $asset + ',Pet.' + $name)
}
$refs = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Web.Extensions.dll') | ForEach-Object { '/r:' + (Join-Path $framework $_) }

$exe = Join-Path $bin 'sprite-launcher.exe'
& $csc @common @refs '/main:SpriteLauncher.Program' ('/out:' + $exe) @sources
if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }
Write-Host $exe

if ($Test) {
    $tests = Join-Path $PSScriptRoot 'tests/SmokeTests.cs'
    $runner = Join-Path $bin 'sprite-launcher.SmokeTests.exe'
    & $csc @common @refs '/main:SpriteLauncher.SmokeTests' ('/out:' + $runner) @sources $tests
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
    $report = Join-Path $bin 'smoke-tests.txt'
    Remove-Item -LiteralPath $report -ErrorAction SilentlyContinue
    $result = Start-Process -FilePath $runner -WorkingDirectory $bin -Wait -PassThru
    if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 }
    if ($result.ExitCode -ne 0) { throw 'Smoke tests failed.' }
}
