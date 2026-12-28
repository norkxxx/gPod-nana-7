# Verification notes

## Client hotfix for 1.0.1

The version string is unchanged. Check the client SHA-256 at the top of [the verification record](Results/Compatibility-1.0.1.txt) or look for `EFT MusicVolume sync | Direct output` in the startup log. The older checks below the hotfix section refer to the initial 1.0.1 package.

To reproduce the host-loss tests, run the audio suite below. The tests remove the host during playback, during pause and between sessions. They also remove individual audio and EQ components. Check that the selected track, position and gain survive, that repeated failures stop without skipping, and that a manual retry works.

## Version 1.0.1

Run `dotnet run --project Tests/Compatibility -c Release` with .NET 10. The test reads the mod metadata from the built server assembly, calls SPT's version matcher and checks the referenced Core version. A match for a synthetic patch such as 4.1.99999999 only tests the loader rule.

[Compatibility-1.0.1.txt](Results/Compatibility-1.0.1.txt) records startup checks, API reference checks, the version range test and the audio test count. The first two Linux hosts were built from the corresponding server source tags. The remaining six were extracted from published SPT packages. The game itself was not launched.

## Audio and playback

Run `dotnet run --project Tests/Tracks.csproj -c Release` with .NET 10 and FFmpeg. A temporary folder is created and removed by the test. The tests never access a live profile.

The optional argument following `--` is a fixture directory. For the extended run, put the original [Winamp.q1 and classical EQF](https://github.com/schollz/Winamp-Original-Presets/tree/master/resources) in it as `Winamp.q1` and `classical.eqf`. The run also checked INI sections from the AIMP forum [18-band example](https://aimp.ru/forum/index.php?topic=36687.0) and [20-band example](https://aimp.ru/forum/index.php?topic=36687.120). External preset files are omitted from the distribution.

## Historical results for 1.0.0

- [Audio.txt](Results/Audio.txt) records the extended run. The file watcher, EQ, metadata reader and playlist are real production classes. FakeEngine.cs supplies playback and menu test doubles. These tests do not start EFT.
- [ClientReferences.txt](Results/ClientReferences.txt) records static assembly member resolution and target lookups in the matching SPT client reference. Runtime Harmony patching and Unity's UI event order remain unverified.
- [SPT-4.1.6.txt](Results/SPT-4.1.6.txt) records three starts of the official Linux server with the release server DLL, an isolated diagnostic module and fresh disposable profiles. It covers first start, restart with media present and a file blocking the Music directory. The mixed Skier basket is rejected intentionally. Loose loot was inspected on Factory Night only. A matching weight does not establish an observed drop rate.

## In-game checks still needed

1. Switch EFT between Russian and English. Check the context action, preset names, labels, warnings and the curved home button text. Close the player from a subpage. Verify that menu and raid offsets remain separate after restarting. Check the lower left above the build string in Character, traders, hideout and main menu. A track should be visible during playback and hidden on pause.
2. Open a stopped player in the stash. Check the 1×1 icon, the controls below the title and both times. Open HUD, move the preview and return with Готово. Check that the inventory stays visible and that closing the player restores normal clicks.
3. Inspect the gPod, a broken GPhone and a second gPod in sequence. Check that the model swap stays local to the item.
4. Start a track in the stash. Open the hideout, return to Character, pause and stop. Repeat with menu music already off. Move the gPod slider, pause, and verify Music Volume in EFT. Change it in EFT and reopen the gPod. Confirm the value after a restart. Check that the menu theme comes back on pause at the new level and UI clicks still play throughout. Confirm `EFT MusicVolume sync | bus=direct` during playback. Scroll over the volume bar and verify a single step changes 50% to 50.1%. Close the player and scroll in the same position in the inventory and in a raid. The gPod level should stay fixed.
5. Enter a raid with the active gPod. Confirm the context action, mouse capture, volume, seek position, EQ and the small HUD at your chosen resolution.
6. Copy a track during playback. Drop the active player while carrying a second one. Confirm that there is no automatic restart on pickup or in the next raid.
7. Confirm the displayed currency and actual payout on the trader screen with your mod list.
