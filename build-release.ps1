# build-release.ps1  -Rid win-x64 (default) | win-arm64 | linux-x64 | linux-arm64
#   win-*:   self-contained + framework-dependent channels -> Setup.exe + Portable.zip
#   linux-*: one self-contained channel -> AppImage + portable tar.gz; plays through the system VLC
# Channel names are the update feeds installed apps follow: never rename an existing one.
#   win-x64: full, fx | win-arm64: full-arm64, fx-arm64 | linux-x64: linux | linux-arm64: linux-arm64
param(
    [ValidateSet('win-x64', 'win-arm64', 'linux-x64', 'linux-arm64')][string]$Rid = 'win-x64',
    [switch]$SystemVlcOnly   # Windows: don't bundle LibVLC; rely on the user's installed VLC (much smaller)
)
$ErrorActionPreference = "Stop"

# Auto-detect repository root whether run from root or from scripts/
if (Test-Path (Join-Path $PSScriptRoot "NullWave.csproj")) {
    Set-Location $PSScriptRoot
} elseif (Test-Path (Join-Path $PSScriptRoot "../NullWave.csproj")) {
    Set-Location (Join-Path $PSScriptRoot "..")
}

Write-Host "========== NullWave Release Builder ==========" -ForegroundColor Cyan

# 1. Version from NullWave.csproj
$csproj = Get-Content "NullWave.csproj" -Raw
if ($csproj -match '<Version>(.*?)</Version>') { $version = $matches[1] }
else { $version = Read-Host "Enter version manually (e.g., is 0.6.3)" }
Write-Host "Version: v$version | Target: $Rid" -ForegroundColor Green

$isWindowsRid = $Rid -like 'win-*'
$arch = $Rid.Split('-')[1]                                 # x64 | arm64
$archTag = if ($arch -eq 'x64') { '' } else { "-$arch" }   # x64 keeps the original channel and file names
$mainExe = if ($isWindowsRid) { 'NullWave.exe' } else { 'NullWave' }

# vpk (Velopack CLI) must match the Velopack package the app references; CI runners don't have it.
if (-not (Get-Command vpk -ErrorAction SilentlyContinue)) {
    $props = Get-Content "Directory.Packages.props" -Raw
    if ($props -notmatch 'Include="Velopack" Version="([^"]+)"') { Write-Error "Velopack version not found in Directory.Packages.props." }
    $vpkVersion = $matches[1]
    Write-Host "Installing vpk $vpkVersion..." -ForegroundColor DarkGray
    dotnet tool install -g vpk --version $vpkVersion
    if ($LASTEXITCODE -ne 0) { Write-Error "Could not install vpk $vpkVersion." }
    $env:PATH = (Join-Path $HOME ".dotnet/tools") + [IO.Path]::PathSeparator + $env:PATH
}

$publishDir = "./publish-artifacts"
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
New-Item -ItemType Directory -Path $publishDir | Out-Null

$releasesDir = "./releases"
if (Test-Path $releasesDir) { Remove-Item $releasesDir -Recurse -Force }
New-Item -ItemType Directory -Path $releasesDir | Out-Null

function Get-DirSizeMB($p) {
    [math]::Round((Get-ChildItem $p -Recurse -File | Measure-Object Length -Sum).Sum / 1MB, 1)
}

