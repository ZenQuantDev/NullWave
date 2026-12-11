# P2P research (v0.6.6)

Snapshot: 6-Dec-2026, branch `dev/v0.6.6`. Read-only audit of the code plus web research. Items marked
**(unverified)** were not confirmed against a primary source or by running code.

> **Update 11-Dec-2026.** Section 1 describes the code of 6-Dec. Since then device pairing was built
> (`Services/P2P/`: `PeerNode`, `PeerProtocol`, `PairingInvite`): TLS 1.3 with pinned public-key hashes, a one-time
> token in a 5-minute invite, a 6-digit code on both screens, an Allow prompt on the host, throttling after 5 failures,
> port 53318. Only names and signed profile cards are exchanged; track sharing is not built. Invites accept local,
> link-local and 100.64.0.0/10 (Tailscale) addresses and carry up to four, tried in turn. Not yet tested between two
> real machines. Plans for what comes next are in [PROJECT-STATE.md](PROJECT-STATE.md).

## 1. What exists today

Bottom line: NullWave has **no networking P2P code at all**. There is no listener, socket, discovery, transport,
or `nullwave://` OS handler. What exists is an offline identity (one P-256 key per install), signed badges,
and copy-paste share strings. "P2P" in the UI means "a string you paste".

| Component | Files | State | Gaps |
|---|---|---|---|
| Install identity (P-256 ECDSA key, `NW-XXXX-XXXX-XXXX` fingerprint) | `Services/System/IdentityService.cs` (namespace `NullWave.Services.Security`), stored via `Services/Security/KeyStoreService.cs` | Working | The fingerprint is a 48-bit truncation. The key is bound to the machine and user (DPAPI, Secret Service, or a derived key), so it cannot move to another device. No rotation and no export. On a failed init `_key` stays null and `Sign` throws NRE. |
| Signed badges (v2 canonical `v2\|KeyId\|type\|fp\|issued\|exp\|issuer`) | `Models/Profile/SignedBadge.cs`, `Helpers/Sharing/TrustedKeys.cs`, `Helpers/Badges/*`, `Assets/Badges/badges.catalog.json`, `tools/BadgeIssuer/Program.cs`, `ViewModels/Profile/UserProfileViewModel.Stats.cs:145-215` | Working, local only | Badges bind to the 48-bit fingerprint, not the full key. Nothing can prove to another peer that a badge belongs to them, because profile payloads carry neither a public key nor a signature. The issuer takes its private key on the CLI. |
| Profile share string `NW1.` + base64url(deflate(JSON)), also as `nullwave://p/...` and a QR code | `Services/ProfileShareService.cs`, `Models/Profile/ProfileSharePayload.cs`, `Helpers/Sharing/ShareLink.cs`, `ViewModels/Profile/UserProfileViewModel.Commands.cs:136-188`, `Views/ProfileWindow.axaml.cs:29-55` | Working (copy, paste, QR, taste overlap, "queue matching tracks") | **Unsigned and unauthenticated.** Anyone can claim any name, code, or badge list. There is no expiry and no version negotiation beyond `V`. Size limits are good: 16 KB input and 128 KB after decompression. |
| Public code `NW-XXXX-XXXX` (40 bits from SHA-256(fingerprint)) | `ProfileShareService.cs:26-36` | Working | Cannot be verified: it derives from the fingerprint, but the payload carries no public key. |
| Track share link `nullwave://{fingerprint}/track/{guid}` | `ShareLink.cs:19-36`, `TrackDetailViewModel.cs:317-339`, `Helpers/Platform/ClipboardHelper.cs:16-21` | UI only / dead end | Nothing resolves it: pasting one shows "coming soon" (`TrackInputViewModel.cs:262-268`, `ProfileWindow.axaml.cs:156-162`). The GUID is a local DB id, useless to anyone else. |
| `EnableTrackSharing` preference ("coming soon" toggle) | `Models/Settings/Preferences.cs:66`, `ProfileWindow.axaml:717` | Partially wired | `IsTrackSharingEnabled` is never bound, so the Share Link button shows whatever the toggle says. |
| `nullwave://` OS scheme registration | none (the `ShareLink.cs:11` comment says "when P2P lands") | Missing | There is no registry key, `.desktop` `x-scheme-handler`, or single-instance argument forwarding. |
| QR | `QRCoder` 1.8.1 (`Directory.Packages.props:20`) | Working (generate only) | No scanning, which is fine: phones scan the code and the desktop displays it. |
| Roadmap | `docs/MASTER-GUIDE.md:382` ("Campfire (LAN shared queue): needs pairing code and threat model first"), `ROADMAP.md:389,570` | Plan only | No design doc existed before this file. |

