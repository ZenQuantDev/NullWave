# WinGet manifests

Design: docs/FUTURE-DESIGN.md section 12c. Layout is the same as microsoft/winget-pkgs (`manifests/z/ZenQuantDev/NullWave/<version>/`).

## Check the files (safe, no install)
    winget validate --manifest packaging\winget\manifests\z\ZenQuantDev\NullWave\0.6.6

## Test the install in Windows Sandbox (done 21-Dec-2026 for 0.6.6: passed)
Microsoft's test script is cloned (Tools folder only) at `..\winget-pkgs\Tools\SandboxTest.ps1` next to this repo. Needs the Windows feature "Windows Sandbox" (enabled, restart done). The Sandbox is a throwaway Windows; it never touches your own NullWave or its data.
Plain `.\SandboxTest.ps1 <manifest folder>` installs fine but ends with a Compare-Object error from Microsoft's own ARP step (their script, harmless). To also check the result, map the manifest folder and install from a script of your own:

    cd "C:\Users\Alex\Desktop\VS Code Projects\winget-pkgs\Tools"
    $mf = "C:\Users\Alex\Desktop\VS Code Projects\NullWave\packaging\winget\manifests\z\ZenQuantDev\NullWave\0.6.6"
    .\SandboxTest.ps1 -MapFolder $mf -Unattended 15 -Script { winget settings --enable LocalManifestFiles; winget install --manifest "$env:USERPROFILE\Desktop\0.6.6" --accept-package-agreements --disable-interactivity }

Unattended mode closes by itself and writes the transcript to `%LocalAppData%\Packages\Microsoft.DesktopAppInstaller_8wekyb3d8bbwe\SandboxTest\Results\`. Only one Sandbox can run at a time. The folder name in the Sandbox is the manifest folder's name (`0.6.6`).

## Submit the first version (you run this; nothing here sends anything)
Tested in Windows Sandbox on 21-Dec-2026 (see docs/FUTURE-DESIGN.md 12c). Use the GitHub account that should own the submission (ZenQuantDev).

1. Install the tool (once): `winget install Microsoft.WingetCreate`, then open a new PowerShell window.
2. Check the files once more: `winget validate --manifest packaging\winget\manifests\z\ZenQuantDev\NullWave\0.6.6`
3. Submit:

       cd "C:\Users\Alex\Desktop\VS Code Projects\NullWave"
       wingetcreate submit packaging\winget\manifests\z\ZenQuantDev\NullWave\0.6.6

   With no `--token`, the tool starts a GitHub sign-in in the browser (a code you type at github.com/login/device). It then forks microsoft/winget-pkgs under your account, adds the three files on a new branch and opens the pull request. Its last line is the pull request link. No token needs to be created for this step.
4. Open the pull request page and read the checks. Microsoft's bots validate the files, scan the installer for malware and test an install. A person reviews it after that; the first one often takes days.

## After you submit
- **A bot check fails:** read the comment, change the files here, run `winget validate` again, and push the fix to the same pull request branch (or ask Claude to help; paste the bot comment). Do not open a second pull request for the same version.
- **Malware scan flags Setup.exe:** the installer is not signed yet (see docs/FUTURE-DESIGN.md 12b). Reply in the pull request that it is an open-source installer built in GitHub Actions and link the release; signing with SignPath lowers this risk later.
- **Accepted:** `winget install ZenQuantDev.NullWave` works within about a day. Add that line to README.md (the install section) and tick nothing in docs/TESTING.md (the maintainer does).

## Token for the automatic updates (only after the first pull request is accepted)
`.github/workflows/winget.yml` opens the update pull request for every stable release. It needs a GitHub **classic** personal access token with the `public_repo` scope (Settings > Developer settings > Personal access tokens > Tokens (classic)), saved as the repository secret `WINGET_TOKEN` (NullWave repo > Settings > Secrets and variables > Actions). The token acts as your account: do not paste it into chats or files; set an expiry (for example 90 days) and renew it. Fine-grained tokens are not documented for this tool; not tested.