function Prune-VlcPlugins {
    param([string]$VlcDir)
    if ($env:NULLWAVE_VLC_PRUNE -eq "off") {
        Write-Host "   VLC plugin pruning DISABLED (NULLWAVE_VLC_PRUNE=off)" -ForegroundColor DarkGray
        return
    }
    $plugins = Join-Path $VlcDir "plugins"
    if (-not (Test-Path $plugins)) { return }

    $beforeMb   = Get-DirSizeMB $VlcDir
    $beforeDlls = (Get-ChildItem $plugins -Recurse -Filter *.dll).Count

    # 1. Folders an audio-only player can never load (video/subtitle/OSD/streaming-out/lua).
    $dropFolders = @(
        "lua", "hrtfs",
        "plugins\lua", "plugins\keystore", "plugins\meta_engine",
        "plugins\visualization", "plugins\services_discovery",
        "plugins\video_chroma", "plugins\video_filter", "plugins\video_output", "plugins\video_splitter",
        "plugins\spu", "plugins\text_renderer",
        "plugins\stream_out", "plugins\stream_extractor", "plugins\mux", "plugins\access_output",
        "plugins\d3d9", "plugins\d3d11"
    )
    foreach ($rel in $dropFolders) {
        $p = Join-Path $VlcDir $rel
        if (Test-Path $p) { Remove-Item $p -Recurse -Force }
    }

    # 2. Import libraries are build-time only; the runtime never maps them.
    Get-ChildItem $VlcDir -Filter *.lib -File | Remove-Item -Force

    # 3. Whitelist per folder: keep only what audio playback can actually reach.
    $keep = @{
        "access" = @(
            "libfilesystem_plugin.dll", "libhttp_plugin.dll", "libhttps_plugin.dll",
            "libtcp_plugin.dll", "libudp_plugin.dll", "libimem_plugin.dll",
            "libattachment_plugin.dll", "libconcat_plugin.dll" )
        "demux" = @(
            "libadaptive_plugin.dll", "libmp4_plugin.dll", "libogg_plugin.dll", "libflacsys_plugin.dll",
            "libwav_plugin.dll", "libes_plugin.dll", "libplaylist_plugin.dll", "libasf_plugin.dll",
            "libaiff_plugin.dll", "libau_plugin.dll", "libcaf_plugin.dll", "libtta_plugin.dll",
            "libvoc_plugin.dll", "libxa_plugin.dll" )
        "codec" = @(
            "libavcodec_plugin.dll", "libmpg123_plugin.dll", "libflac_plugin.dll", "libopus_plugin.dll",
            "libvorbis_plugin.dll", "libspeex_plugin.dll", "libg711_plugin.dll", "liblpcm_plugin.dll",
            "libaraw_plugin.dll", "libadpcm_plugin.dll", "libmft_plugin.dll", "libdmo_plugin.dll",
            "libspdif_plugin.dll", "libddummy_plugin.dll" )
        "audio_filter" = @(
            "libaudio_format_plugin.dll", "libscaletempo_plugin.dll", "libscaletempo_pitch_plugin.dll",
            "libequalizer_plugin.dll", "libgain_plugin.dll", "libnormvol_plugin.dll", "libmono_plugin.dll",
            "libspeex_resampler_plugin.dll", "libugly_resampler_plugin.dll",
            "libtrivial_channel_mixer_plugin.dll", "libsimple_channel_mixer_plugin.dll" )
        "audio_mixer"  = @( "libfloat_mixer_plugin.dll", "libinteger_mixer_plugin.dll" )
        "audio_output" = @(
            "libdirectsound_plugin.dll", "libmmdevice_plugin.dll", "libwasapi_plugin.dll", "libwaveout_plugin.dll", "libadummy_plugin.dll" )
        "misc"          = @( "libxml_plugin.dll", "libgnutls_plugin.dll" )
        "stream_filter" = @(
            "libcache_read_plugin.dll", "libcache_block_plugin.dll", "libprefetch_plugin.dll",
            "libinflate_plugin.dll", "libskiptags_plugin.dll" )
        "packetizer" = @(
            "libpacketizer_mpegaudio_plugin.dll", "libpacketizer_mpeg4audio_plugin.dll",
            "libpacketizer_flac_plugin.dll", "libpacketizer_copy_plugin.dll" )
    }
    foreach ($folder in $keep.Keys) {
        $dir = Join-Path $plugins $folder
        if (-not (Test-Path $dir)) { continue }
        Get-ChildItem $dir -File | Where-Object { $_.Name -notin $keep[$folder] } | Remove-Item -Force
    }

    # 4. Fail the build loudly if a playback-critical file vanished (whitelist typo guard).
    $mustSurvive = @(
        "libvlc.dll", "libvlccore.dll",
        "plugins\access\libhttp_plugin.dll", "plugins\access\libfilesystem_plugin.dll",
        "plugins\demux\libes_plugin.dll", "plugins\demux\libmp4_plugin.dll", "plugins\demux\libadaptive_plugin.dll",
        "plugins\codec\libmpg123_plugin.dll", "plugins\codec\libavcodec_plugin.dll",
        "plugins\audio_filter\libaudio_format_plugin.dll",
        "plugins\audio_filter\libequalizer_plugin.dll", "plugins\audio_filter\libmono_plugin.dll",
        "plugins\audio_output\libmmdevice_plugin.dll",
        "plugins\audio_mixer\libfloat_mixer_plugin.dll"
    )
    foreach ($rel in $mustSurvive) {
        if (-not (Test-Path (Join-Path $VlcDir $rel))) {
            Write-Error "VLC prune removed a playback-critical file: $rel"
        }
    }

    $afterMb   = Get-DirSizeMB $VlcDir
    $afterDlls = (Get-ChildItem $plugins -Recurse -Filter *.dll).Count
    Write-Host ("   VLC pruned: {0} -> {1} plugin dlls | {2} MB -> {3} MB" -f $beforeDlls, $afterDlls, $beforeMb, $afterMb) -ForegroundColor DarkGray
}

