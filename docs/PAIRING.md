# Pairing: plan and ideas (23-Dec-2026)

The main topic of the 0.7.x releases, for everyone who uses NullWave: your own devices **and** friends. Work happens on `dev/v0.7.1`.
Owner, 23-Dec-2026: all steps below should be built; each part ships when it is ready, in 0.7.1, 0.7.2 or 0.7.3. The owner's own ideas about sync are still to come.
**Owner, 01-Jan-2027:** pairing stays hidden in 0.7.1; the release does not wait for it.
Unfinished parts stay behind `DevMode.ShowV07Features`.

Older research: [PLANS.md](PLANS.md) ("P2P research", "Paired devices: access levels and Tailscale"). Listen Together and shared playlists: [FUTURE-DESIGN.md](FUTURE-DESIGN.md) section 15.
Decisions D5 and D15: [PROJECT.md](PROJECT.md).

## Where we are

Works: a one-time invite (QR or text, 5 minutes), the same 6-digit code on both screens, Allow or Deny, TLS 1.3 with the other side's key pinned, Remove. It is in Profile > Sharing.
Tested 23-Dec-2026 between a PC and Windows Sandbox: same code on both, Deny, used invite refused. Tailscale between two PCs is ticked in TESTING.md.

**State, 24-Dec-2026:** steps 1, 2, 4 and 5a are built on `dev/v0.7.1`, hidden behind `DevMode.ShowV07Features` (see "State of steps 4 and 5a"). Step 3 is not started.

What was missing on 23-Dec-2026, before these steps:

| Gap | Where |
|---|---|
| The other device's address is not saved, so there is no reconnect | `PairedDevice` (name, key hash, date, access) |
| Listening is off at every start, so nobody can be reached later | `DevicesViewModel.IsPairingAllowed` |
| Another protocol version is refused outright. A friend on 0.7.1 and one on 0.7.2 could not talk | `PeerProtocol.ReadAsync` |
| A connection ends after 8 messages or 15 seconds; a message is at most 64 KB | `PeerNode`, `PeerProtocol` |
| Remote commands have no buttons on the sending side | `RemoteControl` (not wired) |
| Tailscale devices can be read but are not offered | `Tailscale.ParsePeers` (not wired) |
| After a used invite the guest reads "did not answer. Check the network", which is misleading | `DevicesViewModel.Explain` |
| Songs have no key that is the same on two devices (`ContentHash` and `Fingerprint` exist but are never filled) | `TrackKey` |

## Steps

Each step is useful alone and can be released alone. S, M, L = small, medium, large.

| # | Step | Size | Needs |
|---|---|---|---|
| 1 | **Stay connected.** Save addresses, reconnect, show online or offline, "keep reachable" switch (off by default). Both sides say what they can do, so different versions work together. Design below | M | - |
| 2 | **Mine or a friend's.** Asked when pairing; sets the permissions below | S | 1 |
| 3 | **Find devices** on the network and in Tailscale, then compare the code. The invite stays for everything else | M | 1 |
| 4 | **Remote.** Now playing, play, pause, next, previous, volume, queue | M | 1, 2 |
| 5a | **Send a list** (own devices and friends): names, links, song details and small covers (see "What a list contains"). The receiver sees what they have and what is missing, and imports by hand | S | 1, 2 |
| 5b | **Send music files** (own devices only). The receiver accepts and gets only what is missing | M | 5a |
| 6 | **Continue on this device.** Same song, same second, same queue | S | 4, 5b |
| 7 | **Compare libraries.** What each side lacks; copy with one click (own devices) | M | 5b |
| 8 | **Sync** favorites, playlists, play counts. Needs a database change (change stamps and deletions). Preview and backup before the first run. **Built 26-Dec-2026 for 0.7.2, hidden** ([guide 14](guides/14-library-sync.md)); music files not included | L | 7 |
| 9 | **Listen together.** Same song at the same time, guests add songs | L | 4, 5a |

D15 said "library sync over the internet first". Changed 23-Dec-2026: sync is step 8, on parts that are tested by then.

### Permissions

| | My device | Friend |
|---|---|---|
| Profile card | yes | yes |
| See what is playing | yes | off, can be turned on |
| Remote control | yes | off; "ask every time" can be turned on |
| Send a list (details, links, small covers; no music) | yes | yes, the receiver accepts each one |
| Send music files | yes | never (owner, 23-Dec-2026) |
| Compare and sync the library | yes | never |

As built (24-Dec-2026): seeing what plays has no switch of its own. It comes with "Ask me every time" or "Full control" under "What this device may do", and an own device always sees it. Marking a device as yours sets "Full control". The volume needs "Full control".

### What a list contains

Owner, 23-Dec-2026: send all the information, not only names.

