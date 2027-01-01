<#
.SYNOPSIS
    Builds a store plugin and packs it as <id>-<version>.zip for the NullWave-plugins release assets.
.EXAMPLE
    pwsh plugins/store/Pack-StorePlugin.ps1 -Project plugins/store/NullWave.Store.SomaFm
    Then sign it on the maintainer PC (the key never leaves it):
    dotnet run --project tools/NullWave.StoreSign -- sign-package <zip> --key-file "$HOME\nullwave-store.key"
#>
param(
    [Parameter(Mandatory)] [string] $Project,
    [string] $OutDir = "artifacts/store"
)
$ErrorActionPreference = 'Stop'
$projectDir = (Resolve-Path $Project).Path
$manifest = Get-Content (Join-Path $projectDir 'plugin.json') -Raw | ConvertFrom-Json
$csproj = Get-ChildItem $projectDir -Filter *.csproj | Select-Object -First 1

# Without symbols the dll does not name the folder it was built in.
dotnet build $csproj.FullName -c Release --nologo -v quiet --no-incremental -p:DebugType=none
if ($LASTEXITCODE -ne 0) { throw "Build failed." }

$bin = Join-Path $projectDir 'bin/Release/net10.0'
# The app supplies the contracts assembly; debug symbols are not shipped.
$files = Get-ChildItem $bin -File | Where-Object { $_.Name -notlike 'NullWave.Plugins.Contracts.*' -and $_.Extension -ne '.pdb' }
if (-not ($files.Name -contains 'plugin.json')) { throw "plugin.json is missing from the build output." }

New-Item -ItemType Directory -Force $OutDir | Out-Null
$zip = Join-Path (Resolve-Path $OutDir).Path "$($manifest.id)-$($manifest.version).zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path $files.FullName -DestinationPath $zip

$sha = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
Write-Host "Packed $zip"
Write-Host "Files: $($files.Name -join ', ')"
Write-Host "sha256: $sha"
Write-Host "Next: sign-package on the maintainer PC, upload the zip as release asset '$($manifest.id)-$($manifest.version)', add the entry, sign-index."
