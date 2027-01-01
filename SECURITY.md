# Security policy

## How your data is protected

- **API keys** are encrypted with the key store of your system: DPAPI on Windows, the Secret Service (keyring) on Linux. Without
  one they are kept in memory only.
- **Encrypted backups** use AES-256-GCM; the key comes from your password with PBKDF2-SHA256 and 600,000 rounds. A lost password
  cannot be recovered.
- **Between your own devices** everything goes over TLS 1.3, and each device checks the key of the other one that it saved when they were paired.
- **The plugin store** is signed (Ed25519), and every plugin is checked against its SHA-256 before it is unpacked.
- **Not encrypted:** the library, the song history, the settings and the logs (keys are removed from logs). They are protected by your user
  account; on Linux only you can open the folder. Use the disk encryption of your system (BitLocker, LUKS) if others can reach your disk.
- **Updates** come from GitHub over HTTPS. They are not code-signed.
- A few radio stations only offer plain HTTP; others on the network can see that you listen to them.

## Plugins

The app loads its bundled provider plugins from the application directory
and the user's from the `<data directory>/plugins/` folder. A user-installed plugin cannot use a bundled plugin's
ID, and `host` API keys it asks for are its own: it cannot get another plugin's key or the pairing key that way.
That is not a sandbox: in-process code runs as you and can read what you can. Plugins installed from the store are different: on Windows they run in a separate confined process (AppContainer and Job Object, no network of their own, no access to your keys or library; where Windows offers no AppContainer, only the Job Object is left, which limits memory and processes but not what the plugin can read). On Linux they are separate processes without that confinement. Bundled plugins and approved folder plugins still run in-process.

Plugins are loaded in separate collectible `AssemblyLoadContext` instances, but this is
**not a security sandbox**. Plugin code runs in-process and can use the same OS identity and
process privileges as NullWave.

Consent and tamper detection: a plugin in `<data directory>/plugins/` is not loaded until you
approve it. NullWave shows its author, version and declared permissions (network, API keys,
running programs, library access) before any of its code runs, both for **Settings →
Integrations → Install from folder…** and for a folder copied in by hand. The approval stores a
SHA-256 fingerprint of every file in the plugin folder; if any file changes or a DLL is added,
the plugin is not loaded and you are asked again. Bundled plugins ship with the app and need no
approval. For plugins installed from a folder or zip nothing vouches for who wrote them (only plugins from the store are
signed, by the NullWave maintainer), so the prompt tells you what a plugin *declares*, not who it really comes from. The host
checks declared permissions for host-mediated API-key access, but those checks cannot
constrain arbitrary code running in-process. Initialization timeouts request cancellation but cannot forcibly
stop a plugin that ignores its cancellation token.

Only install plugins from sources you trust. Do not treat `AssemblyLoadContext` isolation or
manifest permission declarations as protection against a malicious plugin.

### Reporting Security Issues

If you discover a security vulnerability in NullWave:

1. **Do not** open a public GitHub issue
2. Use [GitHub's private vulnerability reporting](https://github.com/ZenQuantDev/NullWave/security/advisories/new), if it is enabled for this repository
3. Include: affected version, description of the vulnerability, steps to reproduce
4. Reports will be reviewed on a best-effort basis; no response-time guarantee is made
5. You will be credited in our security advisories (unless you request anonymity)

The private reporting form is controlled in the repository's GitHub security settings. If it
is unavailable, open an issue asking for a private reporting channel without posting
vulnerability details or exploit steps publicly.