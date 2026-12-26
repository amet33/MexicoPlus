# Compile pour Revit 2025 et 2027, puis crée dist\MexicoPlus_BIM_Tools_Setup.exe. Revit non requis.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$nsis = Join-Path ${env:ProgramFiles(x86)} 'NSIS\makensis.exe'
if (-not (Test-Path $nsis)) { throw 'NSIS introuvable : https://nsis.sourceforge.io' }
if (Test-Path "$root\dist") { Remove-Item "$root\dist" -Recurse }
foreach ($config in 'R25', 'R27') {
    dotnet build "$root\src\MexicoPlus.Revit\MexicoPlus.Revit.csproj" -c $config -o "$root\dist\$config"
    if ($LASTEXITCODE -ne 0) { throw "Échec de compilation : $config" }
}
& $nsis /INPUTCHARSET UTF8 /DR25 /DR27 "$PSScriptRoot\setup.nsi"
if ($LASTEXITCODE -ne 0) { throw 'Échec de création du Setup.' }
