[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$InputDirectory,
    [Parameter(Mandatory = $true)][string]$ProjectDirectory
)

$ErrorActionPreference = "Stop"

$inputPath = [IO.Path]::GetFullPath($InputDirectory)
$projectPath = [IO.Path]::GetFullPath($ProjectDirectory)
$toolRoot = Split-Path -Parent $projectPath
$outputPath = Join-Path $inputPath "obf"
$configPath = Join-Path $projectPath "obfuscar.xml"
$generatedConfig = Join-Path $inputPath "obfuscar.generated.xml"
$logPath = Join-Path $inputPath "obfuscar.log"

if (!(Test-Path -LiteralPath (Join-Path $inputPath "SyndicateLauncher.dll") -PathType Leaf)) {
    throw "Launcher assembly not found in $inputPath"
}

# Obfuscar 2.x resolves framework references through AssemblySearchPath.
# The shared runtime directory is not sufficient for WPF reference assemblies.
$dotnetRoot = Join-Path $env:ProgramFiles "dotnet"
$packsRoot = Join-Path $dotnetRoot "packs"
$referencePaths = @($inputPath)

foreach ($packName in @("Microsoft.NETCore.App.Ref", "Microsoft.WindowsDesktop.App.Ref")) {
    $packRoot = Join-Path $packsRoot $packName
    if (!(Test-Path -LiteralPath $packRoot -PathType Container)) {
        throw "Required .NET reference pack was not found: $packRoot"
    }

    $pack = Get-ChildItem -LiteralPath $packRoot -Directory |
        Where-Object { $_.Name -match '^8\.' } |
        Sort-Object { [version]$_.Name } -Descending |
        Select-Object -First 1

    if ($null -eq $pack) {
        throw "No .NET 8 reference pack was found under $packRoot"
    }

    $referenceDirectory = Join-Path $pack.FullName "ref\net8.0"
    if (!(Test-Path -LiteralPath $referenceDirectory -PathType Container)) {
        throw "Reference assembly directory was not found: $referenceDirectory"
    }

    $referencePaths += $referenceDirectory
}

New-Item -ItemType Directory -Path $outputPath -Force | Out-Null

[xml]$config = Get-Content -LiteralPath $configPath -Raw
foreach ($name in @("InPath", "OutPath", "LogFile")) {
    $node = $config.SelectSingleNode("/Obfuscator/Var[@name='$name']")
    if ($null -eq $node) {
        $node = $config.CreateElement("Var")
        $node.SetAttribute("name", $name)
        [void]$config.DocumentElement.AppendChild($node)
    }

    switch ($name) {
        "InPath" { $node.SetAttribute("value", $inputPath) }
        "OutPath" { $node.SetAttribute("value", $outputPath) }
        "LogFile" { $node.SetAttribute("value", $logPath) }
    }
}

# Remove any stale search paths so repeated local builds remain deterministic.
foreach ($existing in @($config.SelectNodes("/Obfuscator/AssemblySearchPath"))) {
    [void]$config.DocumentElement.RemoveChild($existing)
}

foreach ($referencePath in $referencePaths) {
    $searchPath = $config.CreateElement("AssemblySearchPath")
    $searchPath.SetAttribute("path", $referencePath)
    [void]$config.DocumentElement.AppendChild($searchPath)
}

$module = $config.SelectSingleNode("/Obfuscator/Module[@file]")
if ($null -eq $module) {
    throw "Obfuscar configuration does not contain a Module element."
}
$module.SetAttribute("file", '$(InPath)\SyndicateLauncher.dll')

$config.Save($generatedConfig)

Push-Location $toolRoot
try {
    Write-Host "[Syndicate] Restoring the pinned local Obfuscar tool..."
    & dotnet tool restore
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet tool restore failed with exit code $LASTEXITCODE"
    }

    Write-Host "[Syndicate] Obfuscar input: $inputPath"
    Write-Host "[Syndicate] Obfuscar output: $outputPath"
    Write-Host "[Syndicate] Obfuscar assembly search paths:"
    $referencePaths | ForEach-Object { Write-Host "  $_" }
    Write-Host "[Syndicate] Generated Obfuscar config: $generatedConfig"

    # Obfuscar writes its own LogFile from the generated config. Do not pipe
    # stdout/stderr through Tee-Object to that same path: it locks the file
    # while Obfuscar attempts to write its mapping and log.
    & dotnet tool run obfuscar.console $generatedConfig
    if ($LASTEXITCODE -ne 0) {
        throw "Obfuscar failed with exit code $LASTEXITCODE. Full output: $logPath"
    }
}
finally {
    Pop-Location
}

$obfuscatedAssembly = Join-Path $outputPath "SyndicateLauncher.dll"
if (!(Test-Path -LiteralPath $obfuscatedAssembly -PathType Leaf)) {
    throw "Obfuscar exited without producing $obfuscatedAssembly. Full output: $logPath"
}

Write-Host "[Syndicate] Obfuscar produced $obfuscatedAssembly"
