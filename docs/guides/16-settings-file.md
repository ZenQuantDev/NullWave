# Guide 16: Settings as a file

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans, task by task. Read [the shared rules](README.md) first.

**Goal:** Save the settings to a file and load them on another PC, without anything personal and without anything that switches on the network.

**Visible:** for everyone, Settings > Maintenance.

**Files:** Create `Services/System/SettingsFile.cs`; Modify `ViewModels/Settings/SettingsViewModel.SettingsFile.cs` (new, like `SettingsViewModel.Looks.cs`), `Views/Settings/MaintenanceTab.axaml` (a row in "Data & folders", not in the red box), both `Locales`; Test `tests/NullWave.Tests/SettingsFileTests.cs`

**Interfaces, produced:**
- `const string Extension = ".nwsettings"`, `const long MaxFileBytes = 256 * 1024`
- `static string Write(Preferences prefs)`: JSON with `"NullWaveSettings": 1` and the allowed settings
- `static IReadOnlyDictionary<string, object?>? Read(string json)`: valid values only; null when it is not such a file or is from a newer version
- `static int Apply(IReadOnlyDictionary<string, object?> values, Preferences into)`: how many settings really changed; skips a painting that is locked on this PC
- `static IReadOnlyDictionary<string, object?> Take(Preferences prefs)`: the allowed settings as they are now, for Undo
- `static readonly IReadOnlyDictionary<string, object?> Allowed`: setting → `null` (yes or no), `(double Min, double Max)`, or `string[]` of valid values
- `static readonly IReadOnlySet<string> LeftOut`: all others

**Rule for `Allowed`:** look, sound, playback, queue, sidebar and which toasts show. **`LeftOut`:** whatever names a place, person, device or song; switches on the network, plugins, recording or sharing; writes to music files; or is a marker of the app. So also `ListeningStreakEnabled`, `SongHistoryEnabled`, `EnableTrackSharing`, `ScrobbleToLastFm`, `YtDlpBrowserCookies`, `PluginConfigs`, `TagWriteMode`, `UpdateSchedule`, `ForceAllFeatures`, `RecentWallpapers`, `PinnedItems`, `SidebarItemOrder`, `SavedSearches`. A wallpaper style `Custom` is left out of the file, because the picture is not in it; writing `None` would switch off the picture of the person who loads the file.

**Ranges:** crossfade 1 to 12 s, fade on pause 100 to 2000 ms (`AudioTab.axaml`), equalizer bands -12 to 12 dB and preamp -12 to 8 dB (the sliders), volume levelling -6 to 6 dB, opacity 0 to 100; lists of choices from the options in `SettingsViewModel` and `LookFile.Parse`. A number outside its range is limited, a wrong word or type is skipped.

- [ ] **Failing tests**

| Test | Checks |
|---|---|
| `Every_setting_is_decided` | every public property of `Preferences` is in exactly one of the two lists |
| `Allowed_settings_survive_a_round_trip` | theme, crossfade, custom equalizer with 10 bands |
| `Nothing_personal_is_in_the_file` | every left-out text, path and list filled with `SECRET`: the word is not in the file |
| `A_file_from_someone_else_changes_only_allowed_settings` | cookies, a folder, `PluginConfigs`, sharing in the file: unchanged |
| `Values_out_of_range_are_limited_and_wrong_ones_skipped` | crossfade 999 → 12; `NaN`; theme "Pink"; text where a number belongs |
| `Another_file_is_refused` | `{}`, a `.nwlook`, broken JSON, version 2: null |

- [ ] **Implement.** Export with a save dialog as in `SettingsViewModel.Looks.cs`. Import: read, ask with the number of settings that change, save today's settings as `backups/settings-before-import-<UtcTime.FileStamp()>.nwsettings`, `PreferencesService.Update`, `OnPropertyChanged(string.Empty)`, toast with Undo (puts back a copy from memory, because the file does not hold the own picture).

| Key | English | Russian |
|---|---|---|
| `Settings_File_Title` | Settings as a file | Настройки в файле |
| `Settings_File_Desc` | Look, sound, playback and sidebar, for another PC or a friend. No keys, folders, devices or songs. | Вид, звук, воспроизведение и боковая панель: для другого ПК или друга. Без ключей, папок, устройств и песен. |
| `Settings_File_Export` / `Settings_File_Import` | Save to a file… / Load from a file… | Сохранить в файл… / Загрузить из файла… |
| `Settings_File_Ask` | Settings that will change: {0}. Your current ones are saved first. | Изменится настроек: {0}. Текущие сначала будут сохранены. |
| `Settings_File_Done` | Settings loaded. Restart NullWave to see all of them. | Настройки загружены. Перезапустите NullWave, чтобы применились все. |
| `Settings_File_Same` / `Settings_File_Wrong` | Nothing to change. / This is not a NullWave settings file. | Менять нечего. / Это не файл настроек NullWave. |

This is stricter than FUTURE-DESIGN 14, which would take folders that exist here. Reason: a shared file must not move downloads.