- Per song: title, artist, album, track number, length, year, genre and tags, web link, and the MusicBrainz id or fingerprint when known (finds the same song under another name).
- Per playlist: name, description, order, cover.
- Covers as small pictures (proposal: 256 px, about 15 KB each), after the text and only for songs the receiver does not have. A message is at most 64 KB today, so covers need sending in parts (part of the lasting connection, step 1).
- The sender's own notes and favorite marks (owner, 23-Dec-2026). They are shown as the sender's and never change the receiver's own notes or favorites.
- Never: file paths, play counts, ratings, listening times, API keys. The sender sees everything that will be sent, notes too, before it goes out.
- Everything received is untrusted: length limits on texts, links only through `UrlGuard`, pictures are decoded and saved again, never stored as they came.
- The M3U file stays for sharing without a connection; it carries less (name, artist, length, link).

### Rules for every step

- Off by default. No account, no NullWave server. The pinned key decides trust, never a name or an address.
- Friends never get music files. The code that sends files refuses every device that is not marked as "mine", whatever the other side asks for.
- The receiver accepts before a file is written. File names are cleaned, files go into one folder, size limit, checksum, only audio types.
- Nothing is deleted on another device without a preview. A backup comes first.
- Being visible on the network shows a name to everyone there: only while the Sharing page is open, or with "keep reachable" on.
- `PRIVACY.md` and the text on the Sharing page change **in the same commit** as the feature ("No files are transferred" is true today and stops being true with step 5b).
- Every message type gets a test for a stranger, a friend and an own device.

### Friends who are not on the same network

Owner, 23-Dec-2026: **Tailscale is enough for the first version**; more can come later.

What Tailscale's documentation says (read 23-Dec-2026, not tried with two accounts):

- A friend can stay in their own Tailscale network. You share **one machine** with them by a link; free on every plan. They see only that machine.
- **A shared machine can answer but cannot start a connection**, unless both sides share ("mutually share").
  So the friend must be the one who joins and reconnects. NullWave must use that one open connection in both directions and must not depend on calling back.
- The shared machine can have **another address** in the friend's network. Save several addresses, and trust the pinned key, not the address.
- The other way is to invite the friend into your own network (6 users on the free plan). Then both can connect, but they may see your other devices.

NullWave should explain this in three steps on the Sharing page, with a link.

- **Without any connection:** a playlist as a file through any chat. The app can already write one without paths from this PC (`M3uWriter`, option `Share`) and import it. Step 5a sends more than this file can hold, but uses the same import window.
- **Later, to be researched:** iroh (connects two PCs directly, falls back to a relay). 1.0 is out (June 2026) with Python, Node.js, Swift and Kotlin; for .NET only a C library that has to be built by hand (checked 23-Dec-2026). A relay sees addresses, not content, and somebody has to run it.
- SIPSorcery stays excluded (D5).

## Design of steps 1 and 2 (approved by the owner, 23-Dec-2026)

**State, 23-Dec-2026:** built on `dev/v0.7.1`, hidden behind `DevMode.ShowV07Features` (`Services/P2P/PeerLink.cs`, `PeerNode.Links.cs`, `DevicesViewModel`).
Tried between the Windows PC (0.7.1) and the Fedora laptop (0.7.0) over Wi-Fi: same code, paired, found again after a restart without an invite, no lasting connection because 0.7.0 cannot.
Tried later that day with 0.7.1 on four systems at once (this Windows PC, the Fedora laptop, Ubuntu 26.04 and Arch in Hyper-V), every pair of them: same code on both sides each time, online within a second of Allow, up to three connections per device.
Restart: found again after 1.4 s without an invite. App frozen for 100 s (stands in for sleep): offline on the other side after 75 s, online again 5 s after it went on. Removed: the other side says so at once, and pairing again works. A host clock 4 hours fast did no harm.
Not tried yet: Tailscale, real sleep, a change of network, the Windows firewall question and Windows as host, Deny, a used invite between two machines, "Keep reachable" off, "My device" and the access levels, hours online.
Improved after that: "Last seen" shows the last sign of life, not the end of the connection; the row shows the short key (full key in the tooltip); the log names the device by the first 8 characters of its key.
Left as it is (harmless): one needless attempt right after a guest pairs; devices behind another PC save that PC's address. A clock set back while an invite is open keeps the invite valid for longer (FEDORA-BUGS 19): a timer
that ignores the clock would not count sleep on Linux, so it is no clear gain.

**Goal.** Two paired devices find each other again without a new invite, show who is online, and keep one connection open that later steps (remote, lists) use.
**Not in it:** sending anything new. After this step you see "Online" and can mark a device as yours or a friend's.

### Ways to build it

