# Research decisions and implementation order

Status: approved by the maintainer. Phases 0 to 4 and the local part of Phase 7 are implemented (see Implementation order); the other items are docs only.
Source studies: [01](01-keyboard-shortcuts.md) to [08](08-networking-proxy.md).

## Approved decisions

| # | Area | Decision | Source study |
|---|------|----------|--------------|
| D1 | Keyboard | Single-letter shortcuts (N, P, M) stay on by default. Add a global switch that turns single-letter shortcuts off (meets WCAG 2.1.4). Add a user-editable `keymap.json`. | [01](01-keyboard-shortcuts.md) |
| D2 | Plugin store | Host the store index on GitHub. Run store plugins in an isolated child process that talks over stdin/stdout. Sign plugins with **Ed25519**. This replaces the ECDSA P-256 proposal in the implementation guide. | [06](06-plugin-store.md) |
| D3 | Wallpapers | Bundle one default scene: the 6 paintings already shipped (about 2.4 MiB; cap: 6 images, 5 MB), with licence and attribution metadata tracked per image, so first run works offline. Serve the full 48-image catalog by runtime download, cached on disk, with attribution metadata. | [05](05-wallpaper-scenes.md) |
| D4 | Streaks | Ship the proposed rules now: 04:00 local day boundary, 10 minutes of real active playback, streak shields, 24-hour repair window. Add local stats hooks so real listening times can tune the thresholds later. | [04](04-listening-streaks.md) |
| D5 | P2P | TLS 1.3 with full certificate hash pinning, QR code pairing, signed profile payloads, and no share links in logs. Use `SslStream` or QUIC, or an MIT/Apache-2.0 library. **SIPSorcery is excluded** because of its BDS/geographic licence rider. | [03](03-p2p-sharing.md) |
| D6 | Website (future idea, not scheduled) | Research kept as material for later. If built: Astro Starlight on GitHub Pages, English and Russian locales, built-in search. `release-drafter` for release notes. CI generates a static `updates.json` and plugin catalog JSON, so the app avoids the GitHub API rate limit. | [07](07-github-website.md) |
| D7 | Proxy | Store proxy credentials in the OS keystore, never in preferences. Harden diagnostics redaction. One proxy configuration for all app HTTP, playlist enumeration and yt-dlp. | [08](08-networking-proxy.md) |
| D8 | Gamepad | Use `ppy.SDL3-CS` (MIT) with neutral button prompts. Scheduled after Phase 7. Status: implemented (2026-12-07), off by default, Windows and Linux (not macOS). Not tested with a physical controller; Linux not run. | [02](02-gamepad-support.md) |
| D9 | Releases and commits (2026-12-07) | All current work ships as v0.6.6; there is no v0.6.7, the next release is v0.7.0. Commits are always split by topic. Merge to `main` by PR. | [OPEN-QUESTIONS](../OPEN-QUESTIONS.md) A |
| D10 | Source priority | YouTube first, local files core (online to local, sorted every way), then SoundCloud and Archive.org (audiobooks, rare songs); other sources stay for user choice. | B5 |
| D11 | Streak display | Streak shown in the Profile only; on the home page a fire icon by the avatar, hidden until hovered. "Streak at risk" notice opt-in, off by default. | G30-31 |
| D12 | Space key | Space always plays/pauses, except while typing in a text box. | D17 |
| D13 | Plugins for everyone | Any user may install unverified plugins after a warning and a no-liability agreement; verified plugins are reviewed (up to 1 week) by the maintainer or approved moderators. Bundled plugins stay in process. | I37-40 |
| D14 | Diagnostics | Crash reports and usage logs are always on and **local**. Anything sent to the developer stays opt-in. | M51 |
| D15 | P2P order | First: library sync between two NullWave apps, across the internet (not only LAN). Phone library sync later, without a NullWave phone app. | F26-27 |
| D16 | Media keys | OS media controls on by default, no setting: Windows SMTC over raw COM (`RoGetActivationFactory` + `ISystemMediaTransportControlsInterop.GetForWindow`, no package, TFM stays `net10.0`), Linux MPRIS2 via `Tmds.DBus.Protocol` (already shipped by Avalonia.FreeDesktop), no-op elsewhere. Any failure logs one warning. Status: implemented v0.6.6 (`Services/System/MediaControlsService.cs`); Windows verified live (flyout session, title, cover, play/pause, seek); Linux: a non-dev build on Fedora reported MPRIS fine (12-Dec, LINUX-HANDOFF §6), buttons not driven. | [10](10-media-keys-mix-wallpapers.md) §1, D18 |

