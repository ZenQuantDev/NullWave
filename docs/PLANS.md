# Plans: audio, wallpaper, scenes, device pairing, storage

What is built and how it works, what is not, and the reasons that are easy to forget. When an open item is due: [ROADMAP.md](../ROADMAP.md).

- [Audio system](#audio-system)
- [Wallpaper system](#wallpaper-system)
- [Scenes as data](#scenes-as-data)
- [P2P research](#p2p-research)
- [Paired devices: access levels and Tailscale](#paired-devices-access-levels-and-tailscale)
- [Small leftovers](#small-leftovers)
- [README screenshots](#readme-screenshots-how-to-run)
- [Storage: why SQLite](#storage-why-sqlite-and-what-a-replacement-must-keep-18-dec-2026)

---

## Audio system

### How it works

- **LibVLC** through LibVLCSharp: a bundled VLC with only the needed plugins on Windows (whitelist in `build-release.ps1`), the system VLC on Linux. It starts after the first frame. If VLC is missing, `EngineError` says why and the rest of the app works.
- **Two long-lived `MediaPlayer`s** (active and standby) that swap roles on a crossfade. Native disposal is delayed (this fixed a PipeWire crash on Linux).
- **Fades** (`FadeCurve`): crossfade uses equal power, pause fades are quadratic. Smart crossfade (`AudioSettings.ContinuesAlbum`): no crossfade into the next track of the same album, none for audiobooks and radio.
- **Equalizer:** installed once on both players and never removed. "Off" means flat, because changing VLC's audio-filter list restarts the output and cuts about half a second. The preamp sent to VLC is the shown preamp plus 12 dB. Presets are NullWave's own dB values.
- **ReplayGain:** default is Track. VLC would play untagged files at -7 dB, so their gain is set to 0 dB. It is a start option, so a change applies at the next app start, and the setting says so. `LoudnessScanner` ("Level loud tracks") measures files without tags.
- **Output device:** applied live on both players and set again while a player plays, because VLC forgets it. A saved device that is gone stays in the list as "Saved device (not connected)".
- **Mono:** the player's stereo mode (libvlc channel 7). The `mono` audio filter never loads inside a VLC 3 media player.
- **Near-gapless:** the next track starts early. Sample-accurate gapless is not possible with two separate VLC players.

### Why `--aout=directsound --file-caching=200` on Windows

Measured 22-Dec-2026: `mmdevice` (WASAPI) and `waveout` play to the end, but both players
then share one volume, which breaks the crossfade. DirectSound drops the end of a song, as long as the file buffer:
1000 ms (default) 1.04-1.09 s, 300 ms 0.35-0.39, 200 ms 0.25-0.29, 100 ms 0.15-0.19, 0 ms 0.05-0.10. Under full CPU
load 200 ms had no more timing warnings than 1000 ms; 0 ms had four times as many. So: 200 ms.

### Not built

| Item | Note |
|---|---|
| Waveform seek bar (A9) | peaks can come from ffmpeg; the track editor already draws a waveform (`Waveform`, `WaveformPicker`) |
| Speed for music, "Nightcore" (A11) | VLC keeps the pitch by default; `--no-audio-time-stretch` changes it with the speed |
| Volume per track (A12) | stored per track, applied on top of ReplayGain |
| Equalizer button in the player | optional |
| Visualizer | order: level, then spectrum bars. VLC's `SetAudioCallbacks` gives the sound data but replaces the output |

Dropped: balance (VLC 3 has no balance filter; faking it would change the sound). Not planned: exclusive WASAPI (A13; does not go together with equalizer, ReplayGain and crossfade), DSP plugins (A14; they need a sound path of our own).

---

## Wallpaper system

### How it works

- Styles: None, AccentGlow, Scene (vector scenes and scenes from JSON files), BuiltIn (pictures in `Assets/Art`), Custom (PNG, JPEG or WebP, at most 25 MB, copied into the art cache), album art of the playing song (an open playlist can show its own cover), and Auto (time of day, weather, system theme).
- Settings are the source of truth; `WallpaperService` applies them to the Main, Settings and Profile windows.
- Blur is baked in when the picture is decoded: more softness decodes a smaller picture, so blur costs nothing per frame.
- `WallpaperGuard` falls back to None when a custom file is missing (one message) and checks scene and picture ids.
- `WallpaperChromeSync` makes panels translucent, with a minimum of readability, only while a wallpaper is visible.
- Every built-in picture has its source and licence in `Assets/Wallpapers/manifest.json`; the credit line shows under the Appearance controls.

### Known limits

- A custom image over 5 MB is left out of an exported look (no re-encode).
- Auto's weather check needs a weather integration and a location.
- `EffectsTier.Full` exists but nothing uses it.

### Not built

- **Downloadable catalog.** `WallpaperCatalog` is a verified download core only. No catalog repository exists, so nothing is fetched. Planned for 0.7.2 ([guide 12](guides/12-wallpapers.md)). Still to do: catalog fetch and UI, cache cap, licence allow-list, signing. Sources for pictures: [RESEARCH.md](RESEARCH.md).
- Live acrylic panels for the Full tier (W12).

Not recommended: video or GIF wallpapers (CPU and battery cost on the slowest machine; slow scene motion gives the same effect for a fraction of it).

---

## Scenes as data

A scene is a small JSON file. Put it in the `scenes` folder of the data folder (Settings > Appearance > "Open scenes folder"); it shows in the wallpaper gallery. A file that is wrong is skipped and logged.

```json
{ "id": "mine", "name": "My scene", "oledSafe": false, "background": "#05070D",
  "layers": [
    { "type": "gradient", "color": "accent", "color2": "accent2", "angle": 0, "opacity": 0.5 },
    { "type": "radial", "color": "accent", "x": 0.5, "y": 1.1, "size": 0.9, "opacity": 0.35 },
    { "type": "blobs", "color": "accent2", "count": 6, "size": 0.35, "seed": 3, "drift": 0.8, "reactive": 0.6, "full": true },
    { "type": "stars", "color": "#FFFFFF", "count": 140, "size": 1.4, "seed": 7, "drift": 0.3 }
  ] }
```

- `id`: 2-32 characters, lowercase letters, digits, `-` or `_`, starting with a letter. Must not match a built-in scene.
- Colours: `accent`, `accent2` (follow the theme) or `#RRGGBB` / `#AARRGGBB`.
- Layer types: `gradient`, `radial`, `blobs`, `stars`. At most 12 layers, 40 blobs, 400 stars, 64 KB a file.
- `full: true` draws that layer only when effects are not Minimal.
- `drift` (0..1) moves it slowly when "Slow scene motion" is on; `reactive` (0..1) makes its opacity follow the music level when "Scenes react to the music" is on. Both are off on Minimal effects (Auto effects picks that on battery) and while the window is minimized; motion is also off when Windows animations are off. New files show after you press "Open scenes folder" or pick a gallery filter.

---

## P2P research

> The current plan is in [PAIRING.md](PAIRING.md) (23-Dec-2026). This is the research behind it, from 6-Dec-2026: options and reasons. Items marked **(unverified)** were not confirmed against a primary source or by running code.

### Still true for new work

- **The identity key is per machine** (risk 3): it is bound to the computer and user (DPAPI, Secret Service or a derived key), so it cannot move to another device. Sync between own devices needs a "device group", not a shared key. Without a Secret Service on Linux the fallback key can be guessed by any local program: warn, and treat such an identity as weak.
- **Pin the full SHA-256 of the public key.** The short `NW-XXXX-XXXX-XXXX` name is 48 bits, for display only.
- Legal risk (research advice, not an owner decision): share only songs the user owns as local files; never files that came through yt-dlp without a rights check.
- Design out from the start: listeners on `0.0.0.0` without authentication, file names that leave the target folder, replayed commands, names from the network taken as proof of identity, messages without a size limit, `HttpListener` (needs admin rights on Windows).

### Options

#### LAN discovery
- **Recommended: Haukcode.Mdns** (MIT, pure managed, no dependencies, net8.0+, v1.1.24 updated 10-Nov-2026). See https://www.nuget.org/packages/Haukcode.Mdns and https://github.com/HakanL/Haukcode.Mdns. Advertise `_nullwave._tcp` with TXT records `v=1`, `fp=<full sha256 b32>`, and `port`. The TXT data is a hint only; authenticate after connecting.
- Fallback: a UDP multicast announce in the LocalSend style needs only BCL `UdpClient`. LocalSend uses 224.0.0.167:53317 plus an HTTP "scan every IP" fallback. See https://github.com/localsend/protocol. It is about 50 lines and needs no dependency.
- Avoid: Makaretu.Dns.Multicast and its forks (last release 0.27/0.38 in 2024, fragmented forks): https://www.nuget.org/packages/Makaretu.Dns.Multicast.New/
- Manual entry and QR (an `ip:port` + fingerprint URI) as the always-works path. Phones then need no discovery at all.

#### Transport and encryption
- **Recommended: BCL `TcpListener` + `SslStream` (TLS 1.3)** with a self-signed certificate generated from the **existing IdentityService P-256 key** via `CertificateRequest`. Peers pin `SHA-256(cert SPKI)`, which is the full fingerprint. KDE Connect and Syncthing use the same model: Syncthing's device ID is SHA-256(cert DER) in base32, and KDE Connect pins the stored certificate. See https://docs.syncthing.net/dev/device-ids.html and https://docs.rs/crate/kdeconnect-proto/0.2.0/source/src/transport/tls.rs.
  - No new dependency, no admin rights, and it works on Windows and Linux.
  - Gotcha (from memory, **unverified on .NET 10**): on Windows, an ephemeral certificate made with `CopyWithPrivateKey` may need a PFX round trip (`X509CertificateLoader.LoadPkcs12(cert.Export(Pfx))`) before SChannel will use it as a server certificate.
- For a phone browser remote: phones cannot pin a self-signed certificate. Options are plain HTTP on the LAN with a pairing token, which LocalSend also offers as an HTTP mode, or HTTPS with a one-time "accept certificate" step. Plain HTTP + a session token + a short-lived pairing code is the pragmatic choice. Keep it read-mostly and rate-limited.
- Web server: a raw `TcpListener` mini-handler is enough for a few JSON routes. `HttpListener` needs a urlacl for non-localhost bindings on Windows (https://www.awise.us/2006/04/10/httplistener-and-url-acls.html). Kestrel works without admin but pulls in the ASP.NET Core shared framework, which grows the self-contained publish size **(size not measured)**.
- `System.Net.Quic`: msquic ships with .NET on Windows, but Linux needs the `libmsquic` package (https://learn.microsoft.com/en-us/dotnet/fundamentals/networking/quic/quic-overview). That makes it a poor fit for an AppImage. Skip it unless NAT traversal lands.
- Noise: Noise.NET (Metalnem, MIT, last release 2018, libsodium native dependency): https://www.nuget.org/packages/Noise.NET/. Torann (newer, rev. 34, early release): https://www.nuget.org/packages/Torann. Neither adds anything over TLS with pinning for this app. Avoid.

#### NAT traversal (internet, not LAN)
- **Recommended: do not build it yet.** The useful features work on the LAN or by copy-paste. When needed:
- **iroh** (Rust, MIT/Apache-2.0, 1.x stable, QUIC + hole punching + relay fallback): https://github.com/n0-computer/iroh. The C# binding is **unofficial** `N0.IrohNet` 0.101.x (https://www.nuget.org/packages/N0.IrohNet/), a native library per RID. Its compatibility with iroh 1.x is unverified. The public relays are run by n0, so self-hosting is needed to avoid depending on a third party.
- **SIPSorcery** WebRTC data channels (ICE/STUN, pure C#), v10.0.17: https://www.nuget.org/packages/SIPSorcery. The license is BSD-3 plus a use-prohibition clause, which makes it not OSI-clean. **Excluded by decision D5 ([PROJECT.md](PROJECT.md)).** Signalling still needs a server or copy-paste SDP.
- **dotnet-libp2p** (Nethermind): QUIC is in preview (1.0.0-preview.51), hole punching is "help wanted", and circuit relay is in progress. Not ready: https://www.nuget.org/packages/Nethermind.Libp2p.Protocols.Quic/1.0.0-preview.51
- STUN-only probing with Stun.Net 10.0.10 (https://packages.nuget.org/packages/Stun.Net) can tell you the NAT type, but hole punching still needs a rendezvous server. TURN always needs a server, which conflicts with "free, keyless".

#### Pairing and authentication UX
- **Recommended: QR or copy-paste of an invite** `nullwave://pair?h=<ip:port>&fp=<sha256>&t=<one-time token>`, built with the existing `QRCoder` and `ShareLink`. The scanner pins `fp`, and `t` proves who is initiating. Fallback: show an **SAS**, 6 digits derived from SHA-256(fpA‖fpB‖nonces), on both screens. The user confirms they match, as KDE Connect does with a hash over both public keys. Store trusted peers as full SPKI hashes in the keystore.
- PAKE (CPace/SPAKE2) would allow typing a short code without a QR, but .NET has no maintained implementation (OPAQUE.NET is a 0.1.2-alpha; https://www.nuget.org/packages/opaque.net/). Skip it. The SAS gives the same MITM resistance with ECDH from the BCL (`ECDiffieHellman`).
- Replay protection: per-session nonce + a monotonically increasing counter on control messages, and reject anything stale. TLS already covers this on the native transport.

#### Sync (playlists, library metadata)
- **Recommended for v1: no CRDT.** Use last-writer-wins per item, with a `(deviceId, lamport)` stamp, plus tombstones. Playlists are small and edited by one person on their own devices.
- If collaborative live editing is ever needed:
  - **YjsSharp**: MIT, pure C#, net8/net10, wire-compatible with Yjs 13.6 (https://www.nuget.org/packages/YjsSharp). It is new; maturity is unverified.
  - **YDotNet**: binds Yrs, needs native binaries (https://github.com/y-crdt/ydotnet).
  - **ycs**: stale since 2023 (https://github.com/yjs/ycs).
  - **Automerge**: only a Windows-only binding exists (https://www.nuget.org/packages/Automerge.Windows.CSharp). Avoid.
- Match tracks across devices by `(normalized title, artist, duration ±2 s)`, plus a content hash if present. Never by local GUID.

#### Synced playback (listening party)
- Model it on Snapcast: continuous clock-offset estimation (NTP-style ping/pong), audio chunks timestamped in server time, and drift corrected by small rate adjustments instead of seeks. Typical deviation is under 1 ms: https://github.com/snapcast/snapcast. For NullWave, peers playing **their own copy** of the same track with a shared "start at T, position P" plus periodic correction is far simpler than streaming the audio. A ±50 ms target is enough for a party.

#### What similar apps do
| App | Discovery | Auth | Notes |
|---|---|---|---|
| LocalSend v2 | UDP multicast 224.0.0.167:53317, HTTP scan fallback | HTTPS with self-signed cert, fingerprint = SHA-256(cert), optional PIN | REST `prepare-upload`/`upload` with session id + per-file token. The spec leaves filename sanitizing to implementers. https://github.com/localsend/protocol |
| KDE Connect | UDP broadcast on 1716, TCP 1714-1764 | TLS, self-signed, CN = device id, pinned certificate, verification key from both public keys | https://docs.rs/crate/kdeconnect-proto/0.2.0 |
| Syncthing | Local multicast + global discovery over HTTPS | Device ID = SHA-256(cert); relays see IDs but not data | https://docs.syncthing.net/users/security |
| Nuclear (AGPL) | none | none: the remote binds 0.0.0.0 | Phone remote "Nuclear Jam"; an MCP server. Do not copy its code (AGPL). https://github.com/nukeop/nuclear |
| Snapcast | n/a | n/a | Reference for synced playback. |

### Feature ideas from that study

| Feature | What | Effort | Depends on |
|---|---|---|---|
| Playlist share string | `NW1.`-style payload of `(title, artist, duration)` plus an optional source URL, signed like profiles. The importer matches against the local library and offers downloads for misses. Works over chat, no networking. | S | Signed cards (reuses the code) |
| LAN remote from phone | Phone browser opens `http://<ip>:<port>` from a QR code. Small web UI: play/pause/next, volume, queue view, search the library. Pairing token in the QR, off by default, bound only to private-range interfaces, rate-limited. | M | Mini HTTP handler on `TcpListener`, Haukcode.Mdns (optional), Firewall UX |
| Library and playlist sync between own devices | Desktop to desktop over TLS with pinned SPKI. Syncs playlists, favorites, play counts, ratings (LWW + tombstones). Files are not synced (optional later, with strict filename sanitizing and a target root jail). | L | Transport, pairing, a portable identity decision (risk #3: the key is per-machine, so a "device group" is needed, not a shared key) |
| Campfire / listening party | Host shares a queue. Guests on the LAN add tracks and play in sync (each plays its own copy, or the host streams to guests who lack the file). | L | Transport, pairing, clock sync, track matching |
| Send a track to a friend on the LAN | LocalSend-style one-shot file push with accept prompt, size cap, sanitized name, and sha256 check. Could also **interop with LocalSend** by speaking its v2 protocol. | M | Transport, filename jail |
| Internet friend sync | Same as above, across NAT. | L+ | iroh or WebRTC, a relay, abuse handling. Defer. |

---

## Paired devices: access levels and Tailscale

| Level | What a device may do |
|---|---|
| Read only (default) | See the profile card (`get_profile`) and `hello` |
| Ask every time | play, pause, next, previous. The host asks "Allow?" on each command; no answer in 60 s is Deny |
| Full control | The same without asking. Library sync later |

Built 19-Dec-2026 on the host side with tests; the picker is hidden (`DevMode.ShowV07Features`). Not built: the remote buttons on the other device, volume, library sync.
For the remote card: call `PeerSession.SendCommandAsync` and show "Denied" and "Waiting for the other device"; `RemoteControl.SendAsync` already maps a send to Done, Denied or Unreachable. Test it with a fake session for the three outcomes.

**From Tailscale, worth doing:**

- Detect it: an address in `100.64.0.0/10` on a local interface, or `tailscale status --json` when the command exists. Show
  "Tailscale connected" on the Devices page.
- Find devices without copy and paste: list the peers from `tailscale status --json` and try the NullWave port on each. The pinned key still decides trust, never the peer name.
- Optional: `tailscale whois <ip>` to show which Tailscale user owns a connecting address. Informational only.
- Do not use Tailscale Funnel (it opens a service to the whole internet).

`Tailscale.FindLocalAddress` and `Tailscale.ParsePeers` exist with tests and are not wired.

**Not planned:** a relay for people with no VPN (cost and privacy).

---

## Small leftovers

| Leftover | How to build | Tests | Exists now |
|---|---|---|---|
| **Notifications router and native toasts** (Phase 25) | `NotificationRouter.Decide` picks the sinks; `ToastService.Show` asks it, then calls an `INativeToastSink` (Windows: `Microsoft.Toolkit.Uwp.Notifications` or a tray balloon; Linux: `org.freedesktop.Notifications` over D-Bus). Window focus comes from `Window.IsActive`. Add a "Native notifications" switch next to the three type switches, off by default. | Unit: the router table (done). Unit: `ToastService` with a fake sink sees one call per route. Manual: unfocus the window, trigger Test toast. | **Built on 26-Dec-2026 for 0.7.2, hidden**, without a new package: [guide 05](guides/05-system-notifications.md). |
| **Audit user actions for toasts** (Phase 9) | List every `RelayCommand` in `ViewModels/` that writes a file, changes the library or talks to the network and does not show a toast or an `[ACTION]` log. Decide per command: toast only if the result is not visible on screen. | A test that scans the command list (reflection over `[RelayCommand]` methods) against an allow-list file, so a new silent command fails the build until someone decides. | Nothing yet; `[ACTION]` logging exists in `NullActionLogger`. |
| **Unverified plugin install, with warning and no-liability agreement** | In the install-from-zip flow, when the plugin is not store-signed, show a dialog: what it can reach (network hosts from its manifest), "runs inside NullWave" or "confined" (already shown in Settings > Integrations), and a hold-to-confirm Accept (same control as Wipe). Store the accepted manifest hash in prefs so it is asked once per version. | Unit: the hash is stored and a changed manifest asks again; a signed plugin never asks. UI smoke: the dialog opens and No is the default. | `StoreSafety.ConsentKey` (id + manifest hash, 19-Dec). Install-from-zip, the confinement text and hold-to-confirm exist. |

---

## README screenshots (how to run)

Since 23-Dec-2026 the README uses seven WebP pictures of a library with CC0 music and covers (rules: DESIGN-SYSTEM.md section 7). The steps below are the older way with your own data.

Seeded "Dev Seed" rows make poor pictures, so use your own dev data (`~/NullWaveDev`, the one `dotnet run -- --dev` opens), which holds real music with covers:

1. Close your NullWave and set the wallpaper scene you want.
2. Run `dotnet run --project tools/NullWave.DevMcp -- --screenshots docs/screenshots-new`. The tool backs your library and settings up first, changes only the theme and window size, and puts the theme back. Add `--home <folder>` to use a scratch folder instead.
3. It writes `library`, `appearance` and `profile` in `-dark` and `-light` (1400x860), then puts the theme back. Pick the best, move them to `docs/screenshots/`.
4. Look at the pictures before publishing: your dev data may show real track names or paths.

---

## Storage: why SQLite, and what a replacement must keep (18-Dec-2026)

NullWave stores the library, playlists and listening history in one SQLite file (`library.db`, through `sqlite-net-pcl`,
`Services/Database`). This is a decision, not an accident: the app is local-first, works offline, is portable and
promises that Backup, Restore and Wipe cover everything it keeps. A server database (Postgres, MySQL) would break those
promises, so it is not an option for the shipped app.

What leaks SQLite today, and would have to be replaced together:
- FTS5 full-text search (`DatabaseService.Fts.cs`), which the search box and `ai:` queries depend on.
- WAL mode, VACUUM and the schema version table (`Migrations`), plus the pre-upgrade copy of the file.
- Backup and encrypted backup, which copy the database file (`DatabaseService.Backup.cs`, `EncryptedBackup.cs`).
- The record classes in `Models/Records` and `PlaylistFolderRecord`, which carry SQLite attributes.

Protection against an accidental switch:
- `StorageBoundaryTests` fails the build if a file outside `Services/Database` and the record classes uses the SQLite
  library. Keep it green; do not widen its allow list to get a change through.
- v0.7.0 plan: put the library, playlist and listening operations behind an interface (for example `ILibraryStore`),
  keep SQLite as the only shipped implementation, and run one shared test suite against any implementation. A new
  store must pass it, keep offline use, backup and restore, wipe, and FTS-quality search.