**Tests:** 27 facts cover the offline parts.
- `BadgePinningTests` (10): trusted key, tamper, unknown key, expiry, binding.
- `IdentityAndBadgeTests` (5): attacker key, malformed signature, binding, canonical format, fingerprint format.
- `IdentityAndSharingTests` (5): round trip, deflate bomb, oversize input, regenerated identity, unique codes.
- `ProfileShareTests` (3): bomb, size limit, garbage input.
- `TrackShareTests` (4): URI round trip and rejection cases.

No tests cover networking, because no networking code exists.

## 2. Risks found in current code

None of these is exploitable over the network today, because nothing listens. They matter once P2P ships.

1. **Fingerprint truncated to 48 bits.** `Services/System/IdentityService.cs:60-65` keeps 12 hex characters of SHA-256(SPKI). Badges bind to that string (`SignedBadge.cs:66-71`). Grinding a P-256 key whose truncated fingerprint collides with a target's takes about 2^48 key generations. That is costly but within reach of rented GPUs **(estimate, unverified)**. Any P2P authentication must pin the full SHA-256 of the SPKI or the certificate, never this display string. New badges should bind to the full hash, with v3 canonical carrying `fp256`.
2. **Profile payloads are unsigned.** `ProfileShareService.cs:38-111` and `UserProfileViewModel.Commands.cs:143-155`: `Badges`, `Code`, and `Name` are free text. Today the guest's badges are not rendered: `ProfileWindow.axaml` shows only the overlap. Rendering them later without a signature would let anyone show "Founder". The fix is to add `PubKey` and `Sig` (ECDSA over the canonical JSON) and embed the `SignedBadge` objects themselves, so the receiver runs `IsValidFor(fp(PubKey))`.
3. **Identity key at rest uses a guessable fallback key.** `KeyStoreService.cs:40-52` falls back to `LegacyDerivedProtector`. That key is `SHA256(machine-id:username:nullwave-keystore-v1)` (`:101-107`, `:511-520`), and both inputs are readable by any local process. This applies on Linux without Secret Service and on Windows if DPAPI is unavailable. Once a peer is trusted for remote control or sync, stealing `keys.enc` means impersonating the device. Mitigation: show a warning in this mode, and mark the P2P identity as "weak" so pairing requires re-confirmation.
4. **Silent clipboard read on Profile open.** `Views/ProfileWindow.axaml.cs:37` parses any `NW1.` text and auto-imports it (`:50`). Size is bounded, so it is not a DoS, but it is unsolicited input and a privacy surprise. It is also the first thing an attacker-controlled payload hits. Keep it, but never auto-act beyond display.
5. **The Share Link button ignores the toggle and leaks identity into logs.** `Views/Controls/TrackDetailView.axaml:213` is always visible, and `TrackDetailViewModel.cs:327-331` uses `?? "unknown-peer"` (dead code, since `Fingerprint` is never null) and logs the full link, fingerprint included, at Information level. `ClipboardHelper.cs:20` does respect the toggle. **(Check whether `LogRedactor` covers `NW-` ids, unverified.)**
6. **Identity init failures are swallowed.** At `IdentityService.cs:54-57`, a corrupt PKCS#8 leaves `_key` null and `Fingerprint` empty. `Sign`/`ExportPublicKey` (`:67-68`) then throw NRE. Callers must guard this before any P2P handshake.
7. **The badge issuer key travels via argv.** `tools/BadgeIssuer/Program.cs:19` `--key <base64-pkcs8>` ends up in shell history and in process listings. This is already tracked in MASTER-GUIDE.md:389.
8. **Threats to design out up front.** No current code has these, because no current code exists.
   - Open ports bound to `0.0.0.0` with no authentication. Nuclear's remote does this (`dev:remote` binds 0.0.0.0).
   - Path traversal from the `fileName` on transfers. LocalSend's spec leaves sanitizing to implementers.
   - Replay of control commands.
   - Impersonation via mDNS names. A TXT record is not proof of identity.
   - Unbounded JSON or frames.
   - Windows Firewall prompts.
   - `HttpListener` on a wildcard prefix needs an admin `urlacl`, so do not use it.

