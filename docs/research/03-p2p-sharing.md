# P2P sharing research (v0.6.6)

Snapshot: 6-Dec-2026, branch `dev/v0.6.6`. Read-only. This goes deeper than [docs/P2P-RESEARCH.md](../P2P-RESEARCH.md), which covers the first survey. Items marked **(unverified)** were not confirmed against a primary source or by running code.

## 1. Current state (file paths)

Bottom line: NullWave still has **no network P2P code**. Nothing listens, discovers, or dials. What exists is an offline identity, signed badges, and copy-paste share strings. The prior claims were re-checked against the code and hold.

## Decision

Approved in [DECISIONS.md](DECISIONS.md), items D5 and P3 to P7:

- **Transport (D5):** TLS 1.3 with full certificate hash pinning (section 8.2). Use `SslStream` or QUIC, or an MIT/Apache-2.0 library.
- **Pairing (D5):** QR code pairing (section 4 and 8.4). Signed profile payloads (section 2.4). No share links in logs.
- **SIPSorcery is excluded.** Its BDS/geographic licence rider blocks adoption. It is not recommended anywhere in this study. Any WebRTC option needs a new decision.
- **Identity key stays ECDSA P-256.** The existing `IdentityService` key does not change. The Ed25519 decision (D2) applies only to plugin store signing, see [06](06-plugin-store.md).
- **Priority fixes (before P2P work):** P3 remove the share link from the log (section 2.5, `TrackDetailViewModel.cs:331`; the `:327` in DECISIONS.md is the `unknown-peer` line above it). P4 enforce `EnableTrackSharing` in the Share Link command (section 5.5). P5 read the badge issuer key from a file or the keystore, not argv (section 2.5). P6 review the keystore fallback key and fail closed where no OS secret store exists (section 2.1). P7 pin the full SHA-256 of the public key, not the 48-bit fingerprint (section 2.2).
- Open items: none of this is implemented. Phase order is in DECISIONS.md.

