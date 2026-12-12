param(
    [ValidateSet("", "Standalone", "FrameworkDependent")]
    [string]$Mode = "",
    [string]$Configuration = "Release",
    [string]$Platform = "x64",
    [string]$Runtime = "win-x64",
    [switch]$SkipInstallerCompile
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($Mode)) {
    Write-Host "Select installer build mode:" -ForegroundColor Cyan
    Write-Host "  [1] Standalone (self-contained, includes .NET runtime - larger, works on any PC)"
    Write-Host "  [2] FrameworkDependent (smaller, requires .NET 11 Desktop Runtime on target PC)"
    $choice = Read-Host "Enter 1 or 2 [default: 1]"
    if ($choice -eq "2") {
        $Mode = "FrameworkDependent"
    } else {
        $Mode = "Standalone"
    }
}

$IsSelfContained = ($Mode -eq "Standalone")
$SelfContainedArg = if ($IsSelfContained) { "true" } else { "false" }
$IsStandaloneDefine = if ($IsSelfContained) { "1" } else { "0" }

$RepoRoot = Split-Path -Parent $PSScriptRoot
$SrcRoot = Join-Path $RepoRoot "src"
$ReleaseDir = Join-Path $PSScriptRoot "Release"
$PluginsDir = Join-Path $ReleaseDir "plugins"

Write-Host "=== Borealis Installer Build Pipeline ===" -ForegroundColor Cyan
Write-Host "Mode: $Mode (SelfContained=$SelfContainedArg)"
Write-Host "RepoRoot: $RepoRoot"
Write-Host "ReleaseDir: $ReleaseDir"

if (Test-Path $ReleaseDir) {
    Remove-Item $ReleaseDir -Recurse -Force
}
New-Item -ItemType Directory -Path $ReleaseDir -Force | Out-Null
New-Item -ItemType Directory -Path $PluginsDir -Force | Out-Null

# 1. Build WinUI 3 UI (unpackaged) - note: dotnet publish breaks WindowsAppSDK unpackaged resources, so stage from the RID build output
Write-Host "`n[1/5] Building Borealis.UI.WinUI ($Mode)..." -ForegroundColor Yellow
$UiOutDir = Join-Path $SrcRoot "Borealis.UI.WinUI\bin\$Platform\$Configuration\net11.0-windows10.0.22621.0\$Runtime"
$UiObjDir = Join-Path $SrcRoot "Borealis.UI.WinUI\obj\$Platform\$Configuration"
if (Test-Path $UiOutDir) { Remove-Item $UiOutDir -Recurse -Force }
if (Test-Path $UiObjDir) { Remove-Item $UiObjDir -Recurse -Force }
dotnet build (Join-Path $SrcRoot "Borealis.UI.WinUI\Borealis.UI.WinUI.csproj") `
    -c $Configuration `
    -p:Platform=$Platform `
    -r $Runtime `
    --self-contained $SelfContainedArg
if ($LASTEXITCODE -ne 0) { throw "Failed to build Borealis.UI.WinUI" }

# 2. Build net472 players & utilities
Write-Host "`n[2/5] Building players and utilities..." -ForegroundColor Yellow
$net472Projects = @(
    "Borealis.Player.WebView2\Borealis.Player.WebView2.csproj",
    "Borealis.Player.Vlc\Borealis.Player.Vlc.csproj",
    "Borealis.Utility.Watchdog\Borealis.Utility.Watchdog.csproj",
    "Borealis.Utility.Screensaver\Borealis.Utility.Screensaver.csproj"
)
foreach ($proj in $net472Projects) {
    dotnet build (Join-Path $SrcRoot $proj) -c $Configuration -p:Platform=$Platform
    if ($LASTEXITCODE -ne 0) { throw "Failed to build $proj" }
}

$cmdPublishArgs = @(
    (Join-Path $SrcRoot "Borealis.Utility.Commandline\Borealis.Utility.Commandline.csproj"),
    "-c", $Configuration,
    "-r", $Runtime,
    "--self-contained", $SelfContainedArg
)
if (-not $IsSelfContained) {
    $cmdPublishArgs += "-p:PublishTrimmed=false"
}
dotnet publish @cmdPublishArgs
if ($LASTEXITCODE -ne 0) { throw "Failed to publish Borealis.Utility.Commandline" }