function Trim-Publish($dir) {
    $vlc = Join-Path $dir "libvlc"
    if (-not $isWindowsRid) {
        # The LibVLC NuGet only carries Windows binaries; Linux plays through the distro's libvlc.
        if (Test-Path $vlc) { Remove-Item $vlc -Recurse -Force; Write-Host "   Removed Windows LibVLC (Linux uses system VLC)" -ForegroundColor DarkGray }
        Write-Host "   $dir is now $(Get-DirSizeMB $dir) MB" -ForegroundColor DarkYellow
        return
    }

    if ($SystemVlcOnly) {
        if (Test-Path $vlc) { Remove-Item $vlc -Recurse -Force; Write-Host "   Removed bundled LibVLC" -ForegroundColor DarkGray }
    } elseif (Test-Path $vlc) {
        Get-ChildItem $vlc -Directory | Where-Object Name -ne $Rid | ForEach-Object {
            Write-Host "   Removing LibVLC $($_.Name)" -ForegroundColor DarkGray
            Remove-Item $_.FullName -Recurse -Force
        }
        Prune-VlcPlugins (Join-Path $vlc $Rid)
    }

    $rt = Join-Path $dir "runtimes"
    if (Test-Path $rt) {
        Get-ChildItem $rt -Directory | Where-Object { $_.Name -notin "win", $Rid } | Remove-Item -Recurse -Force
    }

    if (-not $SystemVlcOnly) {
        foreach ($f in "libvlc.dll","libvlccore.dll","plugins") {
            if (-not (Test-Path (Join-Path $vlc "$Rid/$f"))) {
                Write-Error "LibVLC '$f' missing in $vlc/$Rid - the app would crash on startup."
            }
        }
    }
    Write-Host "   $dir is now $(Get-DirSizeMB $dir) MB" -ForegroundColor DarkYellow
}

