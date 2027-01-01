#!/usr/bin/env bash
# Are the files ready for a release? Run from the top folder: bash tools/check-release.sh [last-released-version]
# Prints every problem and ends with 1, or prints the version and ends with 0. Used by .github/workflows/release.yml.
set -uo pipefail

last="${1:-}"
v=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' NullWave.csproj | head -1)
[[ "$v" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.]+)?$ ]] || { echo "NullWave.csproj has no usable <Version> ('$v')"; exit 1; }

bad=0
problem() { echo "$1"; bad=1; }

# "~" sorts before the end of the text, so 0.7.3-beta.1 comes before 0.7.3.
if [ -n "$last" ] && { [ "$v" = "$last" ] || [ "$(printf '%s\n' "${v/-/\~}" "${last/-/\~}" | sort -V | tail -1)" != "${v/-/\~}" ]; }; then
    problem "$v is not higher than the last release $last"
fi

notes="docs/RELEASE-NOTES-$v.md"
if [ -s "$notes" ]; then
    title=$(head -1 "$notes" | tr -d '\r')
    [[ "$title" == "## NullWave v$v - \""?*"\"" ]] || problem "The first line of $notes has to be: ## NullWave v$v - \"Name\" (now: $title)"
    grep -qF "NullWave-$v-Setup.exe" "$notes" || problem "$notes does not name the file NullWave-$v-Setup.exe"
else
    problem "$notes is missing"
fi

top=$(grep -m1 '^## \[' CHANGELOG.md | tr -d '\r')
day='(0[1-9]|[12][0-9]|3[01])-(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)-20[0-9][0-9]'
[[ "${top%% - *}" == "## [$v]" && "${top#* - }" =~ ^$day$ ]] || problem "The newest heading in CHANGELOG.md has to be: ## [$v] - DD-Mon-YYYY (now: $top)"

[ "$bad" = 0 ] && echo "$v"
exit "$bad"
