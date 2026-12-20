# gPod nana 7

![The turquoise gPod nana 7 beside a set of earphones on a field pouch](Media/gPod-cover.png)

**A pocket music player for SPT 4.1.x** · **v1.0.1** · **EFT 0.16.9.5.40743**

Find a gPod, put it in your rig, and right-click it to play your own music. Take it into a raid and it keeps playing when you close your inventory. Leave it in your stash and you can still listen while you manage your gear or visit the hideout.

[Releases](https://github.com/norkxxx/gPod-nana-7/releases) · [Русская инструкция](gPod-README-RU.txt) · [Test results](Tests/Results)

> **Test status**  
> The same server DLL loaded on SPT 4.1.0 through 4.1.7. The loader accepts `>=4.1.0 <4.2.0`. Future 4.1 patches can still change game or server APIs. Live EFT playback, controls, rendering and HUD placement need an in-game check.

## Install

1. Close the game and server. Back up `SPT_Runtime/user/profiles`.
2. Use the install archive `gPod-nana-7-SPT-4.1.x-v1.0.1.zip`.
3. Extract the archive next to `EscapeFromTarkov.exe`. Merge the `BepInEx` and `SPT_Runtime` directories. When updating from 1.0.0, overwrite both mod DLLs in place. Keep your Music, Presets and BepInEx configuration. The item ID is unchanged.
4. Start the server once. Look for `[gPod] Music` and `[gPod] nana 7 registered` in the log.
5. Put your music and optional EQ files into the directories below. Start the client through the SPT launcher.

| Path relative to your SPT installation | Contents |
| --- | --- |
| `BepInEx/plugins/gPod/gPod.dll` | Player, controls, audio and model |
| `SPT_Runtime/user/mods/gPod/gPod.Server.dll` | Item, trader offers, flea market and loot |
| `BepInEx/plugins/gPod/Music/` | MP3, Ogg Vorbis and PCM WAV files |
| `BepInEx/plugins/gPod/Presets/` | Winamp EQF, Winamp.q1 and AIMP EQPresetsLibrary.ini |
| `BepInEx/config/nork.gpod.nana7.cfg` | Local playback, EQ and HUD settings |

The server creates both folders. The client can recreate them, checks them once a second in the background, and waits for file size and modification time to settle. Files usually appear within two seconds of a completed copy. Place them directly in each folder. Music and presets stay on your machine. The download includes no songs.

## Play a track

Right-click a gPod in your own inventory and select **УПРАВЛЕНИЕ · gPod**. The item has English and Russian descriptions. The player itself uses Russian controls.

| Control | Action |
| --- | --- |
| Треки | Browse the playlist and select a file |
| Играть / Пауза / Выкл. | Play, pause or stop |
| Громкость | Adjust the music level |
| Случайно / Повтор | Shuffle the library or repeat one track |
| EQ → Пресеты | Choose an EQ preset and adjust its bands |
| HUD | Preview and move the now-playing line |
| Round button below the screen | Go back or close the player |

Drag the timeline to seek. Shuffle remembers the previous track. Damaged files are skipped, and an entirely unreadable list stops after a single pass. Closing the inventory leaves playback running. Dropping the active unit, dying or ending the raid stops it.

During a raid, the only addition to the HUD is the current track and timeline above the stance and stamina panel. The caption shows artist, album and title. A missing tag falls back to the full filename. Pausing hides the line.

## Make it sound right

The EQ and limiter run on a dedicated gPod audio source. Footsteps, weapon sounds and ambient audio stay on their normal channels. The player temporarily suppresses the game's background music and restores the last state requested by the game when you pause or stop.

Four presets are included. Import a Winamp v1.1 `.eqf` file, a complete `Winamp.q1` library or an AIMP `EQPresetsLibrary.ini` file. AIMP typically stores it under `%APPDATA%\AIMP`, or in the portable player's `Profile` folder. Each valid INI section becomes one preset. The reader accepts 10, 18 and 20 sequential bands starting at `Band0`, including decimal commas. Use **PRE** to adjust preamp gain. Curves are interpreted by gPod's own filters, so the sound can differ from the original application.

## Get a gPod

![Front and back of the gPod nana 7 model](Assets/preview.png)

The 31 g player occupies one slot. Look for it in eligible loot pools that contain the ordinary TerraGroup Labs access keycard. It shares the card's selection weight in those pools. Map settings, the loot generator and other mods affect the actual frequency.

| Seller | Offer |
| --- | --- |
| Fence, LL1 | One working LCD, one powerbank and one broken GPhone |
| Peacekeeper, LL1 | One PC CPU, one gas analyzer and one electric motor |
| Flea market | Generated offers worth ₽400,000–500,000, in RUB, USD or EUR |

Nine traders buy the player for the equivalent of ₽40,000–70,000. Peacekeeper pays in dollars and Skier pays in euros. Sell gPods to Skier separately from items priced in roubles.

## Troubleshooting

- **No item or no context action** — Verify both DLL paths above. Check the server log and `BepInEx/LogOutput.log` for `gPod`. In a raid you must carry the active item yourself.
- **No tracks** — Check for subfolders, an unfinished copy, a zero-byte file or an unsupported codec. Try a short PCM WAV file.
- **Original phone model visible** — Check the client log, `nana7.mesh`, `icon.png` and `face.png`. The plugin replaces the visible mesh on a game-provided base object and reuses its collider.
- **Removing the mod** — Remove all gPods from your profile and active offers first. Close the client and server, save your tracks and presets elsewhere, then remove the two gPod directories.

## Build and verification

Use .NET 10 SDK and an SPT 4.1.x installation. From PowerShell in this repository run

```powershell
.\Build.ps1 -SPT 'D:\Games\SPT'
```

The script verifies the SHA-256 of the public [4.1.0 reference assembly](https://github.com/SP-Tushonka/modules/tree/4.1.0/project/Shared/Hollowed), builds both projects and writes `release/`. Keep the reference assembly out of your game directory. The supplied Blender file, GLB and generator live in `Art/`. The runtime mesh contains 14,861 vertices and 16,476 triangles.

The server references the 4.1.0 SDK because SPT also checks the Core assembly version. Run `dotnet run --project Tests/Compatibility -c Release` to check the build baseline and allowed patch versions.

Run `dotnet run --project Tests/Tracks.csproj -c Release` with FFmpeg on PATH. The console tests use real files, the production EQ processor and stand-ins for Unity playback and EFT's background music. Optional external preset fixtures and server test details are listed in [Tests/README.md](Tests/README.md).

The build uses BepInEx 5.4.23.2, Harmony, Unity 2022.3.43 reference modules and TagLibSharp 2.3.0. See [ThirdParty](ThirdParty/NOTICE.txt) for the library license and corresponding source. This is an independent single-player mod.
