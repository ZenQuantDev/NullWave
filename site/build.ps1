<#
.SYNOPSIS
    Builds the website into a folder: plain HTML and CSS, nothing loaded from other sites (docs/FUTURE-DESIGN.md 21).
    The text pages are the repository's own Markdown files, so they are never copied by hand.
.EXAMPLE
    pwsh site/build.ps1 -Out site-out
    Then open site-out/index.html. -ReleaseJson and -PluginsJson <file> use saved GitHub answers instead of asking.
    -Publish refuses to build when the newest release is not the version of this source, so the site never describes
    features that the download does not have.
#>
param([string] $Out = "site-out", [string] $ReleaseJson, [string] $PluginsJson, [switch] $Publish)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$repo = 'https://github.com/ZenQuantDev/NullWave'
$enc = [System.Net.WebUtility]
$address = 'https://zenquantdev.github.io/NullWave/'

if (Test-Path $Out) { Remove-Item $Out -Recurse -Force }
$img = New-Item -ItemType Directory -Force (Join-Path $Out 'img')
Copy-Item (Join-Path $PSScriptRoot 'style.css'), (Join-Path $PSScriptRoot 'theme.js'), (Join-Path $PSScriptRoot 'front.js'), (Join-Path $PSScriptRoot 'decor.js') $Out
# Browsers keep files for a while. A new page with the style kept from the last version looks broken, so the addresses change with the files.
$stamp = '?v=' + (Get-FileHash -InputStream ([IO.MemoryStream]::new([Text.Encoding]::UTF8.GetBytes((('style.css', 'theme.js', 'front.js', 'decor.js' | ForEach-Object { (Get-FileHash (Join-Path $PSScriptRoot $_)).Hash }) -join ''))))).Hash.Substring(0, 8).ToLowerInvariant()
$script = Join-Path (Resolve-Path $Out) 'theme.js'
[IO.File]::WriteAllText($script, [IO.File]::ReadAllText($script).Replace("load('front.js'", "load('front.js$stamp'").Replace("load('decor.js'", "load('decor.js$stamp'"))
Copy-Item (Join-Path $root 'Assets/Logo/nullwave.svg') $img
Copy-Item (Join-Path $PSScriptRoot 'img/*.webp'), (Join-Path $PSScriptRoot 'img/share.jpg') $img
Copy-Item (Join-Path $PSScriptRoot 'fonts'), (Join-Path $PSScriptRoot 'clips') $Out -Recurse

# The newest stable release: names, sizes and SHA-256 come from GitHub, nothing is typed by hand.
$release = if ($ReleaseJson) { Get-Content $ReleaseJson -Raw | ConvertFrom-Json } else {
    $headers = @{ 'User-Agent' = 'NullWave-site' }
    if ($env:GITHUB_TOKEN) { $headers.Authorization = "Bearer $env:GITHUB_TOKEN" }
    Invoke-RestMethod 'https://api.github.com/repos/ZenQuantDev/NullWave/releases/latest' -Headers $headers
}
$version = $release.tag_name
$source = 'v' + ([xml](Get-Content (Join-Path $root 'NullWave.csproj') -Raw)).SelectSingleNode('//Version').InnerText
if ($Publish -and $version -ne $source) { throw "The newest release is $version, but this source is $source. Publish the release first." }

# Markdown file -> page. Links between these files become links between pages; other repository files link to GitHub.
$pages = [ordered]@{
    'docs/GUIDE.md'               = @{ page = 'guide.html';     title = 'Guide'; about = 'How to install NullWave on Windows and Linux, which services need a key, how mood playlists work, and what to do when something fails.' }
    'CHANGELOG.md'                = @{ page = 'changelog.html'; title = 'Changelog'; about = 'What is new in each version of the NullWave music player: added features, changes and fixes.' }
    'PRIVACY.md'                  = @{ page = 'privacy.html';   title = 'Privacy'; about = 'What NullWave stores on your PC and every address it can contact, with the reason. No accounts, no tracking.' }
    'docs/CODE-SIGNING-POLICY.md' = @{ page = 'signing.html';   title = 'Code signing policy'; about = 'How NullWave releases are built and checked, and the state of code signing for the Windows installers.' }
    'DISCLAIMER.md'               = @{ page = 'disclaimer.html'; title = 'Disclaimer and terms of use'; about = 'Terms of use for NullWave: no warranty, what you may download, plugins and acceptable use.' }
    'SECURITY.md'                 = @{ page = 'security.html';  title = 'Security'; about = 'How to report a security problem in NullWave privately, and which versions get fixes.' }
    'THIRD-PARTY-NOTICES.md'      = @{ page = 'notices.html';   title = 'Third-party notices'; about = 'Licences and credits of the libraries, fonts and pictures that come with NullWave.' }
}
$menu = [ordered]@{ 'download.html' = 'Download'; 'plugins.html' = 'Plugins'; 'guide.html' = 'Guide'; 'changelog.html' = 'Changelog'; 'legal.html' = 'Legal' }
$template = Get-Content (Join-Path $PSScriptRoot 'template.html') -Raw

