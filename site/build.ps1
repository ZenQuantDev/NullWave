<#
.SYNOPSIS
    Builds the website into a folder: plain HTML and CSS, nothing loaded from other sites (docs/FUTURE-DESIGN.md 21).
    The text pages are the repository's own Markdown files, so they are never copied by hand.
.EXAMPLE
    pwsh site/build.ps1 -Out site-out
    Then open site-out/index.html. -ReleaseJson <file> uses a saved GitHub answer instead of asking the API.
#>
param([string] $Out = "site-out", [string] $ReleaseJson)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$repo = 'https://github.com/ZenQuantDev/NullWave'
$enc = [System.Net.WebUtility]

if (Test-Path $Out) { Remove-Item $Out -Recurse -Force }
$img = New-Item -ItemType Directory -Force (Join-Path $Out 'img')
Copy-Item (Join-Path $PSScriptRoot 'style.css') $Out
Copy-Item (Join-Path $root 'Assets/Logo/nullwave.svg'), (Join-Path $root 'Assets/Logo/nullwave-256.png') $img
foreach ($s in 'library-dark', 'library-light', 'now-playing', 'playlist-dark') { Copy-Item (Join-Path $root "docs/screenshots/$s.png") $img }

# The newest stable release: names, sizes and SHA-256 come from GitHub, nothing is typed by hand.
$release = if ($ReleaseJson) { Get-Content $ReleaseJson -Raw | ConvertFrom-Json } else {
    $headers = @{ 'User-Agent' = 'NullWave-site' }
    if ($env:GITHUB_TOKEN) { $headers.Authorization = "Bearer $env:GITHUB_TOKEN" }
    Invoke-RestMethod 'https://api.github.com/repos/ZenQuantDev/NullWave/releases/latest' -Headers $headers
}
$version = $release.tag_name

# Markdown file -> page. Links between these files become links between pages; other repository files link to GitHub.
$pages = [ordered]@{
    'docs/GUIDE.md'               = @{ page = 'guide.html';     title = 'Guide' }
    'CHANGELOG.md'                = @{ page = 'changelog.html'; title = 'Changelog' }
    'PRIVACY.md'                  = @{ page = 'privacy.html';   title = 'Privacy' }
    'docs/CODE-SIGNING-POLICY.md' = @{ page = 'signing.html';   title = 'Code signing policy' }
}
$menu = [ordered]@{ 'download.html' = 'Download'; 'guide.html' = 'Guide'; 'changelog.html' = 'Changelog'; 'privacy.html' = 'Privacy' }
$template = Get-Content (Join-Path $PSScriptRoot 'template.html') -Raw

function Write-Page([string] $file, [string] $title, [string] $description, [string] $body) {
    $nav = ($menu.GetEnumerator() | ForEach-Object {
        $here = if ($_.Key -eq $file) { ' aria-current="page"' } else { '' }
        "<li><a href=`"$($_.Key)`"$here>$($_.Value)</a></li>"
    }) -join ''
    $full = if ($title) { "$title - NullWave" } else { 'NullWave, a music player and organizer for Windows and Linux' }
    $html = $template.Replace('{{title}}', $enc::HtmlEncode($full)).Replace('{{description}}', $enc::HtmlEncode($description)).Replace('{{nav}}', $nav).Replace('{{body}}', $body)
    [IO.File]::WriteAllText((Join-Path (Resolve-Path $Out) $file), $html)
}

function Convert-Link([string] $href, [string] $from) {
    if ($href -match '^(https?:|mailto:|#)') { return $href }
    $path, $anchor = $href -split '#', 2
    $dir = Split-Path $from -Parent
    $full = [IO.Path]::GetRelativePath($root, [IO.Path]::GetFullPath((Join-Path $root $dir $path))).Replace('\', '/')
    $hash = if ($anchor) { "#$anchor" } else { '' }
    if ($pages.Contains($full)) { return $pages[$full].page + $hash }
    return "$repo/blob/main/$full$hash"
}

# The files link to sections the way GitHub names them, which is not how the converter does.
function Set-GitHubIds([string] $html) {
    $seen = @{}
    [regex]::Replace($html, '(?s)<h([1-6])[^>]*>(.*?)</h\1>', {
        param($m)
        $text = $enc::HtmlDecode([regex]::Replace($m.Groups[2].Value, '<[^>]+>', ''))
        $id = [regex]::Replace($text.Trim().ToLowerInvariant(), '[^\p{L}\p{N}\p{M}_\- ]', '').Replace(' ', '-')
        $n = $seen[$id]; $seen[$id] = 1 + $n
        if ($n) { $id = "$id-$n" }
        "<h$($m.Groups[1].Value) id=`"$($enc::HtmlEncode($id))`">$($m.Groups[2].Value)</h$($m.Groups[1].Value)>"
    })
}

foreach ($source in $pages.Keys) {
    $html = Set-GitHubIds (ConvertFrom-Markdown -Path (Join-Path $root $source)).Html
    $html = [regex]::Replace($html, 'href="([^"]*)"', { param($m) 'href="' + (Convert-Link $m.Groups[1].Value $source) + '"' })
    $html = $html.Replace('<table>', '<div class="table"><table>').Replace('</table>', '</table></div>')
    Write-Page $pages[$source].page $pages[$source].title "NullWave: $($pages[$source].title)" $html
}

