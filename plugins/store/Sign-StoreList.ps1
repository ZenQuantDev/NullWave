<#
.SYNOPSIS
    Signs every unsigned entry of a plugins.json and then the list itself. Run it on the maintainer PC only.
.DESCRIPTION
    An entry is unsigned while its signature is "TBD". Its package must be <PackageDir>/<id>-<version>.zip with the same
    SHA-256 as in the list. The key file is only passed on to NullWave.StoreSign; this script never opens it.
.EXAMPLE
    pwsh plugins/store/Sign-StoreList.ps1 -List artifacts/NullWave-plugins/plugins.json -KeyFile "$HOME\nullwave-store.key"
#>
param(
    [Parameter(Mandatory)] [string] $List,
    [Parameter(Mandatory)] [string] $KeyFile,
    [string] $PackageDir = "artifacts/store",
    [string] $PublicKey   # only for a trial run with another key
)
$ErrorActionPreference = 'Stop'
$List = (Resolve-Path $List).Path
$KeyFile = (Resolve-Path $KeyFile).Path
$project = Join-Path $PSScriptRoot '../../tools/NullWave.StoreSign'

function Invoke-StoreSign {
    $out = dotnet run --project $project -- @args
    if ($LASTEXITCODE -ne 0) { throw "StoreSign $($args[0]) failed." }
    $out
}

# Edited as text, not re-written as JSON, so nothing but the signatures changes.
$text = [IO.File]::ReadAllText($List)
foreach ($entry in ($text | ConvertFrom-Json).plugins | Where-Object signature -eq 'TBD') {
    $name = "$($entry.id)-$($entry.version)"
    $zip = (Resolve-Path (Join-Path $PackageDir "$name.zip")).Path
    if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $entry.sha256) { throw "$name.zip is not the package in the list (SHA-256 differs)." }
    $signature = ("{$(Invoke-StoreSign sign-package $zip --key-file $KeyFile)}" | ConvertFrom-Json).signature
    $unsigned = [regex]('("sha256":\s*"' + $entry.sha256 + '",\s*"signature":\s*)"TBD"')
    if ($unsigned.Matches($text).Count -ne 1) { throw "$name`: the signature line was not found." }
    $text = $unsigned.Replace($text, { param($m) $m.Groups[1].Value + '"' + $signature + '"' })
    Write-Host "Signed $name"
}
$before = [IO.File]::ReadAllBytes($List)
$sig = "$List.sig"
$sigBefore = if (Test-Path $sig) { [IO.File]::ReadAllBytes($sig) }
try {
    [IO.File]::WriteAllText($List, $text)
    Invoke-StoreSign sign-index $List --key-file $KeyFile
    $check = @('verify-index', $List)
    if ($PublicKey) { $check += '--public-key', $PublicKey }
    Invoke-StoreSign @check
}
catch {
    # A wrong key must not leave signatures behind: the next run would take them for done.
    [IO.File]::WriteAllBytes($List, $before)
    if ($sigBefore) { [IO.File]::WriteAllBytes($sig, $sigBefore) } elseif (Test-Path $sig) { Remove-Item $sig }
    throw "The list was not signed and is unchanged. Is this the right key? $_"
}
