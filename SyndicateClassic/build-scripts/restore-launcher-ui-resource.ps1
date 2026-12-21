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
  Get-ChildItem -LiteralPath $backupRoot -Filter 'SyndicateLauncher.dll' -File -Recurse -ErrorAction SilentlyContinue |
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
if ($candidates.Count -eq 0) {
  throw "No prior SyndicateLauncher.dll was found. Provide the original runtime DLL or SyndicateLauncher.g.resources."
}

# Use the installed .NET 8 SDK to inspect the recovered .NET 8 assembly. This works even when the
# caller is Windows PowerShell 5.1, whose CLR cannot load the launcher's .NET 8 assembly directly.
$extractorDir = Join-Path $env:TEMP 'SyndicateLauncherUiResourceExtractor'
New-Item -ItemType Directory -Path $extractorDir -Force | Out-Null
$projectFile = Join-Path $extractorDir 'UiResourceExtractor.csproj'
$programFile = Join-Path $extractorDir 'Program.cs'
$projectText = @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
'@
$programText = @'
using System.Reflection;
if (args.Length != 3) return 64;
try
{
    var assembly = Assembly.LoadFile(Path.GetFullPath(args[0]));
    using var resource = assembly.GetManifestResourceStream(args[1]);
    if (resource is null)
    {
        Console.Error.WriteLine($"Resource not found: {args[1]}");
        return 3;
    }
    using var output = File.Create(args[2]);
    resource.CopyTo(output);
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex);
    return 2;
}
'@
[IO.File]::WriteAllText($projectFile, $projectText, [Text.UTF8Encoding]::new($false))
[IO.File]::WriteAllText($programFile, $programText, [Text.UTF8Encoding]::new($false))
$buildOutput = & dotnet build $projectFile --configuration Release --nologo 2>&1
if ($LASTEXITCODE -ne 0) {
  $buildOutput | ForEach-Object { Write-Host $_ }
  throw 'Could not build the small .NET 8 helper used to recover the original WPF resource.'
}
$extractorDll = Join-Path $extractorDir 'bin\Release\net8.0\UiResourceExtractor.dll'
$recovered = $false
foreach ($candidate in $candidates) {
  try {
    Remove-Item -LiteralPath $destination -Force -ErrorAction SilentlyContinue
    & dotnet $extractorDll $candidate $resourceName $destination
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $destination)) { continue }
    $bytes = [IO.File]::ReadAllBytes($destination)
    if ($bytes.Length -lt 8 -or $bytes[0] -ne 0xCE -or $bytes[1] -ne 0xCA -or $bytes[2] -ne 0xEF -or $bytes[3] -ne 0xBE) {
      Remove-Item -LiteralPath $destination -Force -ErrorAction SilentlyContinue
      Write-Warning "The resource extracted from '$candidate' is not a valid .NET .resources stream."
      continue
    }
    Write-Host "Recovered $resourceName from prior launcher assembly: $candidate" -ForegroundColor Green
    $recovered = $true
    break
  } catch {
    Write-Warning "Could not recover the WPF UI resource from '$candidate': $($_.Exception.Message)"
  }
}
if (!$recovered) {
  throw @"
The original compiled WPF UI resource '$resourceName' was not found.
The public source repository contains recovered C# code but omits this binary resource; its RECOVERY-NOTES.txt says it was preserved from the original runtime package.
Provide either:
  - the original SyndicateLauncher.g.resources file in the launcher source folder, or
  - the original runtime SyndicateLauncher.dll via -WpfResourceAssembly.
The script also checks Runtime\Backups and the existing Launcher folder automatically.
No launcher files have been installed or overwritten.
"@
}