Write-Page 'index.html' '' 'Free music player and organizer for Windows and Linux: local files, YouTube, SoundCloud and Bandcamp in one library. No accounts, no tracking.' `
    ((Get-Content (Join-Path $PSScriptRoot 'index.body.html') -Raw).Replace('{{version}}', $enc::HtmlEncode($version)))

# What each kind of file is, most common first. A file that matches none (update feed files) is not shown.
$kinds = @(
    @{ os = 'Windows'; match = '^NullWave-[\d.]+-Setup\.exe$';                      text = 'Installer (most PCs)' }
    @{ os = 'Windows'; match = '^NullWave-[\d.]+-Portable\.zip$';                   text = 'Portable, no installation' }
    @{ os = 'Windows'; match = '^NullWave-[\d.]+-arm64-Setup\.exe$';                text = 'Installer for ARM PCs' }
    @{ os = 'Windows'; match = '^NullWave-[\d.]+-arm64-Portable\.zip$';             text = 'Portable for ARM PCs' }
    @{ os = 'Windows'; match = '^NullWave-[\d.]+-Framework-Setup\.exe$';            text = 'Small installer, needs the .NET 10 Desktop Runtime' }
    @{ os = 'Linux';   match = '^NullWave-[\d.]+-linux-x64\.AppImage$';             text = 'AppImage (most PCs)' }
    @{ os = 'Linux';   match = '^NullWave-[\d.]+-linux-x64-Portable\.tar\.gz$';     text = 'Archive' }
    @{ os = 'Linux';   match = '^NullWave-[\d.]+-linux-arm64\.AppImage$';           text = 'AppImage for ARM' }
    @{ os = 'Linux';   match = '^NullWave-[\d.]+-linux-arm64-Portable\.tar\.gz$';   text = 'Archive for ARM' }
)
$body = "<h1>Download NullWave $($enc::HtmlEncode($version))</h1>`n<p>NullWave needs <strong>VLC</strong> to play music and <strong>yt-dlp</strong> to save songs from links. The setup window on the first start shows what is missing. The installers are not signed yet, so Windows may show a warning.</p>`n"
foreach ($os in 'Windows', 'Linux') {
    $rows = foreach ($k in $kinds | Where-Object os -EQ $os) {
        $a = $release.assets | Where-Object name -Match $k.match | Select-Object -First 1
        if (-not $a) { continue }
        if (-not $a.browser_download_url.StartsWith("$repo/releases/download/")) { throw "Unexpected download address: $($a.browser_download_url)" }
        $sha = if ($a.digest) { "<code>$($enc::HtmlEncode($a.digest.Replace('sha256:', '')))</code>" } else { 'see the release page' }
        "<tr><td>$($k.text)</td><td><a href=`"$($enc::HtmlEncode($a.browser_download_url))`">$($enc::HtmlEncode($a.name))</a><br>$([math]::Round($a.size / 1MB)) MB</td><td>$sha</td></tr>"
    }
    if (-not $rows) { throw "The release $version has no files for $os." }
    $body += "<h2>$os</h2>`n<div class=`"table`"><table><thead><tr><th scope=`"col`">For</th><th scope=`"col`">File</th><th scope=`"col`">SHA-256</th></tr></thead><tbody>$($rows -join "`n")</tbody></table></div>`n"
}
$body += "<p>All files and notes: <a href=`"$($enc::HtmlEncode($release.html_url))`">release page on GitHub</a>. More about installing: <a href=`"guide.html#installation`">guide</a>.</p>"
Write-Page 'download.html' 'Download' "Download NullWave $version for Windows and Linux" $body

# Checks: links inside the site resolve, images exist and have alt text, nothing is loaded from another site.
$problems = @()
$ids = @{}
foreach ($f in Get-ChildItem $Out -Filter *.html) { $ids[$f.Name] = [regex]::Matches((Get-Content $f -Raw), '\bid="([^"]+)"') | ForEach-Object { $_.Groups[1].Value } }
foreach ($f in Get-ChildItem $Out -Filter *.html) {
    $text = Get-Content $f -Raw
    if ($text.Contains('{{')) { $problems += "$($f.Name): a placeholder was not filled in" }
    foreach ($m in [regex]::Matches($text, '<a\b[^>]*\bhref="([^"]*)"')) {
        $href = $m.Groups[1].Value
        if ($href -match '^(https?:|mailto:)') { continue }
        $page, $anchor = $href -split '#', 2
        if (-not $page) { $page = $f.Name }
        if (-not $ids.ContainsKey($page)) { $problems += "$($f.Name): no page $href" }
        elseif ($anchor -and $ids[$page] -cnotcontains $anchor) { $problems += "$($f.Name): no section $href" }
    }
    foreach ($m in [regex]::Matches($text, '<(img|script|iframe|link|source)\b[^>]*>')) {
        $tag = $m.Value
        if ($tag -match '\b(src|href)="(https?:)?//') { $problems += "$($f.Name): loads from another site: $tag" }
        if ($tag -match '^<script|^<iframe') { $problems += "$($f.Name): not allowed: $tag" }
        if ($tag -match '^<img' -and $tag -notmatch '\balt="') { $problems += "$($f.Name): image without alt text: $tag" }
        if ($tag -match '^<img[^>]*\bsrc="([^"]+)"' -and -not (Test-Path (Join-Path $Out $Matches[1]))) { $problems += "$($f.Name): missing image $($Matches[1])" }
    }
}
if ($problems) { $problems | ForEach-Object { Write-Host "ERROR: $_" }; exit 1 }
Write-Host "Built $((Get-ChildItem $Out -Filter *.html).Count) pages for $version in $Out"
