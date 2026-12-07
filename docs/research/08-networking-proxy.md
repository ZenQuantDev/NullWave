# 08 - Networking, proxy, and download speed research

Status: research and plan only. No application source, build files, or git state were changed.
Scope: how NullWave makes network calls today, what proxy support should look like, and what
can make downloads faster and safer. Citations are marked "verified" when the text was read
during this session. Items marked "from memory" or "unverified" need a check before they are
relied on.

## Decision

Approved in [DECISIONS.md](DECISIONS.md), item D7 (Phase 2), with priority fixes P1 and P2:

- **D7:** one proxy configuration for all app HTTP, playlist enumeration and yt-dlp (Proxy design). Proxy credentials go in the OS keystore, never in preferences (Proxy credentials). Diagnostics redaction is hardened (Diagnostics).
- **P1:** move the proxy password out of the preferences JSON into the keystore, and add a redaction test.
- **P2:** route playlist enumeration through the same network args as other yt-dlp calls. Claim verified in code: the enumeration call at `Services/Download/DownloadService.cs:842-850` builds its args and runs yt-dlp without `YtDlpArgs.AppendNetworkArgs` (`Helpers/YtDlpArgs.cs:9`). The other download path adds it at `DownloadService.cs:340`, and the metadata fetcher at `Services/Metadata/YtDlpMetadataFetcher.cs:54`.
- **Diagnostics claim verified by reading:** `Helpers/Diagnostics/DiagnosticsRedactor.cs:172-194` (`IsSecretName`) matches property names only. `YtDlpProxy` matches none of its words, so its value goes through `RedactPaths` alone (`:94` `RedactPreferencesJson`, `:151-161`), which has no rule for `user:pass@`. A redaction test must confirm this before the fix. No test was run in this pass.
- Open items: the aria2c and yt-dlp speed comparison (DECISIONS.md open question 4) and the open questions below.

### Built in Phase 2 (2026-12-07)

