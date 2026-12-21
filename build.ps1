<#
.SYNOPSIS
  Builds, tests, publishes, zips, and (if Inno Setup is installed)
  compiles the installer for Show Desktop on One Monitor.

.EXAMPLE
  .\build.ps1

.EXAMPLE
  .\build.ps1 -InnoSetupPath "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$InnoSetupPath = ""
)

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

$project = "ShowDesktopOneMonitor\ShowDesktopOneMonitor.csproj"
$solution = "ShowDesktopOneMonitor.sln"
$publishDir = "publish"
$distDir = "dist"
$outputDir = "Output"

# --- Version from the project file -------------------------------------------
[xml]$projectXml = Get-Content -LiteralPath $project -Raw
$version = $projectXml.Project.PropertyGroup.Version | Select-Object -First 1
if (-not $version) { $version = "2.0.0" }
Write-Host "Version: $version"

# --- Tests --------------------------------------------------------------------
Write-Host "Running tests..."
dotnet test $solution -c $Configuration
if ($LASTEXITCODE -ne 0) { throw "Tests failed." }

# --- Publish (self-contained single exe, no runtime/admin needed) -------------
Write-Host "Publishing..."
dotnet publish $project -c $Configuration -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "Publish failed." }

$exe = Join-Path $publishDir "ShowDesktopOneMonitor.exe"
if (-not (Test-Path -LiteralPath $exe)) { throw "Published exe not found: $exe" }

# --- Zip artifact --------------------------------------------------------------
New-Item -ItemType Directory -Force -Path $distDir | Out-Null
$zipStage = Join-Path $distDir "zipstage"
if (Test-Path -LiteralPath $zipStage) { Remove-Item -Recurse -Force -LiteralPath $zipStage }
New-Item -ItemType Directory -Force -Path $zipStage | Out-Null
Copy-Item -LiteralPath $exe -Destination $zipStage
Copy-Item -LiteralPath "LICENSE" -Destination $zipStage
Copy-Item -LiteralPath "README.md" -Destination $zipStage

$zipName = "ShowDesktopOneMonitor-v$version-win-x64.zip"
$zipPath = Join-Path $distDir $zipName
if (Test-Path -LiteralPath $zipPath) { Remove-Item -Force -LiteralPath $zipPath }
Compress-Archive -Path (Join-Path $zipStage "*") -DestinationPath $zipPath
Remove-Item -Recurse -Force -LiteralPath $zipStage
Write-Host "Zip: $zipPath"

# --- Installer (optional, needs Inno Setup 6) ----------------------------------
function Find-InnoSetup {
    if ($InnoSetupPath -and (Test-Path -LiteralPath $InnoSetupPath)) {
        return $InnoSetupPath
    }
    $candidates = @(
        (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"),
        (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe"),
        (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 5\ISCC.exe"),
        (Join-Path $env:ProgramFiles "Inno Setup 5\ISCC.exe")
    )
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path -LiteralPath $candidate)) {
            return $candidate
        }
    }
    $command = Get-Command "iscc" -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    return $null
}

$iscc = Find-InnoSetup
if ($iscc) {
    Write-Host "Compiling installer with $iscc ..."
    New-Item -ItemType Directory -Force -Path $outputDir | Out-Null
    & $iscc "/DAppVersion=$version" "installer\ShowDesktopOneMonitor.iss"
    if ($LASTEXITCODE -ne 0) { throw "Installer compilation failed." }
    Write-Host "Installer: $outputDir\ShowDesktopOneMonitor-Setup-v$version.exe"
}
else {
    Write-Warning "Inno Setup (ISCC.exe) was not found, so the installer was skipped."
    Write-Warning "Install Inno Setup 6 from https://jrsoftware.org/isinfo.php and re-run this script."
}

Write-Host "Done."
Get-ChildItem -LiteralPath $distDir -File -ErrorAction SilentlyContinue | Select-Object Name, Length
Get-ChildItem -LiteralPath $outputDir -File -ErrorAction SilentlyContinue | Select-Object Name, Length
