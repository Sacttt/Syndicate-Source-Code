param(
  [Parameter(Mandatory = $true)][string]$Root,
  [Parameter(Mandatory = $true)][string]$SourceDirectory,
  [string]$AssemblyPath = ""
)
$ErrorActionPreference = 'Stop'
$resourceName = 'SyndicateLauncher.g.resources'
$destination = Join-Path $SourceDirectory $resourceName
if (Test-Path -LiteralPath $destination) {
  if ((Get-Item -LiteralPath $destination).Length -ge 8) {
    Write-Host "Found compiled launcher UI resource: $destination" -ForegroundColor Green
    return
  }
  Remove-Item -LiteralPath $destination -Force
}

$candidates = New-Object System.Collections.Generic.List[string]
if ($AssemblyPath) {
  if (!(Test-Path -LiteralPath $AssemblyPath -PathType Leaf)) {
    throw "The supplied WPF resource assembly does not exist: $AssemblyPath"
  }
  $candidates.Add((Resolve-Path -LiteralPath $AssemblyPath).Path)
}
$backupRoot = Join-Path $Root 'Runtime\Backups'
if (Test-Path -LiteralPath $backupRoot) {
  Get-ChildItem -LiteralPath $backupRoot -Filter 'SyndicateLauncher.dll' -File -Recurse |
    Sort-Object LastWriteTime -Descending |
    ForEach-Object { $candidates.Add($_.FullName) }
}
$currentDll = Join-Path $Root 'Launcher\SyndicateLauncher.dll'
if (Test-Path -LiteralPath $currentDll -PathType Leaf) { $candidates.Add($currentDll) }
$legacyDllRoot = Join-Path $Root 'Source'
if (Test-Path -LiteralPath $legacyDllRoot) {
  Get-ChildItem -LiteralPath $legacyDllRoot -Filter 'SyndicateLauncher.dll' -File -Recurse -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending |
    ForEach-Object { $candidates.Add($_.FullName) }
}

$seen = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
foreach ($candidate in $candidates) {
  if (!$seen.Add($candidate)) { continue }
  try {
    $assembly = [System.Reflection.Assembly]::LoadFile($candidate)
    $stream = $assembly.GetManifestResourceStream($resourceName)
    if ($null -eq $stream) { continue }
    try {
      $output = [System.IO.File]::Open($destination, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
      try { $stream.CopyTo($output) } finally { $output.Dispose() }
    } finally { $stream.Dispose() }
    $bytes = [System.IO.File]::ReadAllBytes($destination)
    if ($bytes.Length -lt 8 -or $bytes[0] -ne 0xCE -or $bytes[1] -ne 0xCA -or $bytes[2] -ne 0xEF -or $bytes[3] -ne 0xBE) {
      Remove-Item -LiteralPath $destination -Force -ErrorAction SilentlyContinue
      throw "The embedded resource in '$candidate' is not a valid .NET .resources stream."
    }
    Write-Host "Recovered $resourceName from prior launcher assembly: $candidate" -ForegroundColor Green
    return
  } catch {
    Write-Warning "Could not recover the WPF UI resource from '$candidate': $($_.Exception.Message)"
  }
}
throw @"
The original compiled WPF UI resource '$resourceName' was not found.
The public source repository contains recovered C# code but omits this binary resource; its RECOVERY-NOTES.txt says it was preserved from the original runtime package.
Provide either:
  - the original SyndicateLauncher.g.resources file in the launcher source folder, or
  - the original runtime SyndicateLauncher.dll via -WpfResourceAssembly.
The script also checks Runtime\Backups and the existing Launcher folder automatically.
No launcher files have been installed or overwritten.
"@