## Priority fixes (before any feature work)

| # | Issue | Where | Fix |
|---|-------|-------|-----|
| P1 | Proxy URL with password saved as plain text in preferences JSON | `08` finding 3 | Move the password to the keystore. Add a redaction test. |
| P2 | Playlist enumeration never applies the proxy | `DownloadService.cs` (about line 842), `08` finding 2 | Route through the same network args as other yt-dlp calls. |
| P3 | Full share link written to the log | `TrackDetailViewModel.cs:331`, `03` finding 5 | Remove the link from the log message. |
| P4 | Share Link button ignores the track-sharing setting | `03` | Enforce `EnableTrackSharing` in the command. |
| P5 | Badge issuer takes its private key as a command-line argument | `03` | Read the key from a file or the keystore. |
| P6 | Keystore fallback key derived from machine ID and user name | `KeyStoreService.cs:102-108`, `03` | Review; fail closed where no OS secret store exists. |
| P7 | Trust rests on a 48-bit fingerprint | `IdentityService.cs:60-65`, `03` | Pin the full SHA-256 of the public key (D5). |

### Phase 0 status (2026-12-06): P1 to P7 done

Tests are in `tests/NullWave.Tests/Phase0SecurityTests.cs` unless named otherwise.

- **P1 done.** Proxy passwords move from `prefs.json` to the keystore (`Proxy:YtDlpProxy`, `Proxy:YtDlpGeoProxy`) on start-up (`Helpers/ProxyCredentials.cs`); Settings shows them masked; the full URL is rebuilt only in `YtDlpArgs.AppendNetworkArgs`, which passes an authenticated proxy to yt-dlp as `HTTP(S)_PROXY` env vars, not argv (yt-dlp reads `urllib.request.getproxies()` when `--proxy` is absent). Redactor: names containing `proxy` are secret, and `scheme://user:pass@` is masked in any text. Tests: `Redactor_masks_userinfo_in_urls_and_log_text`, `Redactor_treats_proxy_settings_as_secret`, `Migration_moves_the_proxy_password_into_the_keystore`, `Migration_leaves_the_password_in_prefs_when_no_os_store_can_keep_it`, `Ytdlp_gets_the_password_only_at_use_time_and_never_on_the_command_line`, `Settings_show_the_password_masked_and_keep_it_when_the_mask_is_left`. Left: the geo-verification proxy has no env equivalent, so its password still goes on the command line.
- **P2 done.** Playlist enumeration and the Spotify-bridge `ytsearch` call now use `YtDlpArgs.AppendNetworkArgs`. Test: `DownloadServiceTests.Playlist_enumeration_uses_the_proxy`.
- **P3 done.** The share link is no longer logged (`TrackDetailViewModel`), and `ClipboardHelper.SetTextAsync` logs only the length of copied text.
- **P4 done.** Share Link command has `CanExecute = EnableTrackSharing`, the button is hidden when off, and the handler checks again. Test: `Share_link_command_follows_the_track_sharing_setting`.
- **P5 done.** `tools/BadgeIssuer` reads the key from `--key-file` or `NULLWAVE_BADGE_KEY` and refuses `--key` (`tools/BadgeIssuer/README.md`). Tests: `Badge_issuer_refuses_a_raw_key_argument`, `Issued_v3_badge_verifies_and_binds_to_the_full_key_hash` (throwaway in-memory key).
- **P6 done.** Without an OS secret store (or when it fails), new secrets stay in memory for the session and are not written with the machine-derived key; legacy fallback data stays readable, deletes still reach disk, and it is re-encrypted into the OS store when one is available. Tests: `Without_an_os_store_new_keys_stay_in_memory_only`, `Legacy_fallback_keys_stay_readable_and_deletes_still_reach_disk`, `Legacy_fallback_keys_move_into_the_os_store_when_one_is_available`, `Existing_identity_still_loads_from_a_legacy_store_without_an_os_store`, `KeyStoreMigrationTests.Throwing_protector_fails_closed_and_keeps_the_key_in_memory`.
- **P7 done.** `IdentityService.PublicKeyHash` (full SHA-256 of the SPKI, hex) is the trust value; `NW-XXXX-XXXX-XXXX` is display only. New badges carry `RecipientKeyHash` (canonical `v3|...`); old `v2` badges bound to the short fingerprint stay valid (legacy binding, marked in code). The Install ID copy button now also copies the key hash for badge requests. Tests: `Issued_v3_badge_verifies_and_binds_to_the_full_key_hash`, `Legacy_v2_badge_bound_to_the_short_fingerprint_still_verifies`, `Public_key_hash_is_the_full_sha256_of_the_spki`.