# The scenery: hills with spruces and small drawings (scenes/*.svg). Fixed formulas, like the bars.
# What is drawn more than once is in scenes/shared.svg (houses, people, animals) and scenes/props.svg (things of the seasons and special days), once per page; a scene shows it with <use href="#farm"/>.
# In a drawing, <g at="2690" room="118"> stands on the hill at that place (0,0 is the ground) and keeps spruces that far away. The middle is 2560:
# phones show about 2280 to 2840 of it, so the main things stand there. "{{ridge}}" puts the hill in front of what comes before it.
# <g at="2690" front="60" room="0"> stands on the land in front instead: 0 is the line of the far hill, 100 that of the near one.
function Get-Hill([int] $y, [double] $length, [double] $shift, [double] $x) { [int]($y + 26 * [math]::Sin($x / $length + $shift) + 12 * [math]::Sin($x / $length * 2.7 + $shift * 2)) }
function Get-Place([int] $x, $far, $near, [double] $front) { $y = Get-Hill @far $x; [int]($y + $(if ($front) { ((Get-Hill @near $x) - $y) * $front / 100 })) }
function Get-HillPath([int] $y, [double] $length, [double] $shift, [int] $bottom) { "M0 $bottom$((0..160 | ForEach-Object { "L$($_ * 32) $(Get-Hill $y $length $shift ($_ * 32))" }) -join '')V$($bottom)z" }
function Get-Spruces([int] $y, [double] $length, [double] $shift, $taken) {
    (0..127 | ForEach-Object {
        if ([math]::Sin($_ * 0.5 + $shift) + [math]::Sin($_ * 0.23 + 1) -lt 0.1) { return }   # groups with open land between them
        $x = [int]($_ * 40 + 14 * [math]::Sin($_ * 2.3)); $h = [int](44 + 22 * [math]::Sin($_ * 1.7)); $w = [int]($h / 4)
        if ($taken | Where-Object { [math]::Abs($x - $_.at) -lt $_.room }) { return }
        "M$x $((Get-Hill $y $length $shift $x) + 6 - $h)l$w $([int]($h * 0.45))h-$([int]($w / 3))l$w $([int]($h * 0.55))h-$(2 * (2 * $w - [int]($w / 3)))l$w -$([int]($h * 0.55))h-$([int]($w / 3))z"
    }) -join ''
}
function Get-Scene([string[]] $names, [object[]] $far, [object[]] $near, [int] $bottom, [string] $class, [string] $id) {
    $text = -join ($names | ForEach-Object { (Get-Content (Join-Path $PSScriptRoot "scenes/$_.svg") -Raw).Replace("`n", '').Replace("`r", '') })
    $places = '<g at="(\d+)"(?: front="(\d+)")? room="(\d+)"(?: class="([\w -]+)")?>'
    $taken = [regex]::Matches($text, $places) | ForEach-Object { @{ at = [int]$_.Groups[1].Value; room = [int]$_.Groups[3].Value } }
    $text = [regex]::Replace($text, $places, { param($m) $x = [int]$m.Groups[1].Value; "<g class=`"$($m.Groups[4].Value)$(if ($m.Groups[2].Success) { ' front' })`" transform=`"translate($x $((Get-Place $x $far $near ([double]"0$($m.Groups[2].Value)")) + 3))`">" }).Replace('<g class="" ', '<g ').Replace('" front"', '"front"')
    $ridge = "<use href=`"#t$id`" class=`"rim trees`" y=`"-4`"/><g class=`"trees`"><path id=`"t$id`" d=`"$(Get-Spruces @far $taken)`"/></g><use href=`"#h$id`" class=`"rim`" y=`"-3`"/><g class=`"$class`"><path id=`"h$id`" d=`"$(Get-HillPath @far $bottom)`"/></g>"
    if ($class -eq 'back') { $ridge = "<g class=`"back`">$ridge</g>" }
    if ($text.Contains('{{ridge}}')) { $text.Replace('{{ridge}}', $ridge) } else { $ridge + $text }
}
# The near hill, with the grass or the snow of the season fading into the colour below.
function Get-Near([object[]] $near, [int] $bottom, [string] $id) { "<g class=`"near`"><path id=`"n$id`" d=`"$(Get-HillPath @near $bottom)`"/></g><use href=`"#n$id`" fill=`"url(#turf)`"/>" }
# The drawings that a piece of SVG shows, and those that these show.
$drawings = @{}
foreach ($part in ((Get-Content (Join-Path $PSScriptRoot 'scenes/shared.svg'), (Join-Path $PSScriptRoot 'scenes/props.svg') -Raw) -join "`n") -replace '\r' -split '(?m)^(?=<g id=")') { if ($part -match '^<g id="(\w+)"') { $drawings[$Matches[1]] = ($part -replace '\n').Trim() } }
function Get-Drawings([string] $svg, $known = @()) {
    $found = [System.Collections.Generic.List[string]]::new(); $rest = [System.Collections.Generic.Queue[string]]::new(); $rest.Enqueue($svg)
    while ($rest.Count) { foreach ($m in [regex]::Matches($rest.Dequeue(), 'href="#(\w+)"')) { $id = $m.Groups[1].Value; if ($drawings[$id] -and $id -notin $found -and $id -notin $known) { $found.Add($id); $rest.Enqueue($drawings[$id]) } } }
    $found
}
function Get-Defs($ids) { "<svg class=`"defs`" width=`"0`" height=`"0`" aria-hidden=`"true`"><defs>$(-join ($ids | ForEach-Object { $drawings[$_] }))</defs></svg>" }
# For the other pages: a quiet village on top of the footer. The footer stays when pages change, so the front page has it too, hidden.
$village = "<svg class=`"village`" viewBox=`"0 0 5120 230`" aria-hidden=`"true`">$(Get-Scene 'pages', 'yours' (130, 430, 0.5) (185, 610, 2) 240 'far' 'v')$(Get-Near (185, 610, 2) 240 'v')</svg>"
$turf = '<linearGradient id="turf" x2="0" y2="1"><stop class="t1"/><stop offset=".75" class="t2"/></linearGradient>'
$always = Get-Drawings $village   # on every page, because the footer stays when pages change; the front page brings the others itself
$template = $template.Replace('{{released}}', ([datetime]$release.published_at).ToString('yyyy-MM-dd')).Replace('{{village}}', (Get-Defs $always).Replace('<defs>', "<defs>$turf") + $village)


function Write-Page([string] $file, [string] $title, [string] $description, [string] $body, [string] $kind = 'text', [string] $data = '') {
    $nav = ($menu.GetEnumerator() | ForEach-Object {
        $here = if ($_.Key -eq $file) { ' aria-current="page"' } else { '' }
        "<li><a href=`"$($_.Key)`"$here>$($_.Value)</a></li>"
    }) -join ''
    $full = if ($title) { "$title - NullWave" } else { 'NullWave, a music player and organizer for Windows and Linux' }
    # GitHub shows 404.html for any missing address, however deep, so its links need a fixed start.
    $base = if ($file -eq '404.html') { '<base href="/NullWave/">' } else { '' }
    $mainClass = if ($kind -eq 'home') { '' } else { ' class="wrap"' }   # the front page has bands from edge to edge
    $here = $address + $(if ($file -ne 'index.html') { $file })   # one address per page for search engines
    $canonical = if ($file -eq '404.html') { "<meta name=`"robots`" content=`"noindex`">`n" } else { "<link rel=`"canonical`" href=`"$here`">`n<meta property=`"og:url`" content=`"$here`">`n" }
    $html = $template.Replace('style.css"', "style.css$stamp`"").Replace('theme.js"', "theme.js$stamp`"").Replace('{{base}}', $base).Replace('{{address}}', $canonical).Replace('{{data}}', $data).Replace('{{mainclass}}', $mainClass).Replace('{{site}}', $address).Replace('{{kind}}', $kind).Replace('{{file}}', $(if ($base) { $file })).Replace('{{title}}', $enc::HtmlEncode($full)).Replace('{{description}}', $enc::HtmlEncode($description)).Replace('{{nav}}', $nav).Replace('{{body}}', $body)
    [IO.File]::WriteAllText((Join-Path (Resolve-Path $Out) $file), $html)
}

function Write-Table([string[]] $head, [string[]] $rows) {
    $cells = ($head | ForEach-Object { "<th scope=`"col`">$_</th>" }) -join ''
    "<div class=`"table stack`"><table><thead><tr>$cells</tr></thead><tbody>$($rows -join "`n")</tbody></table></div>"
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
    $html = [regex]::Replace($html, '(<t[hd]) style="[^"]*"', '$1')   # column alignment: the page's security policy blocks inline styles
    $html = $html.Replace('<pre>', '<pre tabindex="0">')   # long lines scroll sideways, also with the keyboard
    $html = $html.Replace('<table>', '<div class="table" tabindex="0" role="group" aria-label="Table"><table>').Replace('</table>', '</table></div>')
    $html = $html.Replace('type="checkbox"', 'type="checkbox" aria-label="Done"')
    $html = [regex]::Replace($html, '(?s)<blockquote>(?:(?!</blockquote>).)*Contents:\s*</p>\s*</blockquote>\s*<ul>.*?</ul>\s*<hr />', '')   # the list beside the page replaces it
    $sections = [regex]::Matches($html, '(?s)<h2 id="([^"]+)">(.*?)</h2>') | ForEach-Object {
        "<li><a href=`"#$($_.Groups[1].Value)`">$([regex]::Replace($_.Groups[2].Value, '<[^>]+>', ''))</a></li>"
    }
    Write-Page $pages[$source].page $pages[$source].title $pages[$source].about `
        "<details class=`"toc`" open><summary>On this page</summary><ul>$($sections -join '')</ul></details>`n<article>$html</article>" 'text has-toc'
}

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
$date = ([datetime]$release.published_at).ToString('d MMMM yyyy', [cultureinfo]::InvariantCulture)
$needs = @{
    Windows = 'For Windows 10 and 11.'
    Linux   = 'Install VLC first: <code>sudo dnf install vlc-libs</code> on Fedora, <code>sudo apt install vlc</code> on Debian and Ubuntu. An AppImage also needs FUSE 2; the <a href="guide.html#linux">guide</a> says how to get it, or how to do without.'
}
$first = @{}   # the most common file for each system: the buttons on the front page
$body = "<h1>Download NullWave $($enc::HtmlEncode($version))</h1>`n<p class=`"lead`">From $date. Free, for PCs with Windows or Linux.</p>`n<p class=`"other-os`">NullWave runs on Windows and Linux PCs. There is no version for this device, but you can open this page on your PC.</p>`n<p>To save songs from links, NullWave needs <strong>yt-dlp</strong>. On Linux it also needs <strong>VLC</strong> to play music; the Windows files include what they need. The setup window on the first start shows what is missing. The installers are not signed yet, so Windows may show a warning.</p>`n"
foreach ($os in 'Windows', 'Linux') {
    $rows = foreach ($k in $kinds | Where-Object os -EQ $os) {
        $a = $release.assets | Where-Object name -Match $k.match | Select-Object -First 1
        if (-not $a) { continue }
        if (-not $a.browser_download_url.StartsWith("$repo/releases/download/")) { throw "Unexpected download address: $($a.browser_download_url)" }
        if (-not $first[$os]) { $first[$os] = $enc::HtmlEncode($a.browser_download_url) }
        $quiet = if ($first[$os] -eq $enc::HtmlEncode($a.browser_download_url)) { '' } else { ' quiet' }   # one main button per system
        $sha = if ($a.digest) { "<code>$($enc::HtmlEncode($a.digest.Replace('sha256:', '')))</code>" } else { 'see the release page' }
        "<tr><td><strong>$($k.text)</strong><br>$($enc::HtmlEncode($a.name)), $([math]::Round($a.size / 1MB))&nbsp;MB</td><td>$sha</td><td><a class=`"button$quiet`" href=`"$($enc::HtmlEncode($a.browser_download_url))`" aria-label=`"Download $($enc::HtmlEncode($a.name))`">Download</a></td></tr>"
    }
    if (-not $rows) { throw "The release $version has no files for $os." }
    $body += "<h2 id=`"$($os.ToLowerInvariant())`">$os</h2>`n<p>$($needs[$os])</p>`n$((Write-Table 'File', 'SHA-256', 'Download' $rows).Replace('table stack', 'table stack actions'))`n"
}
$body += @"
<h2 id="check">Check your download</h2>
<p>The SHA-256 is a fingerprint of the file. If yours is the same as in the table, the file is complete and unchanged.</p>
<dl class="sources">
<div><dt>Windows</dt><dd>In PowerShell: <code>Get-FileHash .\NullWave-*-Setup.exe</code></dd></div>
<div><dt>Linux</dt><dd>In a terminal: <code>sha256sum NullWave-*.AppImage</code></dd></div>
</dl>
"@
$body += "<p>All files and notes: <a href=`"$($enc::HtmlEncode($release.html_url))`">release page on GitHub</a>. More about installing: <a href=`"guide.html#installation`">guide</a>.</p>"
Write-Page 'download.html' 'Download' "Download NullWave $version for Windows 10 and 11 or Linux: installer, portable version and AppImage, with sizes and SHA-256. Free and open source." "<div>$body</div>"

# Waveform bars from a fixed formula, so every build draws the same ones. 640 bars of 8 px reach across the widest screens; style.css shows the middle part.
$bars = foreach ($i in 0..639) {
    $h = [int](12 + 104 * [math]::Abs([math]::Sin($i * 0.9) * 0.45 + [math]::Sin($i * 0.37 + 1) * 0.55) * (0.45 + 0.55 * [math]::Abs([math]::Sin($i * 0.041 + 0.6))))
    "M$($i * 8 + 2) $(60 - $h / 2)h4v$($h)h-4z"
}
$svg = '<svg viewBox="0 0 5120 120" preserveAspectRatio="none" aria-hidden="true"><use href="#bars"/></svg>'
# Snow on top of every bar, shown in winter. The live waveform (front.js) draws its own; this one is for visitors who want less motion.
$caps = (0..639 | ForEach-Object { if ($bars[$_] -match '^M(\d+) ([\d.]+)') { "M$([int]$Matches[1] - 1) $($Matches[2])v2h6v-2q-3 -6 -6 0z" } }) -join ''
$bars = ($bars -join '').Replace(',', '.')
$wave = "<svg width=`"0`" height=`"0`" hidden><defs><path id=`"bars`" d=`"$bars`"/></defs></svg><div class=`"wave`">$svg<div class=`"played`">$svg</div><svg class=`"caps`" viewBox=`"0 0 5120 120`" preserveAspectRatio=`"none`" aria-hidden=`"true`"><path d=`"$caps`"/></svg></div>"
$cut = "<div class=`"cut`">$svg<div class=`"kept`">$svg</div></div>"

# Front page, top: the cabin is always there; the snowman, the tree and the drawings in seasons.svg and georgia.svg show in their time (style.css).
$mist = -join (1..2 | ForEach-Object { '<linearGradient id="mist{0}" x2="0" y2="1"><stop class="m{0}"/><stop offset=".55" class="mist"/></linearGradient>' -f $_ })   # rows far away fade into mist
$hills = "<svg class=`"hills`" viewBox=`"0 0 5120 420`" aria-hidden=`"true`"><defs>$mist</defs>" +
    "<path fill=`"url(#mist1)`" d=`"$(Get-HillPath 160 700 3.1 420)`"/><path fill=`"url(#mist2)`" d=`"$(Get-HillPath 208 520 1.2 420)`"/>$(Get-Scene 'cabin', 'snowman', 'tree', 'seasons', 'georgia' (250, 430, 0.5) (325, 610, 2) 420 'back' 'c')<path d=`"$(Get-HillPath 325 610 2 420)`"/></svg>"
# {{ground:name}}: the land at the bottom of a section, with its own scene. The near hill has the colour of the next section, so one runs into the other.
$script:grounds = 0
function Expand-Grounds([string] $html) {
    [regex]::Replace($html, '\{\{ground:([a-z]+)\}\}', {
        param($m)
        $n = ++$script:grounds   # another line of hills for every section
        "<svg class=`"ground`" viewBox=`"0 0 5120 270`" aria-hidden=`"true`">$(Get-Scene $m.Groups[1].Value (150, (400 + 23 * $n), (0.9 * $n)) (232, (560 + 31 * $n), (1.7 * $n)) 290 'far' $n)$(Get-Near (232, (560 + 31 * $n), (1.7 * $n)) 290 $n)</svg>"
    })
}
# {{shot:name|width|height|alt|clip}}: one picture per look (light, dark, true black), the CSS shows the right one.
# "clip" a short silent video of the same window (clips/<name>-<look>.webm), which front.js plays over the picture.
function Expand-Shots([string] $html) {
    [regex]::Replace($html, '\{\{shot:([a-z]+)\|(\d+)\|(\d+)\|([^|}]+)(\|clip)?\}\}', {
        param($m)
        $name = $m.Groups[1].Value
        $pictures = foreach ($look in 'light', 'dark', 'black') {
            "<picture class=`"$look`"><img src=`"img/$name-$look.webp`" width=`"$($m.Groups[2].Value)`" height=`"$($m.Groups[3].Value)`" alt=`"$($m.Groups[4].Value)`" loading=`"lazy`"></picture>"
        }
        $clip = if ($m.Groups[5].Success) {
            foreach ($look in 'light', 'dark', 'black') { if (-not (Test-Path (Join-Path $PSScriptRoot "clips/$name-$look.webm"))) { throw "The clip $name-$look.webm is missing." } }
            " data-clip=`"$name`""
        } else { '' }
        "<figure class=`"shot`"$clip>$($pictures -join '')</figure>"
    })
}
# Facts about the app for search engines. No rating: there are no real ones to show.
$facts = [ordered]@{
    '@context' = 'https://schema.org'; '@type' = 'SoftwareApplication'; name = 'NullWave'; url = $address; image = "${address}img/share.jpg"
    description = 'Free music player and organizer for Windows and Linux.'
    applicationCategory = 'MultimediaApplication'; operatingSystem = 'Windows 10, Windows 11, Linux'
    softwareVersion = $version.TrimStart('v'); datePublished = ([datetime]$release.published_at).ToString('yyyy-MM-dd'); downloadUrl = "${address}download.html"
    license = "$repo/blob/main/LICENSE"; sameAs = $repo; offers = [ordered]@{ '@type' = 'Offer'; price = '0'; priceCurrency = 'USD' }
}
$front = (Expand-Grounds (Get-Content (Join-Path $PSScriptRoot 'index.body.html') -Raw)).Replace('{{hills}}', $hills)
$front = (Get-Defs (Get-Drawings $front $always)) + $front
$data = "<script type=`"application/ld+json`">$($facts | ConvertTo-Json -Compress -EscapeHandling EscapeHtml)</script>`n"
Write-Page 'index.html' '' 'Free music player and organizer for Windows and Linux: local files, YouTube, SoundCloud and Bandcamp in one library. No accounts, no tracking.' `
    (Expand-Shots $front.Replace('{{cut}}', $cut).Replace('{{version}}', $enc::HtmlEncode($version)).Replace('{{date}}', $date).Replace('{{windows}}', $first.Windows).Replace('{{linux}}', $first.Linux).Replace('{{wave}}', $wave)) 'home' $data

Write-Page 'legal.html' 'Legal and safety' 'Terms, privacy, security, licences and safety notices of NullWave in one place.' `
    ((Get-Content (Join-Path $PSScriptRoot 'legal.body.html') -Raw).Replace('{{license}}', $enc::HtmlEncode((Get-Content (Join-Path $root 'LICENSE') -Raw))))

# Plugins: the signed list the app reads, and the manifests in this repository.
function Get-Reach($domains) {
    $local = '127.0.0.1', 'localhost'
    if (-not ($domains | Where-Object { $_ -notin $local })) { return 'Only programs on your PC' }
    ($domains | ForEach-Object { "<code>$($enc::HtmlEncode($_))</code>" }) -join ' '
}
$kindNames = [ordered]@{ Radio = 'Radio'; Lyrics = 'Lyrics'; Metadata = 'Music info'; Scrobble = 'Scrobbling'; Weather = 'Weather'; Mood = 'Local AI' }
$list = 'https://raw.githubusercontent.com/ZenQuantDev/NullWave-plugins/main/plugins.json'
$temp = $null
if (-not $PluginsJson) {
    $temp = New-Item -ItemType Directory (Join-Path ([IO.Path]::GetTempPath()) "nw-site-$([guid]::NewGuid().ToString('N'))")
    $PluginsJson = Join-Path $temp 'plugins.json'
    Invoke-WebRequest $list -OutFile $PluginsJson
}
$index = Get-Content $PluginsJson -Raw | ConvertFrom-Json
$bundled = Get-ChildItem (Join-Path $root 'plugins') -Directory -Filter 'NullWave.Plugins.*' | ForEach-Object { Join-Path $_ 'plugin.json' } | Where-Object { Test-Path $_ } | ForEach-Object { Get-Content $_ -Raw | ConvertFrom-Json }
$appLink = 'nullwave://plugin/install\?id=[a-z0-9][a-z0-9._-]{0,63}'   # the same shape the app accepts (ShareLink.TryParsePluginInstall)
if ($index.plugins) {
    # The page has install buttons, so the list must pass the app's own checks, and the packages must be there. A list given with -PluginsJson is a local preview.
    if ($temp) {
        Invoke-WebRequest "$list.sig" -OutFile "$PluginsJson.sig"
        dotnet run --project (Join-Path $root 'tools/NullWave.StoreSign') -- verify-index $PluginsJson --download
        if ($LASTEXITCODE) { throw 'The plugin list did not pass its check, so the site was not built.' }
    }
    $newest = $index.plugins | Group-Object id | ForEach-Object { $_.Group | Sort-Object { [version]($_.version -replace '[-+].*') } | Select-Object -Last 1 }
    if ($newest | Where-Object { -not $kindNames.Contains($_.kinds[0]) }) { throw 'A plugin in the store has a kind that the plugins page does not know.' }
    $row = { "<tr><td><strong>$($enc::HtmlEncode($_.name))</strong><br>$($enc::HtmlEncode($_.version)), by $($enc::HtmlEncode($_.author))</td><td>$($enc::HtmlEncode($_.description))<br><span class=`"reach`">Contacts: $(Get-Reach $_.allowedDomains)</span></td><td><a class=`"button`" href=`"nullwave://plugin/install?id=$($enc::HtmlEncode($_.id))`" aria-label=`"Install in NullWave: $($enc::HtmlEncode($_.name))`">Install<span class=`"wide`">&nbsp;in NullWave</span></a></td></tr>" }
    $needs = ($newest | ForEach-Object { [version]($_.minHostVersion -replace '[-+].*') } | Measure-Object -Maximum).Maximum
    $store = -join $(foreach ($kind in $kindNames.Keys) {
        $rows = $newest | Where-Object { $_.kinds[0] -eq $kind } | Sort-Object { switch ($_.id) { 'ollama' { 0 } 'lmstudio' { 1 } default { 2 } } }, name | ForEach-Object $row
        if ($rows) { "<h3>$($kindNames[$kind])</h3>" + (Write-Table 'Plugin', 'What it does', 'Install' $rows).Replace('class="table stack"', 'class="table stack actions store"') }
    }) + "<p class=`"note`">The button opens NullWave on this PC; you need version $(if ($needs -gt [version]'0.7.0') { $needs } else { '0.7.0' }) or newer." + ' NullWave gets the plugin from the signed list, shows what it may do and asks you before anything is installed. If nothing opens (the portable version does not take links), follow the steps below.</p>'
} else {
    $rows = Get-ChildItem (Join-Path $root 'plugins/store') -Directory | ForEach-Object {
        $p = Get-Content (Join-Path $_ 'plugin.json') -Raw | ConvertFrom-Json
        "<tr><td><strong>$($enc::HtmlEncode($p.name))</strong></td><td>$($enc::HtmlEncode($p.description))</td><td>$(Get-Reach $p.permissions.allowedDomains)</td></tr>"
    }
    $store = '<p>The store is new and its list is still empty. These plugins are ready and come first:</p>' + (Write-Table 'Plugin', 'What it does', 'Contacts' $rows)
}
if ($temp) { Remove-Item $temp -Recurse -Force }
# What the store does not have yet still comes with the app. The section goes away with the last of them.
$bundled = $bundled | Where-Object id -NotIn $index.plugins.id
$rows = foreach ($kind in $kindNames.Keys) {
    foreach ($p in $bundled | Where-Object { $_.kinds[0] -eq $kind } | Sort-Object name) {
        "<tr><td><strong>$($enc::HtmlEncode($p.name))</strong><br>$($kindNames[$kind])</td><td>$($enc::HtmlEncode($p.description))</td><td>$(Get-Reach $p.permissions.allowedDomains)</td></tr>"
    }
}
if (@($rows).Count -ne @($bundled).Count) { throw 'A bundled plugin has a kind that the plugins page does not know.' }
$included = if ($bundled) { '<h2 id="included">Included with the app</h2><p>Each one can be switched on and off in Settings, Integrations. Services that need a key ask for your own.</p>' + (Write-Table 'Plugin', 'What it does', 'Contacts' $rows) }
Write-Page 'plugins.html' 'Plugins' 'Plugins for NullWave: radio, lyrics, music info, weather and local AI, and how the signed plugin store keeps you safe.' `
    ((Get-Content (Join-Path $PSScriptRoot 'plugins.body.html') -Raw).Replace('{{store}}', $store).Replace('{{included}}', "$included"))

Write-Page '404.html' 'Page not found' 'This page does not exist.' '<h1>This page does not exist</h1><p>The address may be old or mistyped. Go to the <a href="index.html">front page</a>, the <a href="download.html">downloads</a> or the <a href="guide.html">guide</a>.</p>'

# The list of pages for search engines. The owner gives its address to Google and Bing once; a robots.txt would not be read in a folder of github.io.
$urls = Get-ChildItem $Out -Filter *.html | Where-Object Name -NE '404.html' | Sort-Object Name | ForEach-Object { "<url><loc>$address$(if ($_.Name -ne 'index.html') { $_.Name })</loc></url>" }
[IO.File]::WriteAllText((Join-Path (Resolve-Path $Out) 'sitemap.xml'), "<?xml version=`"1.0`" encoding=`"UTF-8`"?>`n<urlset xmlns=`"http://www.sitemaps.org/schemas/sitemap/0.9`">`n$($urls -join "`n")`n</urlset>`n")

# Checks: links inside the site resolve, images exist and have alt text, nothing is loaded from another site.
$problems = @()
$ids = @{}
foreach ($f in Get-ChildItem $Out -Filter *.html) { $ids[$f.Name] = [regex]::Matches((Get-Content $f -Raw), '\bid="([^"]+)"') | ForEach-Object { $_.Groups[1].Value } }
foreach ($f in Get-ChildItem $Out -Filter *.html) {
    $text = Get-Content $f -Raw
    if ($text -match '<[^>]+\sstyle="') { $problems += "$($f.Name): an inline style, which the security policy blocks" }
    if ($text -notmatch '<meta name="description" content="[^"]{20,170}">') { $problems += "$($f.Name): the description for search engines is missing, too short or too long" }
    if ($text.Contains('{{')) { $problems += "$($f.Name): a placeholder was not filled in" }
    foreach ($m in [regex]::Matches($text, '<a\b[^>]*\bhref="([^"]*)"')) {
        $href = $m.Groups[1].Value
        if ($href -match "^(https?:|mailto:|$appLink$)") { continue }
        $page, $anchor = $href -split '#', 2
        if ($page -and $page -notlike '*.html' -and (Test-Path (Join-Path $Out $page))) { continue }   # a file such as the font licence
        if (-not $page) { $page = $f.Name }
        if (-not $ids.ContainsKey($page)) { $problems += "$($f.Name): no page $href" }
        elseif ($anchor -and $ids[$page] -cnotcontains $anchor) { $problems += "$($f.Name): no section $href" }
    }
    foreach ($m in [regex]::Matches($text, '<(img|script|iframe|link|source)\b[^>]*>')) {
        $tag = $m.Value
        if ($tag -match '\b(src|href|srcset)="(https?:)?//' -and -not $tag.StartsWith("<link rel=`"canonical`" href=`"$address")) { $problems += "$($f.Name): loads from another site: $tag" }
        if ($tag -match '^<iframe' -or ($tag -match '^<script' -and $tag -notin "<script src=`"theme.js$stamp`">", '<script type="application/ld+json">')) { $problems += "$($f.Name): not allowed: $tag" }
        if ($tag -match '^<img' -and $tag -notmatch '\balt="') { $problems += "$($f.Name): image without alt text: $tag" }
        if ($tag -match '^<(?:img|source)[^>]*\bsrc(?:set)?="([^"]+)"' -and -not (Test-Path (Join-Path $Out $Matches[1]))) { $problems += "$($f.Name): missing image $($Matches[1])" }
    }
}
if ($problems) { $problems | ForEach-Object { Write-Host "ERROR: $_" }; exit 1 }
Write-Host "Built $((Get-ChildItem $Out -Filter *.html).Count) pages for $version in $Out"