# 3. Publish Borealis core directly into installer config\Release
Write-Host "`n[3/5] Publishing Borealis core ($Mode)..." -ForegroundColor Yellow
dotnet publish (Join-Path $SrcRoot "Borealis\Borealis.csproj") `
    -c $Configuration `
    -p:Platform=$Platform `
    -r $Runtime `
    --self-contained $SelfContainedArg `
    -o $ReleaseDir
if ($LASTEXITCODE -ne 0) { throw "Failed to publish Borealis" }

# 4. Stage plugins into installer config\Release\plugins\
Write-Host "`n[4/5] Staging plugins..." -ForegroundColor Yellow
$UiTargetDir = Join-Path $PluginsDir "UI"
$WebView2TargetDir = Join-Path $PluginsDir "webview2"
$LibVlcTargetDir = Join-Path $PluginsDir "libvlc"
$WatchdogTargetDir = Join-Path $PluginsDir "Watchdog"

New-Item -ItemType Directory -Path $UiTargetDir, $WebView2TargetDir, $LibVlcTargetDir, $WatchdogTargetDir -Force | Out-Null

robocopy $UiOutDir $UiTargetDir /E /XD publish /NFL /NDL /NJH /NJS /NC /NS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "Failed to stage Borealis.UI.WinUI (robocopy exit code $LASTEXITCODE)" }

$WebView2Src = Join-Path $SrcRoot "Borealis.Player.WebView2\bin\$Platform\$Configuration\net472"
if (-not (Test-Path (Join-Path $WebView2Src "Borealis.Player.WebView2.exe"))) {
    $WebView2Src = Join-Path $SrcRoot "Borealis.Player.WebView2\bin\$Configuration\net472"
}
Copy-Item "$WebView2Src\*" $WebView2TargetDir -Recurse -Force

$LibVlcSrc = Join-Path $SrcRoot "Borealis.Player.Vlc\bin\$Platform\$Configuration\net472"
if (-not (Test-Path (Join-Path $LibVlcSrc "Borealis.Player.Vlc.exe"))) {
    $LibVlcSrc = Join-Path $SrcRoot "Borealis.Player.Vlc\bin\$Configuration\net472"
}
Copy-Item "$LibVlcSrc\*" $LibVlcTargetDir -Recurse -Force

$WatchdogSrc = Join-Path $SrcRoot "Borealis.Utility.Watchdog\bin\$Platform\$Configuration\net472\Borealis.Utility.Watchdog.exe"
if (-not (Test-Path $WatchdogSrc)) {
    $WatchdogSrc = Join-Path $SrcRoot "Borealis.Utility.Watchdog\bin\$Configuration\net472\Borealis.Utility.Watchdog.exe"
}
Copy-Item $WatchdogSrc (Join-Path $WatchdogTargetDir "Borealis.Watchdog.exe") -Force

# 5. Compile Inno Setup installer
Write-Host "`n[5/5] Compiling Inno Setup installer..." -ForegroundColor Yellow
if ($SkipInstallerCompile) {
    Write-Host "Skipping ISCC compilation (-SkipInstallerCompile). Release folder is ready at: $ReleaseDir" -ForegroundColor Green
    exit 0
}

$iscc = Get-Command iscc -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source
if (-not $iscc) {
    $candidates = @(
        "$env:ProgramFiles\Inno Setup\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup\ISCC.exe"
    )
    $iscc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}

if (-not $iscc) {
    Write-Warning "Inno Setup (ISCC.exe) was not found. Release files are staged at '$ReleaseDir'."
    Write-Host "Install Inno Setup from https://jrsoftware.org/isdl.php and run:" -ForegroundColor Cyan
    Write-Host "  iscc `"$(Join-Path $PSScriptRoot 'Script_x64.iss')`"" -ForegroundColor Cyan
    exit 0
}

$isccArgs = @("/DIsStandalone=$IsStandaloneDefine")
$csprojPath = Join-Path $SrcRoot "Borealis\Borealis.csproj"
[xml]$csprojXml = Get-Content $csprojPath
$appVersion = $csprojXml.Project.PropertyGroup.AssemblyVersion | Select-Object -First 1
if ($appVersion) {
    $isccArgs += "/DMyAppVersion=$appVersion"
}
$isccArgs += (Join-Path $PSScriptRoot "Script_x64.iss")

& $iscc @isccArgs
if ($LASTEXITCODE -ne 0) { throw "ISCC failed with exit code $LASTEXITCODE" }

Write-Host "`nInstaller created in: $(Join-Path $PSScriptRoot 'Output')" -ForegroundColor Green