## Implementation order

Each phase ends with build, `dotnet test tests/NullWave.Tests` and an app run with a log check.

1. **Phase 0: priority fixes.** P1 to P7. Security and bugs first.
2. **Phase 1: keyboard.** D1: the single-letter switch, `keymap.json`, and the Help tab listing all shortcuts.
   **Done (2026-12-07):** `Helpers/UI/Keymap.cs` (29 actions, defaults in code, `keymap.json` overrides read at start-up), Settings > General > Keyboard switch and "Open keymap file", Help tab generated from the keymap, new volume / queue reorder / settings-tab / F1 keys; tests in `KeymapTests.cs`.
3. **Phase 2: unified proxy.** D7: one proxy setting, keystore credentials, a Test button, and yt-dlp args applied everywhere.
   **Done (2026-12-07):** `Services/Network/AppProxy.cs` (Off/System/Custom, installed as `HttpClient.DefaultProxy`, read per request; loopback never proxied), yt-dlp `--proxy`/env per mode incl. `-U`, `YtDlpProxy` migrated to `ProxyUrl` (Custom) with its keystore password, Settings > Downloads > Network & Proxy with Test connection; tests in `ProxyTests.cs` (`Off_is_direct_even_when_the_system_has_a_proxy`, `System_follows_the_os_proxy_and_its_bypass`, `Custom_applies_address_credentials_and_bypass_and_never_proxies_loopback`, `Validate_accepts_only_schemes_dotnet_and_ytdlp_both_support`, `Legacy_ytdlp_proxy_becomes_the_custom_proxy_with_its_keystore_password`, `Ytdlp_gets_an_empty_proxy_when_off_so_env_proxies_are_ignored_too`, `Ytdlp_self_update_uses_the_proxy`, `An_existing_handler_follows_a_settings_change`). Gaps: LibVLC playback, yt-dlp bypass list, PAC fail-over, SOCKS DNS test (see `08`).
4. **Phase 3: P2P foundation.** D5: pinned TLS, QR pairing, signed profile payloads, and the `nullwave://` scheme registered with the OS.
   **Done (2026-12-07):** signed `NW2.` profile strings (`NW1.` shows as unverified, its badges dropped), `Services/P2P/` (TLS 1.3, mutual auth, full key-hash pinning, one-time invite/QR, the host user allows each pairing after comparing a 6-digit code shown on both screens (protocol v2, 60 s timeout = deny; v1 peers refused), `hello` and `get_profile` only), Settings > General > Devices (off at every start), `nullwave://` registration for installed builds; tests in `P2PTests.cs` (`Pairing_over_a_pinned_handshake_stores_both_sides_and_serves_hello_and_profile`, `Pairing_code_changes_with_either_key_or_the_token`, `Declined_or_unanswered_pairing_stores_nothing_and_uses_up_the_token`, `Host_without_a_confirmation_handler_declines`, `Other_protocol_version_is_refused_with_a_clear_message`, `Wrong_pin_is_rejected`, `Client_without_a_certificate_is_rejected`, `Invite_token_works_once_and_a_wrong_token_pairs_nobody`, `Invite_expires_on_the_host_even_if_the_guest_edits_the_expiry`, `Repeated_failures_throttle_the_address`, `Oversized_or_impossible_length_is_rejected`, `Malformed_message_is_rejected`, `Signed_profile_verifies_and_keeps_badges`, `Tampered_signed_profile_fails`, `Legacy_NW1_decodes_as_unverified_without_badges`, `Listener_is_off_by_default`, `Invite_round_trips_and_rejects_bad_input`). Gaps: no discovery, no file transfer or sync, no single-instance link forwarding, scheme registration never executed, not tested between two real machines or on Linux.