function Publish-Build($outDir, $selfContained) {
    if (Test-Path $outDir) { Remove-Item $outDir -Recurse -Force }
    $readyToRun = if ($isWindowsRid) { "false" } else { "true" }   # Linux: precompiled startup (as before)
    dotnet publish NullWave.csproj -c Release -r $Rid --self-contained $selfContained `
        -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o $outDir -v q "-p:PublishReadyToRun=$readyToRun"
    if ($LASTEXITCODE -ne 0) { Write-Error "dotnet publish NullWave.csproj failed for $outDir." }
    Trim-Publish $outDir
}

function Copy-Installers-Windows($channel, $suffix) {
    $setup = Get-ChildItem "./releases" -Filter "*-$channel-Setup.exe" | Select-Object -First 1
    $zip   = Get-ChildItem "./releases" -Filter "*-$channel-Portable.zip" | Select-Object -First 1

    if (-not $setup) { Write-Error "No Setup.exe found for channel '$channel'." }
    Copy-Item $setup.FullName "$publishDir/NullWave-$version$suffix-Setup.exe"

    if ($zip) {
        if (-not $SystemVlcOnly) {
            Add-Type -AssemblyName System.IO.Compression.FileSystem
            $z = [IO.Compression.ZipFile]::OpenRead($zip.FullName)
            $ok = $z.Entries | Where-Object { $_.FullName -match "libvlc[\\/]$Rid[\\/]libvlc\.dll$" }
            $z.Dispose()
            if (-not $ok) { Write-Error "Portable zip ($channel) has no libvlc/$Rid/libvlc.dll." }
        }
        Copy-Item $zip.FullName "$publishDir/NullWave-$version$suffix-Portable.zip"
    }
}

function Copy-Installers-Linux($dir, $channel, $suffix) {
    $appImage = Get-ChildItem "./releases" -Filter "*.AppImage" | Select-Object -First 1
    if (-not $appImage) { Write-Error "No AppImage found for channel '$channel'." }
    Copy-Item $appImage.FullName "$publishDir/NullWave-$version$suffix.AppImage"

    # Portable build for users who don't want the AppImage (same files, no updater).
    tar -czf "$publishDir/NullWave-$version$suffix-Portable.tar.gz" -C $dir .
    if ($LASTEXITCODE -ne 0) { Write-Error "tar failed for the portable build." }
}

# Delta updates: with the previous release's package in ./releases, vpk pack also writes a small
# *-delta.nupkg, so installed apps download only what changed instead of the whole ~75 MB package.
function Get-PreviousRelease($channel) {
    # shortcut: CI only (GITHUB_ACTIONS); a local build ships full packages unless run with that env var set.
    if ($env:GITHUB_ACTIONS -ne 'true') { return }
    $dl = @('--repoUrl', 'https://github.com/ZenQuantDev/NullWave', '--channel', $channel, '--outputDir', './releases')
    if ($env:GITHUB_TOKEN) { $dl += @('--token', $env:GITHUB_TOKEN) }
    if ($version -like '*-*') { $dl += '--pre' }   # a beta builds its delta against the latest pre-release
    vpk download github @dl
    if ($LASTEXITCODE -ne 0) {
        Write-Host "   No previous '$channel' release to diff against: full package only." -ForegroundColor DarkGray
        $global:LASTEXITCODE = 0
    }
    # Rebuilding a version that is already released (a retag) can't diff against itself.
    if (Get-ChildItem "./releases" -Filter "*-$version-$channel-full.nupkg" -ErrorAction SilentlyContinue) {
        Write-Host "   $version is already released on '$channel': full package only." -ForegroundColor DarkGray
        foreach ($p in "releases.$channel.json", "RELEASES-$channel", "assets.$channel.json",
                       "*-$channel-full.nupkg", "*-$channel-delta.nupkg") {
            Get-ChildItem "./releases" -Filter $p -ErrorAction SilentlyContinue | Remove-Item -Force
        }
    }
}

function Pack-Channel($dir, $channel, $suffix, $extra) {
    Get-PreviousRelease $channel
    vpk pack --packId "NullWave" --packTitle "NullWave" --packVersion $version `
        --packDir $dir --mainExe $mainExe --outputDir "./releases" `
        --channel $channel --runtime $Rid @extra
    if ($LASTEXITCODE -ne 0) { Write-Error "vpk pack ($channel) failed." }

    if ($isWindowsRid) { Copy-Installers-Windows $channel $suffix }
    else { Copy-Installers-Linux $dir $channel $suffix }

    # Velopack update feed files go to GitHub with the installers.
    foreach ($p in "releases.$channel.json", "RELEASES-$channel", "assets.$channel.json",
                   "*-$version-$channel-full.nupkg", "*-$version-$channel-delta.nupkg") {
        Get-ChildItem "./releases" -Filter $p -ErrorAction SilentlyContinue | Copy-Item -Destination $publishDir
    }
}

dotnet clean -c Release -v q

if ($isWindowsRid) {
    # PASS 1: self-contained (bundles .NET)
    Write-Host "`n[1/4] Publishing self-contained $Rid build..." -ForegroundColor Yellow
    Publish-Build "./publish/full" "true"
    Write-Host "`n[2/4] Packing channel 'full$archTag'..." -ForegroundColor Yellow
    Pack-Channel "./publish/full" "full$archTag" "$archTag" @()

    # PASS 2: framework-dependent (installer fetches the .NET 10 Desktop Runtime if missing)
    Write-Host "`n[3/4] Publishing framework-dependent $Rid build..." -ForegroundColor Yellow
    Publish-Build "./publish/fx" "false"
    Write-Host "`n[4/4] Packing channel 'fx$archTag'..." -ForegroundColor Yellow
    Pack-Channel "./publish/fx" "fx$archTag" "$archTag-Framework" @("--framework", "net10.0-$arch-desktop")
} else {
    # Linux: one self-contained channel (Velopack's --framework bootstrapper is Windows-only).
    Write-Host "`n[1/2] Publishing self-contained $Rid build..." -ForegroundColor Yellow
    Publish-Build "./publish/linux" "true"
    Write-Host "`n[2/2] Packing channel 'linux$archTag'..." -ForegroundColor Yellow
    # The icon and the menu category go into the AppImage's .desktop file; without them Velopack's placeholder icon is used.
    Pack-Channel "./publish/linux" "linux$archTag" "-$Rid" @('--icon', './packaging/linux/nullwave.png', '--categories', 'AudioVideo;Audio;Player;Music')
}

# Checksums so users (and the release page) can verify downloads.
$sums = Get-ChildItem $publishDir -File | Where-Object { $_.Extension -in ".exe", ".zip", ".AppImage", ".gz" } |
    ForEach-Object { "{0}  {1}" -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name }
Set-Content "$publishDir/SHA256SUMS-$Rid.txt" $sums -Encoding ascii

Write-Host "`n[OK] Build complete. Upload ALL contents of 'publish-artifacts' to GitHub Releases." -ForegroundColor Green
Get-ChildItem $publishDir | Select-Object Name, @{N="Size(MB)";E={[math]::Round($_.Length/1MB,2)}} | Format-Table -AutoSize