## 3. Options

### 3.1 LAN discovery
- **Recommended: Haukcode.Mdns** (MIT, pure managed, no dependencies, net8.0+, v1.1.24 updated 10-Nov-2026). See https://www.nuget.org/packages/Haukcode.Mdns and https://github.com/HakanL/Haukcode.Mdns. Advertise `_nullwave._tcp` with TXT records `v=1`, `fp=<full sha256 b32>`, and `port`. The TXT data is a hint only; authenticate after connecting.
- Fallback: a UDP multicast announce in the LocalSend style needs only BCL `UdpClient`. LocalSend uses 224.0.0.167:53317 plus an HTTP "scan every IP" fallback. See https://github.com/localsend/protocol. It is about 50 lines and needs no dependency.
- Avoid: Makaretu.Dns.Multicast and its forks (last release 0.27/0.38 in 2024, fragmented forks): https://www.nuget.org/packages/Makaretu.Dns.Multicast.New/
- Manual entry and QR (an `ip:port` + fingerprint URI) as the always-works path. Phones then need no discovery at all.

### 3.2 Transport and encryption
- **Recommended: BCL `TcpListener` + `SslStream` (TLS 1.3)** with a self-signed certificate generated from the **existing IdentityService P-256 key** via `CertificateRequest`. Peers pin `SHA-256(cert SPKI)`, which is the full fingerprint. KDE Connect and Syncthing use the same model: Syncthing's device ID is SHA-256(cert DER) in base32, and KDE Connect pins the stored certificate. See https://docs.syncthing.net/dev/device-ids.html and https://docs.rs/crate/kdeconnect-proto/0.2.0/source/src/transport/tls.rs.
  - No new dependency, no admin rights, and it works on Windows and Linux.
  - Gotcha (from memory, **unverified on .NET 10**): on Windows, an ephemeral certificate made with `CopyWithPrivateKey` may need a PFX round trip (`X509CertificateLoader.LoadPkcs12(cert.Export(Pfx))`) before SChannel will use it as a server certificate.
