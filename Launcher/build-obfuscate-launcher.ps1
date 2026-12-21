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

$frameworkRoot = Join-Path $env:ProgramFiles "dotnet\shared\Microsoft.WindowsDesktop.App"
$framework = Get-ChildItem -LiteralPath $frameworkRoot -Directory |
    Where-Object { $_.Name -match '^\d+\.\d+\.\d+' } |
    Sort-Object { [version]$_.Name } -Descending |
    Select-Object -First 1

if ($null -eq $framework) {
    throw "Could not locate Microsoft.WindowsDesktop.App under $frameworkRoot"
}

New-Item -ItemType Directory -Path $outputPath -Force | Out-Null

[xml]$config = Get-Content -LiteralPath $configPath -Raw
foreach ($name in @("InPath", "OutPath", "ExtraFrameworkFolders", "LogFile")) {
    $node = $config.SelectSingleNode("/Obfuscator/Var[@name='$name']")
    if ($null -eq $node) {
        $node = $config.CreateElement("Var")
        $node.SetAttribute("name", $name)
        [void]$config.DocumentElement.AppendChild($node)
    }

    switch ($name) {
        "InPath" { $node.SetAttribute("value", $inputPath) }
        "OutPath" { $node.SetAttribute("value", $outputPath) }
        "ExtraFrameworkFolders" { $node.SetAttribute("value", $framework.FullName) }
        "LogFile" { $node.SetAttribute("value", $logPath) }
    }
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

    Write-Host "[Syndicate] Obfuscar framework folder: $($framework.FullName)"
    Write-Host "[Syndicate] Obfuscar input: $inputPath"
    Write-Host "[Syndicate] Obfuscar output: $outputPath"
    & dotnet tool run obfuscar.console -v:detailed $generatedConfig
    if ($LASTEXITCODE -ne 0) {
        throw "Obfuscar failed with exit code $LASTEXITCODE. See $logPath"
    }
}
finally {
    Pop-Location
}

$obfuscatedAssembly = Join-Path $outputPath "SyndicateLauncher.dll"
if (!(Test-Path -LiteralPath $obfuscatedAssembly -PathType Leaf)) {
    throw "Obfuscar exited without producing $obfuscatedAssembly. See $logPath"
}

Write-Host "[Syndicate] Obfuscar produced $obfuscatedAssembly"