| Area | Where | State |
|---|---|---|
| Identity key (P-256) | `Services/System/IdentityService.cs:31-58` (create or load, PKCS#8 in keystore) | Working. Init failures are swallowed (`:54-57`), so `_key` can be null |
| Display fingerprint | `IdentityService.cs:60-65` (first 12 hex of SHA-256(SPKI), `NW-XXXX-XXXX-XXXX`) | 48 bits. Not suitable for authentication |
| Sign / export | `IdentityService.cs:67-68` (no null guard), `:70-83` static `Verify` | Working |
| Keystore | `Services/Security/KeyStoreService.cs:42` (Windows: DPAPI), `:48` (Linux: Secret Service), `:52` (other), `:102-108` legacy key | Fallback key is guessable (see section 3) |
| Signed badges | `Models/Profile/SignedBadge.cs`, `Helpers/Badges/*`, `tools/BadgeIssuer/Program.cs` | Working, local only. Bound to the 48-bit fingerprint |
| Profile share string `NW1.` | `Services/ProfileShareService.cs:20-21` (limits), `:38-52` encode, `:54-111` decode (V must be 0 or 1, `:102`) | Working, unsigned |
| Public code `NW-XXXX-XXXX` | `ProfileShareService.cs:26-36` (8 chars from SHA-256 of the fingerprint *string*, 40 bits) | Derived from the display string, so it cannot be verified |
| Share URI `nullwave://p/...` | `Helpers/Sharing/ShareLink.cs:52-83` | Parsing only. Nothing is registered with the OS |
| Track link `nullwave://{fp}/track/{guid}` | `ShareLink.cs:19-36`, `ViewModels/Library/TrackDetailViewModel.cs:327` | Dead end. The GUID is a local DB id |
| Track link gate | `Helpers/Platform/ClipboardHelper.cs:20` (checks `EnableTrackSharing`), `TrackDetailViewModel.cs:158` (`IsTrackSharingEnabled`), `Models/Settings/Preferences.cs:66` (default false) | The Share Link button XAML binding was not re-verified (unverified) |
| Paste routing | `ViewModels/Tools/TrackInputViewModel.cs:129, 250` (recognises `NW-`), `Views/ProfileWindow.axaml:729` (import box) | UI only |
| Sockets in code | `App.axaml.cs:14,116` (catch only), `Services/Plugins/PluginHttpHandler.cs:19` (outbound client), `tests/NullWave.Tests/ProviderPluginsTests.cs:280` (test-only loopback `TcpListener`) | No inbound listener in the app |

Searched and not found in app code: `TcpListener`, `HttpListener`, `UdpClient`, `SslStream`, `QuicConnection`, Mdns, OS scheme registration. Searched terms also include Share, Peer, Pair, Badge, Identity, and Profile (results are in the classes above).

**Tests:** 27 facts (`BadgePinningTests`, `IdentityAndBadgeTests`, `IdentityAndSharingTests`, `ProfileShareTests`, `TrackShareTests`). None cover networking.

**Roadmap:** `ROADMAP.md:389` (sharing foundation, marked done), `docs/MASTER-GUIDE.md:382` (Campfire needs pairing code and threat model first).

## 2. Security and trust

### 2.1 Key storage
- Windows: DPAPI when available (`KeyStoreService.cs:42`). This is per-user and machine-bound, so the key cannot move between devices.
- Linux: Secret Service when available (`:48`). Without it, the fallback is `LegacyDerivedProtector`.
- Fallback key (`:102-108`): `SHA256("{machineId}:{user}:nullwave-keystore-v1")`. Machine id is `/etc/machine-id` on Linux, else `Environment.MachineName`. Any local process running as the user can recompute this. Treat `keys.enc` in fallback mode as plaintext to that user. `UsesWeakerFallback` (`:25`) already exposes the state, so the UI can warn.

### 2.2 The 48-bit fingerprint
- `IdentityService.cs:60-65` keeps 12 hex characters (48 bits) of SHA-256(SPKI).
- A preimage-style search for a second key with the same display string costs about 2^48 key generations **(estimate, unverified)**. That is expensive but feasible with rented hardware.
- Badges (`SignedBadge.cs`) bind to this 48-bit string, so the same attack applies to badge binding.
- **Rule:** no authentication may use the display string. Pin the full SHA-256 of SPKI (or of the certificate DER, as Syncthing does). Add a `Fingerprint256` property next to the display one. New badges should carry `fp256` (canonical v3).

### 2.3 Pinning
- Nothing is pinned today. A profile names a `Code` and `Name`, which are free text.
- The model to copy is KDE Connect and Syncthing: a self-signed cert, a stored peer public key or cert hash, and a pinned identity after first pairing. Details are in section 4.

### 2.4 Unsigned payloads
- `ProfileShareService.cs:38-111`: payload has `Name`, `Code`, `Badges`, `TopTracks`, and `TopTags`, with no key and no signature. Anyone can claim any badge. Badges are not yet rendered for guests (only the overlap is shown), so the risk is latent.
- Fix: add `PubKey` (SPKI) and `Sig` over canonical JSON, or embed the `SignedBadge` objects and check `IsValidFor(fp256(PubKey))` on import.

### 2.5 Threats a malicious peer could send (once a listener exists)
| Threat | Where it would arise | Mitigation |
|---|---|---|
| Path traversal in file names | Any transfer (none exists yet). LocalSend's spec leaves sanitising to implementers | Take only the base name, reject `..`, reserved Windows names, and `:`. Write into a jailed temp dir, then move |
| Oversized messages | Any framed protocol. Current profile limit is 16 KB base64 and 128 KB inflated (`ProfileShareService.cs:20-21`) | Cap frame length (for example 64 KB control, 4 MB for a chunk), cap total transfer size, and cap concurrent sessions |
| Deflate bomb | Same pattern as profile decode (`:83-87` checks the output size as it inflates) | Keep the streaming cap |
| Replay of control messages | Not applicable today | TLS gives per-session replay protection. For any out-of-band token, add nonce and expiry |
| Impersonation via mDNS names | Discovery (section 5) | TXT data is a hint. Authenticate after connecting |
| Unauthenticated listener | Nuclear remote binds 0.0.0.0 (prior doc) | Bind to private ranges by default, require a pairing token, rate-limit |
| Log leakage | `TrackDetailViewModel.cs:331` logs the full link at Information | Stop logging it. Check that `LogRedactor` covers `NW-` ids (unverified) |
| Badge issuer key on argv | `tools/BadgeIssuer/Program.cs:6,30` | Read the key from a file or env var |

### 2.6 Trust model to adopt
- Trusted peers stored as full SPKI SHA-256, in the keystore, with a label and a date.
- Pairing requires a second factor: a QR or invite carrying the expected fingerprint and a one-time token, or a short authentication string (SAS) that both users compare.
- A peer with a weak (fallback) keystore is shown as "weak" and needs re-confirmation.

## 3. Transport options

| Option | .NET availability | Licence | Windows | Linux | NAT behaviour | Verdict |
|---|---|---|---|---|---|---|
| **TLS 1.3 over TCP, pinned self-signed cert** (`TcpListener` + `SslStream`) | BCL, no package | MIT (app) | Works. Ephemeral cert may need a PFX round trip before SChannel accepts it (from memory, unverified on .NET 10) | Works | LAN only, or port forward | **Recommended for v1** |
| **QUIC** (`System.Net.Quic`, msquic) | BCL | MIT (msquic) | msquic ships with .NET | Needs the `libmsquic` package (per prior doc, learn.microsoft.com quic overview) | Same as UDP, hole punching not included | Skip for v1. Poor fit for AppImage |
| **WebRTC data channels** (SIPSorcery) | NuGet, `SIPSorcery` 10.0.17 (pure C#) | BSD-3 plus a reported BDS use restriction added May 2025. Secondary sources disagree on wording; check the LICENSE file (unverified) | Yes | Yes | ICE and STUN, but signalling needs a server or copy-paste SDP | **Excluded (D5).** BDS/geographic licence rider. Not adopted |
| **libp2p** (dotnet-libp2p, Nethermind) | NuGet, preview (1.0.0-preview.51 per prior doc) | MIT | Yes | Yes | Hole punching "help wanted", relay in progress | Not ready |
| **iroh** (Rust) | Unofficial `N0.IrohNet` 0.101.x, native binary per RID | MIT or Apache-2.0 | Yes | Yes | QUIC, hole punching, relay | Defer. Binding compatibility with iroh 1.x unverified |

Prior doc sources: `https://www.nuget.org/packages/Nethermind.Libp2p.Protocols.Quic/1.0.0-preview.51`, `https://github.com/n0-computer/iroh`, `https://www.nuget.org/packages/N0.IrohNet/`.

Noise: `Noise.NET` (last release 2018, libsodium native) and `Torann` (early). Neither adds value over pinned TLS. Avoid.

## 4. Discovery

| Method | Pros | Cons | Verdict |
|---|---|---|---|
| **mDNS / DNS-SD** (`_nullwave._tcp`), Haukcode.Mdns | Standard. Pure managed, MIT. Prior doc lists v1.1.24 (unverified) | Dependency. Firewall prompt on Windows. Needs multicast on the LAN | Use after v1, as a hint only |
| **UDP multicast announce** (LocalSend style, `224.0.0.167:53317`) | BCL `UdpClient`, no dependency. LocalSend spec: announce flag, HTTP register fallback | Multicast blocked on some networks, Android quirks. Spec says use `224.0.0.0/24` | Good zero-dependency fallback |
| **UDP broadcast** (KDE Connect, port 1716) | Simple | Broadcast-only subnets, same firewall prompt | Acceptable, not needed if multicast works |
| **Manual `ip:port`** | Always works | Typing | Keep as fallback |
| **QR / invite** (`nullwave://pair?h=...&fp=...&t=...`) | No discovery, carries fingerprint, works with phones | One scan per pair | **Recommended primary pairing path** |

Windows firewall: the first `TcpListener` or `UdpClient` bind triggers a Windows Defender Firewall prompt. Plan a first-run explanation, and bind only when the user turns sharing on. Linux has no equivalent prompt, but `ufw` may block ports (unverified).

## 5. Transfer design

### 5.1 Chunking
- Chunk size 1 MiB default, configurable. Audio files are typically 3-30 MB, so this gives 3 to 30 chunks, each a single frame.
- Frame: `[4-byte length][1-byte type][payload]`. Cap length at 4 MiB. Control messages are JSON, capped at 64 KiB.

### 5.2 Resume
- Sender and receiver agree on a `transferId` (random 128-bit) and the full-file SHA-256 in the offer.
- Receiver writes to `<jail>/<transferId>.part` and keeps a bitmap of verified chunks in a sidecar file.
- On reconnect, the receiver sends its bitmap; the sender resumes from the first missing chunk.
- Offer expires after 24 h (proposed, not a standard).

### 5.3 Integrity
- Per-chunk SHA-256 in the offer (chunk list), plus full-file SHA-256 at the end.
- Reject and re-request on a bad chunk. Abort after N failures.
- TLS already protects the link. Per-chunk hashes are for resume and for audit of partial files.

### 5.4 Limits
- Max file size per transfer: 2 GiB (proposed).
- Max concurrent inbound sessions: 2.
- Rate limit: optional, token bucket at 8 MiB/s default (proposed).
- Offer confirm: the receiver must accept each offer. No auto-accept.

### 5.5 Permissions: what may be shared
- Respect `Preferences.EnableTrackSharing` (default false, `Models/Settings/Preferences.cs:66`). Keep it as a master switch, but it is currently not enforced by the Share Link button.
- Share only tracks the user owns locally (files in their library). Never share files obtained through the yt-dlp provider paths without a rights check. This is a legal risk, so default to no audio transfer at all in v1.
- Recommended v1 scope: metadata and playlists only (no audio). Audio transfer, if added later, must be opt-in per track, with a label that says "you are responsible for rights".

### 5.6 What to share, by phase
| Content | Risk | Phase |
|---|---|---|
| Signed profile cards (metadata, badges) | Low | 1 |
| Playlist as (title, artist, duration) plus optional source URL | Low | 1 |
| Playlist and favourites sync between own devices | Low to medium (own data) | 2 |
| Audio file push | High (copyright, path, size) | 3, opt-in |

## 6. Comparison with other apps

| App | Discovery | Trust | Transfer | Relevance |
|---|---|---|---|---|
| **LocalSend** v2 | UDP multicast 224.0.0.167:53317, HTTP register fallback, legacy HTTP scan. Spec at `https://github.com/localsend/protocol` | HTTPS with self-signed cert; fingerprint = SHA-256 of cert; optional PIN (search summary, details unverified) | REST `prepare-upload` and `upload` with session id and per-file token. Filenames sanitising left to implementers | Closest model for "send a track to a friend on the LAN". Interop possible |
| **KDE Connect** | UDP broadcast 1716, TCP 1714-1764 | TLS, self-signed, CN = device id, pinned cert, verification from fingerprints of both certs | Plugin packets over TLS | Closest model for pairing and trust (see `https://docs.rs/crate/kdeconnect-proto/0.2.0/source/src/transport/tls.rs`) |
| **Syncthing** | Local multicast plus global discovery over HTTPS | Device ID = base32 SHA-256 of cert DER, with check digits (`https://docs.syncthing.net/dev/device-ids.html`) | Block exchange with per-block hashes, resume | Best model for full SHA-256 identity and per-block integrity |
| **PairDrop / Snapdrop** | WebSocket signalling server, same-IP grouping | Ephemeral, no pinning. Trust is the user confirming the device on screen | WebRTC data channel | Shows the UX of "accept on screen", but needs a server. Not researched further (unverified) |
| **Resilio Sync** | Multicast and tracker | Read-only and read-write secrets, device keys | Proprietary block protocol | Not researched further (unverified) |
| **Spotify Jam** | QR or Bluetooth for in-person, account for remote | Accounts. Premium host | Shared queue, each device streams from Spotify | Reference for group queue UX: host controls, guest add. Premium gating is a business choice. Limit 32 people (press coverage, dates vary) |
| **Apple SharePlay** | Account and FaceTime session | OS-level | Sync of media playback, not files | Not researched further (unverified) |
| **Nuclear** (AGPL) | none, remote binds 0.0.0.0 | none | none | Do not copy code. Lesson: avoid unauthenticated ports |
| **Snapcast** | n/a | n/a | Clock sync for synced audio | Reference for synced playback (prior doc) |

## 7. Gap table

Effort: S = under a week, M = 1 to 3 weeks, L = more than 3 weeks.

| # | Feature | Current state | Needed change | Effort |
|---|---|---|---|---|
| G1 | Full-hash identity | 48-bit display fingerprint only (`IdentityService.cs:60-65`) | Add `Fingerprint256` (full SHA-256 SPKI). New badges use `fp256` | S |
| G2 | Signed profiles | Unsigned (`ProfileShareService.cs:38-111`) | Add `PubKey` and `Sig`. Verify on import | S |
| G3 | Keystore weak fallback | Guessable key (`KeyStoreService.cs:102-108`) | Warn in UI (`UsesWeakerFallback`), mark peer identities as weak | S |
| G4 | Null identity guard | `_key` can be null (`IdentityService.cs:54-57, 67-68`) | Guard `Sign`, `ExportPublicKey`, and hide P2P UI when null | S |
| G5 | Share Link gate | Button always visible, toggle ignored (`TrackDetailView.axaml:213`, prior doc) | Bind to `IsTrackSharingEnabled` or hide until links resolve | S |
| G6 | Log leakage | Full link logged (`TrackDetailViewModel.cs:331`) | Stop logging the link. Confirm `LogRedactor` covers `NW-` | S |
| G7 | Dead `unknown-peer` fallback | `TrackDetailViewModel.cs:327` | Remove | S |
| G8 | `nullwave://` registration | None (`ShareLink.cs:11` comment) | HKCU `Software\Classes\nullwave`, Linux `.desktop` `x-scheme-handler`, single-instance forwarding | S-M |
| G9 | Badge issuer key on argv | `tools/BadgeIssuer/Program.cs:6,30` | Read from file or env var | S |
| G10 | Transport | No listener or TLS code | `TcpListener` + `SslStream` TLS 1.3, pinned self-signed cert from identity key | M |
| G11 | Pairing | Copy-paste only | QR or invite with fingerprint and one-time token, SAS fallback | M |
| G12 | Trusted peer store | None | Keystore entries keyed by SPKI SHA-256, label, date | S |
| G13 | Discovery | None | v1: QR only. Later: UDP multicast or mDNS | S (QR) / M (multicast) |
| G14 | Framing and limits | None | Length-prefixed frames, caps, JSON control messages | S |
| G15 | Transfer offer and accept | None | Offer, confirm, deny, name sanitising, jailed write | M |
| G16 | Chunking, resume, hashes | None | 1 MiB chunks, bitmap resume, SHA-256 per chunk and per file | M |
| G17 | Rate limit | None | Token bucket | S |
| G18 | Replay and session | None | TLS session plus nonce and expiry on tokens | S |
| G19 | Windows firewall UX | None | First-run explanation, bind on opt-in only | S |
| G20 | Playlist share (offline) | None | Signed `NW1.`-style payload of title, artist, duration | S |
| G21 | Sync (own devices) | None | LWW per item with `(deviceId, lamport)` and tombstones | L |
| G22 | Listening party | None | Shared queue, synced start via clock offset (Snapcast model) | L |
| G23 | NAT traversal | None | Defer. Revisit iroh or WebRTC after licence check | L+ |

## 8. Recommended protocol

### 8.1 Identity
- Long-term key: existing P-256 (`IdentityService`), unchanged. The Ed25519 decision (D2) is for plugin store signing only. Identity = SHA-256(SPKI DER), full 32 bytes, displayed as base32 with check digits (Syncthing style).
- Certificate: self-signed X.509 from the same key via `CertificateRequest`, CN = identity id, 10-year validity. Pinning is on the SPKI hash, not the cert.

### 8.2 Transport
- TCP port in a fixed range (proposed 53318, range fallback). TLS 1.3 only, `SslStream`, client and server certificates both required.
- After TLS, each side sends a `Hello` frame and checks that the peer's cert hash matches the pinned value. First pairing is the only time an unknown key is accepted.

### 8.3 Messages
All messages are length-prefixed JSON (v1). Binary chunk frames use a type byte.

```json
{
  "v": 1,
  "type": "hello",
  "id": "<base32 SPKI SHA-256>",
  "name": "Alex's PC",
  "caps": ["meta", "playlist"],
  "nonce": "<base64 16 bytes>",
  "ts": 1765000000
}
```

Other types: `pair_request` (with the invite token HMAC), `pair_confirm` (SAS result), `offer` (`transferId`, name, size, file SHA-256, chunk count), `accept`, `chunk` (index, bytes), `chunk_ack` (index, ok), `done` (file SHA-256), `cancel`.

### 8.4 Handshake
1. Initiator scans QR (or pastes invite): `nullwave://pair?h=<host:port>&fp=<expected SPKI hash>&t=<token>`.
2. TLS handshake. Peer must present a cert whose SPKI hash equals `fp`.
3. `hello` both ways. Versions must overlap (`v`).
4. Pair: token proves the scanner has the QR. Both sides show a 6-digit SAS (SHA-256 over both SPKI hashes and nonces) and the user confirms.
5. Store trusted peer. Later connections require the pinned hash.

### 8.5 Versioning
- Protocol integer `v` in every message. Unknown types are ignored. Unknown `v` closes the connection with a `cancel`.
- Profile payload `V` moves to 2 (signed). Canonical signing bytes are the JSON with keys in fixed order, as with the badge canonical form.

## 9. Phased plan

| Phase | Scope | Gaps | Depends on |
|---|---|---|---|
| 0. Hygiene | G4, G5, G6, G7, G9 | S | None |
| 1. Offline trust | G1, G2, G3, G12 (store only), signed profile and playlist strings | S | Phase 0 |
| 2. Scheme and link | G8, nullwave://pair links, QR invite | S-M | Phase 1 |
| 3. First listener | G10, G14, G18, G19, G11, G13 (QR only) | M | Phase 2 |
| 4. Metadata exchange | Hello, playlist send over TLS, accept prompt | M | Phase 3 |
| 5. File transfer | G15, G16, G17 (no audio by default) | M | Phase 4 |
| 6. Own-device sync | G21 | L | Phase 5 |
| 7. Listening party | G22 | L | Phase 4, clock sync |
| 8. Internet | G23 | L+ | Licence check, relay plan |

Each phase should ship with tests: tamper, wrong key, replay, oversize frame, traversal filename, and a bad chunk hash.

## 10. Open questions
- Does the product want audio transfer at all, given copyright? Recommended answer: metadata first, audio opt-in later.
- Should pairing be mandatory for playlist exchange, or allow an unauthenticated "send a card" path?
- Does the app need LocalSend interop, or a native protocol? Interop gives free reach but locks the wire format to LocalSend v2.
- Is Premium-style gating (Spotify Jam) wanted for listening parties?
- Does `TrackDetailView.axaml` bind the Share Link button to `IsTrackSharingEnabled`? Not verified this pass.
- Haukcode.Mdns latest version and licence, .NET 10 TLS PFX behaviour on Windows, and whether `System.Net.Quic` works on the AppImage: unverified.
- SIPSorcery LICENSE text: unverified. Moot, because SIPSorcery is excluded (D5).

## 11. Sources

Code (all paths relative to the repo):
- `Services/System/IdentityService.cs`, `Services/Security/KeyStoreService.cs`, `Helpers/Sharing/ShareLink.cs`, `Services/ProfileShareService.cs`, `ViewModels/Library/TrackDetailViewModel.cs`, `Helpers/Platform/ClipboardHelper.cs`, `Models/Settings/Preferences.cs`, `tools/BadgeIssuer/Program.cs`, `ROADMAP.md`, `docs/MASTER-GUIDE.md`.
- Earlier survey: [docs/P2P-RESEARCH.md](../P2P-RESEARCH.md).

Web:
- LocalSend protocol: https://github.com/localsend/protocol
- Syncthing device IDs: https://docs.syncthing.net/dev/device-ids.html
- Syncthing security: https://docs.syncthing.net/users/security
- Syncthing device ID command line (community): https://forum.syncthing.net/t/how-to-calculate-deviceid-via-command-line/12222
- KDE Connect TLS (third-party implementation): https://docs.rs/crate/kdeconnect-proto/0.2.0/source/src/transport/tls.rs
- SIPSorcery package: https://www.nuget.org/packages/SIPSorcery
- SIPSorcery mirror (possibly stale licence text): https://gitee.com/imiyu/sipsorcery
- Spotify Jam support: https://support.spotify.com/us/article/jam/
- Spotify Jam newsroom: https://newsroom.spotify.com/tag/jam/
- Prior survey sources (Haukcode.Mdns, Makaretu, N0.IrohNet, Nethermind libp2p, Snapcast, Nuclear): see [docs/P2P-RESEARCH.md](../P2P-RESEARCH.md) section 3.

Not researched (gaps): Resilio Sync, PairDrop/Snapdrop docs, Apple SharePlay, current .NET QUIC on Linux.