5. **Phase 4: streaks.** D4: a play-event table in wall-clock time (seeking excluded), the 04:00 rule, shields, repair window, and local stats hooks.
   **Done (2026-12-07):** `ListeningSegments` table (new, no backfill: old data has one date per track), `Services/Audio/ListeningRecorder.cs`, rules in `Helpers/Time/ListeningStreaks.cs`, Settings > General > Listening switch, Profile card, fire icon by the sidebar avatar, shown on hover (D11), `listening_stats`; tests in `ListeningStreakTests.cs` (`Day_starts_at_four_local`, `Dst_changes_do_not_lose_or_double_a_day`, `Ten_minutes_make_a_valid_day`, `Streak_stays_alive_until_the_day_after_is_over`, `Weekly_freeze_covers_one_miss_per_iso_week`, `Shield_is_earned_at_fourteen_days_used_first_and_the_pool_stops_at_two`, `Repair_window_lasts_one_day_and_works_once_per_streak`, `Travel_does_not_rewrite_stored_days`, `Days_after_today_are_ignored`, `Only_audible_time_counts_so_seeking_pausing_and_gaps_add_nothing`, `Heartbeat_saves_every_minute_so_a_crash_loses_little`, `Segment_splits_at_rollover_and_keeps_its_day_key`, `Dev_stats_report_the_daily_distribution`, `Existing_database_keeps_its_data_and_old_plays_are_not_backfilled`, `Stored_days_sum_segments_and_hold_back_future_ones`). Changed from `04`: the "no freeze in the last 7 days" repair condition is dropped (a day only goes uncovered after this week's freeze was used, so repair could never apply); segments split at 04:00; future-dated segments are held back, never deleted; the switch also stops measuring. Gaps: OS-level mute and silent output are not detected, a time-zone change is seen after restart, milestones are a text line (not badges), streak is not in profile sharing, real audible playback not tested.
6. **Phase 5: removed.** The website (D6) is a future idea only; its research in `07` stays as material for later.
7. **Phase 6: plugin store.** D2: GitHub index, Ed25519 signing, and child-process isolation, starting with Radio.
   **Partly done (2026-12-07), the store does not work yet** (see [../PLUGIN-STORE.md](../PLUGIN-STORE.md)). Done: index model, Ed25519 verification of the index and each package SHA-256 (placeholder key refuses everything), safe unzip, version/kind/permission checks, install/update/uninstall that leaves bundled and hand-installed plugins alone (`Services/Plugins/Store/`), `tools/NullWave.StoreSign`, radio plugins out of process through the hidden `--plugin-host` mode (no new executable, release scripts unchanged), "not configured yet" text on the Store tab; tests in `PluginStoreTests.cs`. Not done: index URL, download code, browse/install/update/uninstall UI, update checks, yank, key rotation, index rollback protection, non-radio kinds, OS sandbox (the child has the user's rights; redirects from allowed domains are not re-checked), end-to-end install from a real index.
8. **Phase 7: wallpapers.** D3: default scene bundled, catalog downloaded at runtime.
   - Done: attribution manifest for the 6 paintings (`Assets/Wallpapers/manifest.json`, shown in Appearance), rotation (off by default; 1/5/15/60 min or on track change; crossfade except at the Minimal tier), catalog download core (https, SHA-256, size and file-name checks).
   - Waits for a catalog repository: the real URL (now a `.invalid` placeholder), catalog fetch and browsing UI, cache cap with LRU pruning, licence allow-list, index signing.

Gamepad support (`02`) is decided (D8) but scheduled after Phase 7. The developer control channel, start-up flags and MCP server are built first, before Phase 0 (maintainer request, 2026-12-06).

## Open questions

1. **Ed25519 in .NET.** Decided: `BouncyCastle.Cryptography` (MIT) for store signature verification; app identity and profile signing stay ECDSA P-256. Confirmed (2026-12-07): the .NET 10 reference assemblies have no standalone Ed25519 type; the name appears only inside `CompositeMLDsa` algorithm ids (`MLDsa44WithEd25519`, `MLDsa65WithEd25519`).
2. **Existing bundled paintings.** Decided: keep all 6 as the default offline scene (D3 updated).
3. **Streak thresholds.** The 10-minute threshold and shield rule are guesses until the stats hooks show real listening times.
4. **Proxy speed.** Whether aria2c beats yt-dlp's own downloader is untested. Benchmark before changing defaults.
5. **Gamepad.** Decided (D8): `ppy.SDL3-CS` (MIT) with neutral prompts, after Phase 7.
6. **Website hosting.** Future idea only. When it is picked up: custom domain and HTTPS steps are unverified (`07`).
7. **Key-to-code mapping.** Answered in Phase 1: a focused list item took Space (selection) and arrow-key focus navigation took Ctrl+Up/Down before the bubbling window handler. Space and arrow shortcuts now match on the tunnel route, except inside an open combo box dropdown or menu (Space; v0.6.6 D12 dropped the focused-button exception, text inputs never get it) or when a slider, scroll bar, combo box or menu has focus (arrows). Other keys stay bubbling, so page handlers (Files Ctrl+L) still win.

## Research queue (from maintainer answers, 2026-12-07)

Each needs research and a plan before code. Details per item in [../OPEN-QUESTIONS.md](../OPEN-QUESTIONS.md).

| # | Topic | Target |
|---|-------|--------|
| R1 | Licence: plain MIT vs keep restrictions vs copyleft ([09](09-license-review.md)) | **done 2026-12-07: plain MIT, name/logo note in DISCLAIMER.md** |
| R2 | YouTube mix import: how many entries yt-dlp can return; count picker | v0.6.6 if small |
| R3 | Track editor: split long tracks/audiobooks into parts or chapters, crop, merge | v0.7.0 |
| R4 | Duplicate resolver window (same song from two sources) | v0.7.0 |
| R5 | Visual keymap editor (VIA-style keyboard) in its own window, conflict checker incl. other apps' global hotkeys | v0.7.0 |
| R6 | Unified search / command palette (Ctrl+K): library, settings with inline options, online search and import | v0.7.0 |
| R7 | Internet library sync between two NullWave apps: relay vs hole punching, cost, privacy | v0.7.0 |
| R8 | Phone library sync without a NullWave phone app (e.g. Subsonic/OpenSubsonic API) | v0.7.0 |
| R9 | Plugin store: verified vs unverified listings, moderators, liability text, website hosting | v0.7.0 |
| R10 | Wallpaper catalog: legally bundleable images, themes, GitHub Pages hosting limits | v0.7.0 |
| R11 | TV mode (Spotify-fullscreen-like) | later |
| R12 | Community translations: file format and platform for the planned languages | later |
| R13 | Logo: SVG concepts (placeholder plus wave background) for the maintainer to choose | anytime |
| R14 | Download queue improvements (pause/resume all, per-site limits, back-off) | v0.7.0 |
| R15 | Ideas from other open-source players: crossfeed and DSP, cover-flow, Deep Dive, mini-player, `nullwave://` playback commands, local control API ([12](12-reference-players-blueprint.md)) | ideas only, pick later |
| R16 | Plugin sandboxing: analysis and staged plan ([13](13-plugin-sandbox.md)) | stage 1 built, rest v0.7.0 |