- For a phone browser remote: phones cannot pin a self-signed certificate. Options are plain HTTP on the LAN with a pairing token, which LocalSend also offers as an HTTP mode, or HTTPS with a one-time "accept certificate" step. Plain HTTP + a session token + a short-lived pairing code is the pragmatic choice. Keep it read-mostly and rate-limited.
- Web server: a raw `TcpListener` mini-handler is enough for a few JSON routes. `HttpListener` needs a urlacl for non-localhost bindings on Windows (https://www.awise.us/2006/04/10/httplistener-and-url-acls.html). Kestrel works without admin but pulls in the ASP.NET Core shared framework, which grows the self-contained publish size **(size not measured)**.
- `System.Net.Quic`: msquic ships with .NET on Windows, but Linux needs the `libmsquic` package (https://learn.microsoft.com/en-us/dotnet/fundamentals/networking/quic/quic-overview). That makes it a poor fit for an AppImage. Skip it unless NAT traversal lands.
- Noise: Noise.NET (Metalnem, MIT, last release 2018, libsodium native dependency): https://www.nuget.org/packages/Noise.NET/. Torann (newer, rev. 34, early release): https://www.nuget.org/packages/Torann. Neither adds anything over TLS with pinning for this app. Avoid.

### 3.3 NAT traversal (internet, not LAN)
- **Recommended: do not build it yet.** All the useful features below work on the LAN or by copy-paste. When needed:
- **iroh** (Rust, MIT/Apache-2.0, 1.x stable, QUIC + hole punching + relay fallback): https://github.com/n0-computer/iroh. The C# binding is **unofficial** `N0.IrohNet` 0.101.x (https://www.nuget.org/packages/N0.IrohNet/), a native library per RID. Its compatibility with iroh 1.x is unverified. The public relays are run by n0, so self-hosting is needed to avoid depending on a third party.
- **SIPSorcery** WebRTC data channels (ICE/STUN, pure C#), v10.0.17: https://www.nuget.org/packages/SIPSorcery. The license is BSD-3 plus a use-prohibition clause, which makes it not OSI-clean. **Excluded by decision (D5 in `docs/research/DECISIONS.md`).** Signalling still needs a server or copy-paste SDP.
- **dotnet-libp2p** (Nethermind): QUIC is in preview (1.0.0-preview.51), hole punching is "help wanted", and circuit relay is in progress. Not ready: https://www.nuget.org/packages/Nethermind.Libp2p.Protocols.Quic/1.0.0-preview.51
- STUN-only probing with Stun.Net 10.0.10 (https://packages.nuget.org/packages/Stun.Net) can tell you the NAT type, but hole punching still needs a rendezvous server. TURN always needs a server, which conflicts with "free, keyless".

### 3.4 Pairing and authentication UX
- **Recommended: QR or copy-paste of an invite** `nullwave://pair?h=<ip:port>&fp=<sha256>&t=<one-time token>`, built with the existing `QRCoder` and `ShareLink`. The scanner pins `fp`, and `t` proves who is initiating. Fallback: show an **SAS**, 6 digits derived from SHA-256(fpA‖fpB‖nonces), on both screens. The user confirms they match, as KDE Connect does with a hash over both public keys. Store trusted peers as full SPKI hashes in the keystore.
- PAKE (CPace/SPAKE2) would allow typing a short code without a QR, but .NET has no maintained implementation (OPAQUE.NET is a 0.1.2-alpha; https://www.nuget.org/packages/opaque.net/). Skip it. The SAS gives the same MITM resistance with ECDH from the BCL (`ECDiffieHellman`).
- Replay protection: per-session nonce + a monotonically increasing counter on control messages, and reject anything stale. TLS already covers this on the native transport.

### 3.5 Sync (playlists, library metadata)
- **Recommended for v1: no CRDT.** Use last-writer-wins per item, with a `(deviceId, lamport)` stamp, plus tombstones. Playlists are small and edited by one person on their own devices.
- If collaborative live editing is ever needed:
  - **YjsSharp**: MIT, pure C#, net8/net10, wire-compatible with Yjs 13.6 (https://www.nuget.org/packages/YjsSharp). It is new; maturity is unverified.
  - **YDotNet**: binds Yrs, needs native binaries (https://github.com/y-crdt/ydotnet).
  - **ycs**: stale since 2023 (https://github.com/yjs/ycs).
  - **Automerge**: only a Windows-only binding exists (https://www.nuget.org/packages/Automerge.Windows.CSharp). Avoid.
- Match tracks across devices by `(normalized title, artist, duration ±2 s)`, plus a content hash if present. Never by local GUID.

### 3.6 Synced playback (listening party)
- Model it on Snapcast: continuous clock-offset estimation (NTP-style ping/pong), audio chunks timestamped in server time, and drift corrected by small rate adjustments instead of seeks. Typical deviation is under 1 ms: https://github.com/snapcast/snapcast. For NullWave, peers playing **their own copy** of the same track with a shared "start at T, position P" plus periodic correction is far simpler than streaming the audio. A ±50 ms target is enough for a party.

### 3.7 What similar apps do
| App | Discovery | Auth | Notes |
|---|---|---|---|
| LocalSend v2 | UDP multicast 224.0.0.167:53317, HTTP scan fallback | HTTPS with self-signed cert, fingerprint = SHA-256(cert), optional PIN | REST `prepare-upload`/`upload` with session id + per-file token. The spec leaves filename sanitizing to implementers. https://github.com/localsend/protocol |
| KDE Connect | UDP broadcast on 1716, TCP 1714-1764 | TLS, self-signed, CN = device id, pinned certificate, verification key from both public keys | https://docs.rs/crate/kdeconnect-proto/0.2.0 |
| Syncthing | Local multicast + global discovery over HTTPS | Device ID = SHA-256(cert); relays see IDs but not data | https://docs.syncthing.net/users/security |
| Nuclear (AGPL) | none | none: the remote binds 0.0.0.0 | Phone remote "Nuclear Jam"; an MCP server. Do not copy its code (AGPL). https://github.com/nukeop/nuclear |
| Snapcast | n/a | n/a | Reference for synced playback. |

## 4. Feature ideas that fit NullWave

| Feature | What | Effort | Depends on |
|---|---|---|---|
| Signed profile cards | Add `PubKey` + `Sig` to `ProfileSharePayload` (V=2) and embed the `SignedBadge` objects. The receiver shows "verified" badges via `IsValidFor`. Offline, no networking. | S | Fix risk #1 (full-hash binding for new badges) |
| Register `nullwave://` | Windows HKCU `Software\Classes\nullwave` and a Linux `.desktop` `x-scheme-handler`, with single-instance argument forwarding. Makes profile links one-click. | S-M | Velopack install hooks **(unverified hook API)** |
| Playlist share string | `NW1.`-style payload of `(title, artist, duration)` plus an optional source URL, signed like profiles. The importer matches against the local library and offers downloads for misses. Works over chat, no networking. | S | Signed cards (reuses the code) |
| LAN remote from phone | Phone browser opens `http://<ip>:<port>` from a QR code. Small web UI: play/pause/next, volume, queue view, search the library. Pairing token in the QR, off by default, bound only to private-range interfaces, rate-limited. | M | Mini HTTP handler on `TcpListener`, Haukcode.Mdns (optional), Firewall UX |
| Library and playlist sync between own devices | Desktop to desktop over TLS with pinned SPKI. Syncs playlists, favorites, play counts, ratings (LWW + tombstones). Files are not synced (optional later, with strict filename sanitizing and a target root jail). | L | Transport, pairing, a portable identity decision (risk #3: the key is per-machine, so a "device group" is needed, not a shared key) |
| Campfire / listening party | Host shares a queue. Guests on the LAN add tracks and play in sync (each plays its own copy, or the host streams to guests who lack the file). | L | Transport, pairing, clock sync, track matching |
| Send a track to a friend on the LAN | LocalSend-style one-shot file push with accept prompt, size cap, sanitized name, and sha256 check. Could also **interop with LocalSend** by speaking its v2 protocol. | M | Transport, filename jail |
| Internet friend sync | Same as above, across NAT. | L+ | iroh or WebRTC, a relay, abuse handling. Defer. |

## 5. Recommended order

1. **Hygiene (S):**
   - Bind the Share Link button to `IsTrackSharingEnabled`, or hide it until links resolve.
   - Stop logging the full link.
   - Guard the null `_key`.
   - Move the badge issuer key to a file or environment variable.
   - Add a full SHA-256 fingerprint property next to the display one.
2. **Signed profile cards + playlist share strings (S):** all offline. Reuses `IdentityService`, `ProfileShareService`, and `QRCoder`. Add tests for tamper, wrong key, and badge-not-yours.
3. **`nullwave://` scheme registration + single-instance forwarding (S-M).**
4. **LAN remote control (M):** first real listener. Settles the listener, firewall, pairing-token, and threat-model pattern (MASTER-GUIDE "Campfire" prerequisite). No new dependency if discovery is QR-only. Add Haukcode.Mdns afterwards.
5. **Desktop-to-desktop TLS transport + QR/SAS pairing + trusted-peer store (M),** then **own-device sync (L)** on top.
6. **Campfire / listening party (L).**
7. **NAT traversal (L+):** only if users ask. Evaluate iroh via FFI or another MIT/Apache-2.0 WebRTC library at that point (SIPSorcery is excluded, D5).