- **Settings:** `Preferences.ProxyMode` (`Off` | `System` | `Custom`, default `System` = previous behaviour), `ProxyUrl` (`scheme://[user@]host:port`, no password), `ProxyBypass` (default `localhost;127.0.0.1;::1`; `,` `;` or space separated; `example.com`, `.example.com`, `*.example.com` match sub-domains). Password in the keystore as `Proxy:ProxyUrl`. On load, a non-empty `YtDlpProxy` becomes `ProxyUrl` with mode Custom (a bare `host:port` gets `http://`), and the `Proxy:YtDlpProxy` keystore password moves to `Proxy:ProxyUrl`. `YtDlpGeoProxy` stays a separate yt-dlp-only field.
- **Schemes (verified):** .NET 10 `SocketsHttpHandler` accepts `http`, `https`, `socks4`, `socks4a`, `socks5`, `socks5h` (its `NotSupportedException` text lists exactly these; checked with a local listener). yt-dlp's requests handler accepts the same six (`_SUPPORTED_PROXY_SCHEMES` in `yt_dlp/networking/_requests.py`; the urllib fallback has no `https`). Anything else is rejected in Settings with a message and never used.
- **App HTTP:** `Services/Network/AppProxy.cs` is an `IWebProxy` installed as `HttpClient.DefaultProxy` in `Program.Main` before any request. Every handler without its own proxy (all `new HttpClient()` in the app, `PluginHttpHandler`'s shared `SocketsHttpHandler`, in-process plugin clients) asks it per request, so settings changes apply without recreating handlers. Off = direct; System = the OS proxy .NET found at start-up; Custom = `WebProxy` address plus `NetworkCredential` from the URL user and keystore password, with the bypass list. Loopback destinations are always direct, so the Ollama / OpenAI-compatible plugins on localhost and the Developer-tab Ollama probe stay direct; remote OpenAI-compatible servers use the proxy. The dev control channel is a named pipe, not HTTP.
- **yt-dlp:** Custom: `--proxy <url>`, or `HTTP(S)_PROXY` env when there is a password (Phase 0). Off: `--proxy ""`, which `YoutubeDL.proxies` turns into `__noproxy__` (verified in `YoutubeDL.py`), so env proxies are ignored too. System: yt-dlp falls back to `urllib.request.getproxies()` (env vars, then the Windows registry `ProxyServer`), which does not evaluate PAC or auto-detect, so on Windows NullWave passes the proxy .NET resolves for `https://www.youtube.com/` when there is one. `yt-dlp -U` now gets the same args.
- **Test connection:** one GET to `https://api.github.com/repos/ZenQuantDev/NullWave/releases?per_page=1` (already contacted by the update check) through the configured proxy; shows OK + latency + source (`none`, `system (host:port)`, `system (direct)`, `custom`) or the error.
- **Redaction:** `ProxyUrl`, `ProxyBypass` and the password stay secret in diagnostics and the dev channel (`list_settings` shows `<hidden>`, `set_setting` refuses them); `ProxyMode` is shown. Live run: `fakepass` was in no file under the test home after migration and two tests.
- **Remaining gaps:** LibVLC playback (radio streams, URL playback) does not use the proxy; the bypass list does not reach yt-dlp (no flag); System mode loses .NET's PAC multi-proxy fail-over (only the first proxy is used) and does not pass system proxy credentials to yt-dlp; SOCKS DNS behaviour not captured (.NET `socks5` already sends the host name to the proxy); no TLS-issuer or yt-dlp `--simulate` check in the Test button.

## Summary

- Proxy support is a single text box (`YtDlpProxy`, plus `YtDlpGeoProxy`) that is passed only to
  yt-dlp. Every direct .NET `HttpClient` (metadata, thumbnails, plugins, update checks, radio)
  ignores it and uses the OS default proxy instead.
- The proxy is not applied to yt-dlp playlist enumeration (`Services/Download/DownloadService.cs:842-850`, verified in code).
  This is a real gap, not just a documentation issue.
- The proxy URL is stored in plain text in the preferences JSON. A URL with embedded
  `user:password@` would be stored unencrypted, and the diagnostics redactor does not match
  the name `YtDlpProxy`.
- Download throughput is mostly decided by yt-dlp, not by NullWave's `HttpClient`. The
  `SocketsHttpHandler` tuning helps only the non-yt-dlp calls, which are small.
- The aria2c option is hard-wired by yt-dlp to 16 connections and 16 splits (verified). NullWave
  adds its own `-x 16 -k 1M -s 16` on top, which duplicates those values.
- No `.part` handling, no HTTP `Range` requests, and no `Retry-After` handling exist in the
  download code. Resume depends on yt-dlp's own behaviour.

## Current network paths

Timeouts and retry policies are as written in the code. "Proxy honoured" means NullWave's own
proxy setting reaches the request. Requests that use the OS default proxy are marked "OS default
only".

| Path | File | Timeout | Retry | Proxy honoured |
|---|---|---|---|---|
| yt-dlp track download | `Services/Download/DownloadService.cs` (`AppendSpeedAndAuthArgsAsync`, about line 338; download run about line 561) | 20 min per run | One retry without cookies on cookie failure (about line 668); 429 detection by stderr text, backoff multiplier up to 8x between playlist tracks | Yes: `--proxy`, `--geo-verification-proxy` via `Helpers/YtDlpArgs.cs`. With aria2c, yt-dlp passes `--all-proxy` (verified in `yt_dlp/downloader/external.py`) |
| yt-dlp playlist enumeration (`--flat-playlist --dump-json`) | `Services/Download/DownloadService.cs` (about line 842) | 5 min | None | **No.** `metaArgs` never calls `YtDlpArgs.AppendNetworkArgs` |
| yt-dlp metadata (`--print` for title, artist, thumbnail, duration) | `Services/Metadata/YtDlpMetadataFetcher.cs` (about line 54) | 15 s | None | Yes |
| YouTube Data API | `Services/Metadata/YouTubeMetadataFetcher.cs` | 8 s, per-host circuit breaker | Circuit breaker, threshold 3, open 15 min (`Helpers/Resilience/CircuitBreaker.cs` defaults) | OS default only |
| Thumbnails | `Services/Metadata/ThumbnailDownloader.cs` | 8 s | Session negative cache for 404 | OS default only |
| Spotify page scrape | `Services/MetadataService.cs` (about line 147) | 10 s | None | OS default only |
| Spotify bridge | `Services/Integration/SpotifyBridgeService.cs` | 15 s | None found | OS default only |
| Radio directory | `Services/RadioBrowserProvider.cs` | 15 s | Tries several hosts in turn | OS default only |
| Plugin `host.Http` | `Services/Plugins/PluginHttpHandler.cs` | 15 s | Circuit breaker per plugin and host | No explicit proxy; `SocketsHttpHandler` default (OS default unless changed) |
| Local AI (Ollama, OpenAI-compatible) | `plugins/NullWave.Plugins.Ollama/OllamaPlugin.cs`, `plugins/Shared/OpenAICompatPlugin.cs` | 5 s quick, infinite for generation | None | Own `HttpClient`; should bypass proxy (see Security) |
| yt-dlp self-update (GitHub API) | `Services/System/DependencyUpdateService.cs` | 8 s | None found | OS default only |
| App update check | `Services/System/UpdateService.cs` | 8 s | None found | OS default only |
| Track detail art lookup | `ViewModels/Library/TrackDetailViewModel.cs` (about line 470) | 8 s | None | OS default only |
| Dev tools probe | `ViewModels/Settings/SettingsViewModel.DevTools.cs` (about line 152) | 2 s | None | OS default only |

Other download-related facts from the code:

- Concurrency: `SemaphoreSlim(2, 5)` in `DownloadService.cs` (about line 137). The setting
  `MaxConcurrentDownloads` defaults to 2 (`Models/Settings/Preferences.cs`) and is clamped to 1..5
  in `UpdateConcurrencyLimit`.
- Playlist throttle: a random delay of 3 to 8 s between tracks without cookies, or 0.6 to 1.8 s
  with cookies, multiplied by the backoff value (1x to 8x) (`GetThrottleDelayMs`, about line 363).
- Rate-limit signal: only the stderr strings `HTTP Error 429` and `Too Many Requests`.
- Proxy settings: `Preferences.YtDlpProxy` and `YtDlpGeoProxy` (`Models/Settings/Preferences.cs`,
  lines 12-13). The UI is in `Views/Settings/DownloadsTab.axaml` (section "NETWORK & PROXY",
  about lines 136-156). It is two text boxes with no validation and no test button.
- The `Settings_PageDesc_Advanced` string says "network, proxy", but the proxy controls live on
  the Downloads tab. This is a labelling inconsistency.
- `ROADMAP.md` (line 349) says "HTTP/SOCKS5 proxy routing for yt-dlp and metadata calls". Only
  yt-dlp calls are covered in code. The placeholder text mentions `socks5://`, which yt-dlp
  accepts (from memory of its README; the fetched README did not show this section).
- `Helpers/NetworkHosts.cs` lists 21 hosts with purpose and whether a key is needed. It is a
  disclosure list, and it does not include the yt-dlp source sites in the way the download
  code uses them (Bandcamp, Audiomack, Archive.org, Mixcloud are listed; SoundCloud and YouTube
  are reached through yt-dlp and are not listed as hosts). This list should be kept in step with
  the proxy work.
- `PRIVACY.md` says NullWave itself does not transmit user data, and that third-party services
  see the user's IP address. The proxy text must not promise more than this (for example, "your
  IP is hidden") unless the proxy actually does that.

## Proxy facts for .NET 10 and yt-dlp

Verified in this session:

- `HttpClientHandler.Proxy` defaults to `null`. When it is `null`, the handler uses the proxy
  settings inherited from the machine's Internet options. If none are set, the request goes out
  directly. A proxy set on the property overrides the Internet options. Local destinations (flat
  names, loopback, same domain suffix) are bypassed. Source:
  [HttpClientHandler.Proxy](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpclienthandler.proxy)
- `SocketsHttpHandler` exposes `Proxy`, `UseProxy`, `Credentials`, and `DefaultProxyCredentials`
  (the last is for the default system proxy). Source:
  [SocketsHttpHandler](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.socketshttphandler)
- `HttpClient.DefaultProxy` on Linux reads environment variables. The documented names are
  `HTTP_PROXY` and `HTTPS_PROXY`. If none are set, it uses a "no proxy" instance. Source (search
  snippet, not read in full):
  [HttpClient.DefaultProxy](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpclient.defaultproxy)
- Runtime source for the Unix behaviour is in
  [HttpEnvironmentProxy.Unix.cs](https://source.dot.net/System.Net.Http/System/Net/Http/SocketsHttpHandler/HttpEnvironmentProxy.Unix.cs.html)
  (listed, not read). Whether `ALL_PROXY`, lowercase variants, and `NO_PROXY` are honoured by
  .NET is an open question.
- yt-dlp's aria2c downloader passes `--all-proxy <proxy>` (verified in
  [external.py](https://raw.githubusercontent.com/yt-dlp/yt-dlp/master/yt_dlp/downloader/external.py)).
  yt-dlp also fixes the aria2c options to `-x16 -j16 -s16 --min-split-size 1M` (verified). NullWave's
  extra `aria2c:-x 16 -k 1M -s 16` is appended after these.

From memory, not verified this session (check before relying on them):

- yt-dlp's `--proxy` accepts `http`, `https`, `socks4`, and `socks5` URLs, and includes
  credentials in the URL. The README section was not readable in this session.
- .NET has no built-in SOCKS support in `SocketsHttpHandler` or `HttpClientHandler`. A SOCKS
  path needs a custom `ConnectCallback` or a third-party package. No package was checked for
  licence or maintenance.
- Windows system proxy: the Internet options include auto-detect and PAC settings. .NET's
  default path reads these through the same settings as "inherited from Internet options" above.
  Whether WPAD and PAC scripts are evaluated for `HttpClient` needs a test on a machine with a
  PAC file.
- Kerberos and NTLM proxy authentication: `Negotiate` on `ICredentials` is the usual route in
  .NET. Not tested.

## Proxy design

Recommended behaviour, in order of value:

1. One proxy resolver, used by every outbound path. A single function returns the effective
   proxy and its source. The sources are "custom setting", "environment", "system", or "none".
   yt-dlp calls get `--proxy` from the same function. `HttpClient` users get a
   `SocketsHttpHandler` with `Proxy` set from it.
2. Modes: Off (direct, ignores system proxy), System (OS default, which is what .NET does today),
   and Custom (scheme, host, port, optional user and password, bypass list).
3. Bypass list applied to both yt-dlp (`--proxy` is used only for hosts not in the list, so this
   needs a small wrapper, or the list is documented as a limit) and to .NET (`BypassList` on the
   `IWebProxy`). Localhost and LAN addresses should always bypass.
4. Fix playlist enumeration to call `AppendNetworkArgs` like the other yt-dlp calls. This is a
   one-line bug fix and should go first.
5. Keep the existing `YtDlpGeoProxy` field. It is a yt-dlp-only setting and should stay separate.

Open design question: yt-dlp has no bypass flag, so a bypass list for yt-dlp needs either a
per-host decision in NullWave (set `--proxy` only for the source host) or a note in the UI that
the bypass list applies only to NullWave's own calls.

## Settings UI proposal

One section, "Proxy", on the Downloads tab, with the existing text boxes replaced:

- Mode: Off / System / Custom (radio buttons).
- Custom fields, shown only in Custom mode: scheme (http, https, socks5, socks5h), host, port,
  username, password (masked), bypass list (comma-separated; localhost and LAN always bypassed).
- A "Test connection" button. It shows:
  - the effective proxy and its source ("custom", "environment variable", "system", "none"),
    with the password never shown;
  - TCP connect time and TLS handshake time to the proxy;
  - HTTP status and total latency from a fixed connectivity URL (the choice of URL is open);
  - a yt-dlp check: one `--simulate` run on a known public URL through the same proxy.
- Save-time validation: scheme must be one of the four listed; port 1 to 65535; host must not
  contain a path. Errors are shown inline.

## Proxy credentials

- Store the proxy password in the keystore (`Services/Security/KeyStoreService.cs`, the same
  mechanism as API keys in `Services/Security/ConfigService.cs`), under a name such as
  `Proxy:Password`.
- Keep the username and host in preferences if you want them visible. Keeping the username in the
  keystore too is the safer default.
- Never put credentials in the URL that is written to logs or to yt-dlp's command line in logs.
  Build the yt-dlp argument in memory, and log a copy with the credentials removed.
- The `--proxy` argument is visible to other processes in the process list. For yt-dlp, the
  alternative is an environment variable (`HTTP_PROXY` / `HTTPS_PROXY`), which is also readable
  by the same user. Either way, credentials passed to a child process are exposed locally. This
  should be documented in the UI, and a test should show that the URL does not reach the log.

## Speed

What can change speed, and what is verified:

- Most track bytes are fetched by yt-dlp. Changing `HttpClient` settings does not change those
  bytes. The `SocketsHttpHandler` settings that help are for the small API and metadata calls.
- `SocketsHttpHandler` settings verified to exist: `PooledConnectionLifetime` (already set to
  5 min in `PluginHttpHandler`), `PooledConnectionIdleTimeout`, `MaxConnectionsPerServer`,
  `EnableMultipleHttp2Connections`, `EnableMultipleHttp3Connections`. HTTP/2 and HTTP/3 are
  negotiated through ALPN by default on HTTPS. The default for HTTP/3 was not confirmed.
- Shared handler: the non-yt-dlp `HttpClient` instances are static and each makes its own
  handler. Moving them to one shared `SocketsHttpHandler` (as plugins already do) would
  share the connection pool and make proxy settings apply everywhere from one place.
- aria2c (opt-in, `UseAria2c`): splits each file into 16 connections. Verified from the aria2
  manual: `--max-connection-per-server` defaults to 1, `--split` to 5, `--min-split-size` to 20M,
  and `--max-tries` to 5 with `--retry-wait` 0. The manual page fetched did not state a maximum
  for `-x`.
- Cost of splitting: each connection repeats TLS setup and the server-side rate check. For small
  audio files (a few MB), a split download is often slower than one connection. Splitting helps
  mainly on long files and on connections where one TCP stream is capped. No measured numbers
  were found in this session.
- Concurrency: the default of 2 concurrent tracks is conservative. No verified numbers exist for
  safe limits on YouTube or SoundCloud. The 429 detection in NullWave is the only evidence
  available, and it is reactive.
- Rate-limit risk: 16 connections to the same media host is likely to trigger 429 or 403 from
  the CDN. This is an inference from typical CDN behaviour, not measured. Test before enabling
  aria2c by default.

Speed plan (ordered):

1. Fix playlist enumeration to use the proxy (small change).
2. Route `HttpClient` users through one handler with the resolved proxy (medium change, no
   throughput change expected, correctness gain).
3. Measure one aria2c run against one yt-dlp run on the same 10 public tracks, recording wall
   time, 429 count, and failures. Use the result to decide whether aria2c stays opt-in and whether
   the duplicate `-x 16 -k 1M -s 16` should be removed.
4. Leave `MaxConcurrentDownloads` at 2 unless step 3 shows a clear gain with no 429s.

## Resume and retry

- NullWave does not manage `.part` files or HTTP `Range` requests itself (no matches in
  `DownloadService.cs`). Resume after a crash depends on yt-dlp's own partial-file handling.
  This should be tested: kill a download mid-way and check whether it resumes or restarts.
- `If-Range` is an HTTP/1.1 and later mechanism (RFC 9110, section 13.1.5, listed in the table of
  contents; the text was not read in full). It lets a client resume only if the stored validator
  still matches. This matters only if NullWave ever does its own ranged downloads.
- `Retry-After` (RFC 9110, section 10.2.3) can be a number of seconds or an HTTP date. No handling
  was found in the code searched. Adding it helps the GitHub API and metadata calls.
- Exponential backoff with jitter: NullWave's throttle already uses randomised delays
  (`Random.Shared`) and doubles the multiplier on 429 (capped at 8x). There is no exponential
  retry for `HttpClient` calls. The circuit breaker (threshold 3, 15 min open) is the only
  retry-like behaviour for the plugin and YouTube API calls.
- yt-dlp's `--retries`, `--fragment-retries`, and `--socket-timeout` could not be verified from the
  README in this session. NullWave passes none of them, so yt-dlp's own defaults apply.

## Diagnostics

Current state: no proxy diagnostics exist. `DiagnosticsRedactor` removes local paths and values
whose names contain `apikey`, `secret`, `token`, `password`, `credential` and similar.
`ApiKeyRedactionEnricher` removes long key-like strings and `key=value` query credentials.
The name rules are at `Helpers/Diagnostics/DiagnosticsRedactor.cs:172-194`, and the preferences dump is `RedactPreferencesJson` at `:94` (verified by reading).

Gaps to close:

- `YtDlpProxy` is not in the secret-name list. If a user writes `http://user:pass@host:8080`, the
  preferences dump would show it. This needs a test. If it leaks, add `proxy` to the name rules
  and strip `user:pass@` from any URL-shaped value.
- The diagnostics dump should include the proxy mode and source (not the credentials), and the
  result of the last Test connection.

## Security and leaks

- A proxy operator sees the hostname of every request, even when HTTPS is used, because the
  CONNECT request carries the host name. Traffic content is protected by TLS, but metadata such
  as which artists and tracks are requested is visible to the operator.
- DNS leaks: with a SOCKS5 proxy, the client may resolve the host name locally before connecting
  to the proxy, which leaks DNS queries to the local resolver. The variant that sends the host
  name to the proxy is usually named `socks5h` in curl (from memory; the curl manual was
  truncated and did not show this section). yt-dlp's behaviour for `socks5://` versus a remote
  resolve variant must be tested with a DNS capture before the UI promises "no DNS leak".
- Bypass list leak: if the bypass list is empty, yt-dlp and .NET both send everything through the
  proxy, including local AI servers (Ollama, LM Studio) on localhost. The default bypass list
  should include `localhost`, `127.0.0.1`, `::1`, and the LAN ranges.
- TLS interception: a corporate or school proxy can present its own certificate. .NET uses the
  Windows certificate store, so an intercepting root certificate installed there will be trusted.
  yt-dlp uses Python's certificate store, which may differ. The UI should say that an intercepting
  proxy can read traffic, and the test should report the certificate issuer.
- Credentials: the keystore (`KeyStoreService`) is the right place for proxy passwords. Preferences
  JSON is plain text on disk, which is the current state for the proxy field.
- Plugins: the `host.Http` handler does not set a proxy. A plugin that opens its own `HttpClient`
  is outside this design (see `PLUGIN-IMPLEMENTATION-GUIDE.md`). The privacy text already says that
  third-party plugins make their own calls.

## Comparison with other apps

Verified in this session:

- Chrome: the help page fetched (`support.google.com/chrome/answer/96815`) did not cover proxy
  settings. No comparison is given here. Gap.
- qBittorrent: the search results (third-party VPN guides, and a
  [qBittorrent issue on SOCKS5 with NordVPN](https://github.com/qbittorrent/qBittorrent/issues/11735))
  describe a SOCKS5 proxy setting with a separate "use proxy for hostname lookups" checkbox, and
  an option to disable connections not supported by the proxy. The official wiki was not read,
  so these option names are indicative only.

Not researched in this session (gaps):

- Firefox, JDownloader, Motrix, and the yt-dlp option behaviour beyond what is listed above.

## Open questions

1. Does yt-dlp `--proxy` with `socks5://` resolve hostnames remotely? Test with DNS capture.
2. Does .NET honour `ALL_PROXY`, lowercase `http_proxy`, and `NO_PROXY` on Linux? Read
   `HttpEnvironmentProxy.Unix.cs`.
3. Does the default `SocketsHttpHandler` read WinINet PAC and auto-detect settings on Windows?
4. What are the verified safe concurrency and connection limits for YouTube and SoundCloud
   through yt-dlp? No reliable source found in this session.
5. Is the 20-minute yt-dlp run timeout enough for long mixes, and does a stall leave a `.part`
   file that resumes?
6. Should `aria2c` keep the `-x 16 -k 1M -s 16` options, given yt-dlp already sets `-x16 -s16`?
7. Which safe connectivity URL should the Test button use? It must not be a host NullWave does
   not already contact, or it adds a new disclosure.
8. Does the preferences redactor leak `user:pass@` in `YtDlpProxy`? Needs a unit test.
9. Which SOCKS packages exist for .NET, and what are their licences?

## Sources

Read in this session (verified):

- [yt-dlp downloader/external.py (raw)](https://raw.githubusercontent.com/yt-dlp/yt-dlp/master/yt_dlp/downloader/external.py)
  - Aria2cFD passes `--all-proxy`; fixed `-x16 -j16 -s16 --min-split-size 1M`.
- [HttpClientHandler.Proxy (Microsoft Learn)](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpclienthandler.proxy)
  - Default `null`; falls back to Internet options; local bypass rules.
- [SocketsHttpHandler (Microsoft Learn)](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.socketshttphandler)
  - Property list: proxy, credentials, HTTP/2 and HTTP/3 multiple-connection flags, pooling.
- [aria2c manual](https://aria2.github.io/manual/en/html/aria2c.html)
  - Defaults for `-x`, `-s`, `-k`, `-m`, `--retry-wait`, `--timeout`, `--all-proxy`.

Seen in search results only (not read in full):

- [HttpClient.DefaultProxy (Microsoft Learn)](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpclient.defaultproxy)
- [HttpEnvironmentProxy.Unix.cs (source.dot.net)](https://source.dot.net/System.Net.Http/System/Net/Http/SocketsHttpHandler/HttpEnvironmentProxy.Unix.cs.html)
- [qBittorrent issue 11735](https://github.com/qbittorrent/qBittorrent/issues/11735)

Partly read, key sections missing:

- [yt-dlp README](https://github.com/yt-dlp/yt-dlp/blob/master/README.md): the Network Options and
  concurrency sections were not returned, so `--proxy`, `--socket-timeout`, `--retries`,
  `-N`, and `--limit-rate` are not verified here.
- [RFC 9110](https://www.rfc-editor.org/rfc/rfc9110): only the table of contents was read for
  sections 10.2.3, 13.1.5, 14.3, and 15.3.7.
- [curl manual](https://curl.se/docs/manpage.html): the `--proxy` scheme text was not returned.

Not usable:

- [Chrome proxy help](https://support.google.com/chrome/answer/96815): does not cover proxy settings.

Code read in this repository (paths relative to the NullWave root):

- `Helpers/YtDlpArgs.cs`, `Helpers/NetworkHosts.cs`, `Helpers/Resilience/CircuitBreaker.cs`,
  `Helpers/Diagnostics/DiagnosticsRedactor.cs`, `Helpers/Logging/ApiKeyRedactionEnricher.cs`
- `Services/Download/DownloadService.cs`, `Services/Metadata/YtDlpMetadataFetcher.cs`,
  `Services/Metadata/ThumbnailDownloader.cs`, `Services/Metadata/YouTubeMetadataFetcher.cs`,
  `Services/Plugins/PluginHttpHandler.cs`, `Services/Security/ConfigService.cs`
- `Models/Settings/Preferences.cs`, `Views/Settings/DownloadsTab.axaml`
- `PRIVACY.md`, `ROADMAP.md`