| | How | Good | Bad |
|---|---|---|---|
| **A (recommended)** | One lasting connection per device, used in both directions | Works when only one side can connect (Tailscale sharing); "now playing" arrives at once | A little more code: numbered messages, a sign of life, reconnect |
| B | A short connection for each request, as today | Least new code | Both sides must be reachable; no live updates |
| C | A ready-made server library (SignalR) | Reconnect is built in | New large dependency; our pinned keys would have to be fitted into it |

### How A works

1. **The version number stays 2.** 0.7.0 refuses every other number, but ignores fields it does not know (test `A_message_with_fields_from_a_later_version_is_still_read`).
   So new versions add `Can`, a list such as `link`, `remote`, `list`. Each side only uses what the other one names. No `Can` means 0.7.0: pairing and profile card only.
   The texts that go into the 6-digit code do not change either.
2. **Saved per device** (preferences file, no database change): up to 4 addresses with port, last seen, "mine" or "friend". Entries from 0.7.0 have none of it: they count as friend until changed, and join again with one new invite.
3. **Connecting.** At start, after a network change and when the Sharing page opens, only with "Keep reachable" on. Tries the saved addresses, then waits 5 s, 15 s, 1 min, 5 min. An address proves nothing: the pinned key is checked every time.
   If both connect at once, the connection opened by the device with the smaller key hash stays.
4. **The connection.** Each message has a number, each answer names it, so both sides can ask at the same time. A sign of life every 30 s; after 75 s of silence it counts as offline.
   Limits instead of today's "8 messages": 64 KB per message, a cap per second, one connection per device. Strangers keep the present strict limits.
5. **Remove** closes the connection at once. The other side sees "no longer paired", not "offline".

### What you see

- Sharing page: switch **Keep reachable** ("Paired devices can find this PC while NullWave runs. Off: only while this page allows pairing.").
- Each device: a dot with "Online" or "Last seen 2 hours ago", and **My device / A friend's**.
- When pairing, each side chooses "My device" or "A friend's" for the other one. "A friend's" is preselected, because it allows less.
- A used invite says so, instead of "did not answer".

### Order of work (each part with tests, hidden behind `DevMode.ShowV07Features` until all are done)

1. Saved data, `Can`, mine or friend. 2. The lasting connection. 3. Finding each other again. 4. Page, Russian texts, `PRIVACY.md` (port open while "Keep reachable" is on, online state visible to paired devices).

**Tests:** old version on either side, both connect at once, cable pulled, PC asleep, address changed, removed while connected, flood of messages, stranger, one-way reachability (Windows firewall closed on one side).

## State of steps 4 and 5a (24-Dec-2026)

Code: `Services/P2P/SharedList.cs`, `PeerNode.Features.cs`, `ViewModels/Shell/MainViewModel.Sharing.cs`, `Views/Dialogs/SendListDialog`, `RemoteWindow`.

**Send a list.** Right-click songs or a playlist > "Send the list to ...". A window shows every line that will be sent; covers are ticked, notes and favorites are not. The other side gets an offer ("Look" or "No, thanks").
Nothing is fetched before "Look". Then the M3U import window opens and shows what is here and what is missing. Missing songs with a public web link can be added as links; nothing is downloaded. Small covers follow for the added songs.
Limits: 2000 songs, 4 MB packed, one unanswered offer per device, an offer lives 30 minutes, covers 256 px and at most 40 KB, decoded and saved again.
Not sent yet: the playlist's own cover, and the fingerprint.

**Remote.** Button "Remote" on a device that is online: song, time, previous, play or pause, next, the next five songs, and volume with "Full control". It asks every 2 seconds and only while the window is open.

Tried between two copies on one PC (loopback): pair, send, look, import with a cover, refuse with "Read only", ask and allow, full control, volume.
Not tried: two real machines, Tailscale, Linux, 0.7.0 on the other side, a cut connection in the middle of a list, a very long list in the app.

## Recommended order for the first release

