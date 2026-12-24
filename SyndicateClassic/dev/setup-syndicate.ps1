# First-time setup for the SyndicateClassic development runtime.
# Run from the Git checkout. This creates a separate runtime folder and never edits the checkout.
param([string]$Root = (Join-Path $env:USERPROFILE 'Documents\Syndicate'))
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$backendSource = Join-Path $repo 'backend'
$launcherBuild = Join-Path $repo 'build-scripts\build-launcher.ps1'

function Step([string]$message) {
  Write-Host ''
  Write-Host "== $message" -ForegroundColor Cyan
}
function Require-Command([string]$name, [string]$help) {
  if (!(Get-Command $name -ErrorAction SilentlyContinue)) {
    throw "$name was not found on PATH. $help"
  }
}
function Copy-SourceTree([string]$source, [string]$destination) {
  New-Item -ItemType Directory -Path $destination -Force | Out-Null
  $skip = @('node_modules', '.git', 'bin', 'obj', 'publish')
  Get-ChildItem -LiteralPath $source -Recurse -File -Force | Where-Object {
    $relative = $_.FullName.Substring($source.Length + 1)
    $parts = $relative.Split('\')
    ($parts | Where-Object { $skip -contains $_ }).Count -eq 0 -and
      $_.Name -notin @('.env', 'jwt.secret', 'tokens.json')
  } | ForEach-Object {
    $relative = $_.FullName.Substring($source.Length + 1)
    $target = Join-Path $destination $relative
    New-Item -ItemType Directory -Path (Split-Path $target -Parent) -Force | Out-Null
    Copy-Item -LiteralPath $_.FullName -Destination $target -Force
  }
}

if (Get-Process SyndicateLauncher -ErrorAction SilentlyContinue) {
  throw 'Close Syndicate Launcher before running first-time setup.'
}
if (!(Test-Path (Join-Path $backendSource 'package.json'))) { throw "Backend source not found: $backendSource" }
if (!(Test-Path $launcherBuild)) { throw "Launcher build script not found: $launcherBuild" }

Step 'Checking required tools'
Require-Command 'node' 'Install Node.js 24 LTS/current and reopen PowerShell.'
Require-Command 'npm' 'Install Node.js with npm and reopen PowerShell.'
Require-Command 'dotnet' 'Install the .NET 8 SDK from https://dotnet.microsoft.com/download/dotnet/8.0.'
$nodeVersion = (& node --version).Trim()
$sdkList = @(& dotnet --list-sdks 2>$null)
if ($LASTEXITCODE -ne 0 -or $sdkList.Count -eq 0) {
  throw @'
The dotnet command was found, but no .NET SDKs are installed or visible to this command.
You may have the .NET Runtime or Desktop Runtime installed; those cannot build the launcher.
Install the .NET 8 SDK (not just the runtime) from:
https://dotnet.microsoft.com/download/dotnet/8.0/
Then close and reopen PowerShell and run SETUP SYNDICATE.cmd again.
'@
}
$net8Sdks = @($sdkList | Where-Object { $_ -match '^8\.[0-9]+\.[0-9]+' })
if ($net8Sdks.Count -eq 0) {
  throw "The .NET SDK is installed, but no .NET 8 SDK was found. Detected SDKs: $($sdkList -join ', '). Install .NET 8 SDK from https://dotnet.microsoft.com/download/dotnet/8.0/."
}
Write-Host "Node.js: $nodeVersion"
Write-Host ".NET 8 SDK detected: $($net8Sdks -join ', ')"

$root = [IO.Path]::GetFullPath($Root)
$backendName = 'Syndicate-backend'
$backendTarget = Join-Path $root $backendName
$launcherTarget = Join-Path $root 'Launcher'
New-Item -ItemType Directory -Path $root, $launcherTarget, (Join-Path $root 'Runtime'), (Join-Path $root 'Source') -Force | Out-Null

Step 'Preparing backend files'
Copy-SourceTree $backendSource $backendTarget
$envFile = Join-Path $backendTarget '.env'
if (!(Test-Path $envFile)) {
  $example = Join-Path $backendTarget '.env.example'
  if (!(Test-Path $example)) { throw "Backend .env.example is missing: $example" }
  Copy-Item -LiteralPath $example -Destination $envFile
  Write-Host 'Created backend .env from .env.example. Local credentials were not copied from the repository.'
} else {
  Write-Host 'Keeping the existing backend .env.'
}

Step 'Installing backend dependencies'
Push-Location $backendTarget
try {
  npm install
  if ($LASTEXITCODE -ne 0) { throw "npm install failed with exit code $LASTEXITCODE." }
} finally {
  Pop-Location
}

Step 'Building and installing the launcher'
& $launcherBuild -Root $root
if ($LASTEXITCODE -ne 0) { throw "Launcher build failed with exit code $LASTEXITCODE." }

# Add a runtime-local starter that uses the Node.js installation already on PATH.
$startBackend = Join-Path $root 'START BACKEND.cmd'
$startContent = @'
@echo off
setlocal
cd /d "%~dp0Syndicate-backend"
where node >nul 2>nul
if errorlevel 1 (
  echo Node.js was not found on PATH. Install Node.js and reopen this window.
  pause
  exit /b 1
)
node src\index.js
echo.
echo Backend stopped. Check the message above.
pause
'@
[IO.File]::WriteAllText($startBackend, $startContent, (New-Object Text.UTF8Encoding($false)))

Step 'Checking MongoDB'
$mongo = Get-Command mongod -ErrorAction SilentlyContinue
if ($mongo) {
  Write-Host "MongoDB executable found: $($mongo.Source)"
} else {
  Write-Host 'MongoDB server was not found on PATH. Backend files and launcher are ready, but the backend will not connect until MongoDB is installed and running on 127.0.0.1:27028.' -ForegroundColor Yellow
}

Write-Host ''
Write-Host "Runtime created at: $root" -ForegroundColor Green
Write-Host 'Next: configure/start MongoDB, then start the backend from this runtime.'
Write-Host 'Backend folder: Syndicate-backend'
Write-Host 'Launcher folder: Launcher'