1. Step 1 (stay connected). Everything else stands on it, and it is the only step that is hard to change later.
2. Step 2 (mine or a friend's), together with step 1: the permission is then in the saved data from the start.
3. Step 5a (send a list). Small, useful for friends at once, no copyright question, most of the code exists.
4. Step 4 (remote).

These four make a good first pairing release. 5b, 6 and 7 follow for own devices; sync (8) waits for the owner's ideas.

Ideas that fit "friends get lists only": mixtape, our mix, chain playlist, song of the day (all send names and links). Party ideas and listen together need the song on both sides; who lacks it, skips it.

## More ideas

Nothing here is decided. Sorted by how well it fits, best first in each group. "After" = the step it needs.

### Useful

| Idea | After |
|---|---|
| **Rescue:** a song file is missing or damaged here, but fine on the other device: "Get it back" | 7 |
| **Better copy:** the other device has the song in higher quality, or with cover, lyrics or tags: offer it | 7 |
| **Borrow the strong PC:** the laptop uses the desktop's local AI, converts songs or scans loudness there | 1 |
| **Backup buddy:** the encrypted backup is also kept on the other device | 5b |
| **Second screen:** the other device shows big lyrics, cover or a scene | 4 |
| **Fetch once:** covers, lyrics and artist photos come from the other device before the internet | 7 |
| **Sync by USB stick:** an encrypted file instead of a network | 8 |
| **Guest pass:** a QR code, valid 2 hours, may only add songs to the queue. From a phone browser, no app | 4 |
| **Alarm in the other room:** wake up with music on another device; sleep timer for all devices | 4 |

### With friends

| Idea | After |
|---|---|
| **Mixtape:** songs in a fixed order with a cover and a note for each one, signed by you. The next song shows only when it starts | 5a |
| **Our mix:** a playlist both will like, worked out from the two profile cards. No library is sent | 2 |
| **Time capsule:** a song or mixtape that opens on a chosen day. (Honest limit: a clever friend can open it early) | 5a |
| **Chain playlist:** it goes from friend to friend, each adds one song and sees only the last one. At the end everyone sees it all | 5a |
| **Song of the day:** send one song a day to each other; a shared streak grows | 5a |
| **Listening now:** see what a friend plays and join in; a small wave or heart flies over their player | 4 |
| **Bridge:** a playlist that walks from your taste to theirs in ten songs | 2 |
| **Secret Santa mixtape** in December: everyone gets one friend to make a mixtape for | 5a |
| **Pairing badges:** first device, first friend, ten mixtapes | 1 |

### Party

| Idea | After |
|---|---|
| **Vote queue:** guests vote, the most wanted song comes next; the host can always overrule | 9 |
| **Guess the song:** NullWave plays a few seconds from your own library, everyone answers on their device | 9 |
| **Song duel:** two songs, the group votes, the winner stays | 9 |
| **Karaoke for two:** lyric lines alternate between the devices | 9 |
| **Silent disco:** everyone hears the same song on their own headphones, or picks one of two DJs | 9 |

### Crazy

| Idea | Catch |
|---|---|
| **House sound:** all PCs at home play in time | Different sound cards drift; needs constant correction. LibVLC may be too coarse |
| **Two laptops as a stereo pair:** one plays left, one right | Needs about 1 ms accuracy, much harder than the above |
| **My radio station:** friends tune in to your queue, you talk between songs | Sends sound to others: copyright, and only for invited friends |
| **Pair by sound:** one PC plays a short chirp, the other hears it | Needs a microphone; the 6-digit code must stay |
| **The music follows you:** it moves to the PC you use last | Needs a rule against jumping around |
| **Family tree of a song:** who gave whom which song, over all friends | Tells others who your friends are: only with everyone's consent |
| **Two libraries, one brain:** the local AI makes a playlist from both libraries and explains why | Own devices only |

**Best value for the work:** rescue, better copy, guest pass, mixtape, our mix, chain playlist.

## Testing

1. Unit tests, and two copies on one PC with separate `--home` folders.
2. PC and Windows Sandbox: `tools/sandbox/Test-Sandbox.ps1` (own address, clean each time). Only "PC joins the Sandbox" was tried.
3. Ubuntu (GNOME) and Arch (KDE) in Hyper-V on the PC. No Fedora there: the laptop has it (owner, 23-Dec-2026). Not for judging sound.
4. The Fedora laptop: real Wi-Fi, Tailscale, firewall, media keys.

Always also: an older NullWave on the other side, the connection cut in the middle, a full disk, Deny, a removed device.

## Sync: owner's rules (24-Dec-2026, for step 8)

1. **The user chooses what is synced** (favorites, playlists, play counts, music files, settings), and whether it runs by itself or only with a button.
2. **All devices are equal.** There is no main machine.
3. **The same playlist was changed on both sides:** ask. If nobody answers, the newer change wins.
4. **A song was deleted on one side:** always ask before it is deleted on the other side. (Proposal: without an answer nothing is deleted.)
5. The rules of the plan stay: preview and backup before the first run, own devices only.

Settled on 26-Dec-2026 (owner): "no answer" is 7 days, the version that lost is kept for 30 days, and with clocks more than 2 minutes apart nothing is decided by time. A deletion is never decided by time. All rules: [guide 14](guides/14-library-sync.md).

Friends of the owner are interested in pairing, but none of them has or knows Tailscale. So the steps on the Sharing page must be simple, and lists must also work as a file through any chat.

## Open questions for the owner

None at the moment. Owner, 24-Dec-2026: rescue, guest pass, mixtape, our mix and chain playlist are all wanted, after the steps they need.

Answered 23-Dec-2026: friends get only lists to import by hand, with all song details, links and small covers; Tailscale is enough at first; Hyper-V yes.
