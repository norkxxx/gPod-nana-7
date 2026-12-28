# gPod nana 7

![The turquoise gPod nana 7 beside a set of earphones on a field pouch](Media/gPod-cover.png)

**A pocket music player for SPT 4.1.x** · **v1.0.1** · **EFT 0.16.9.5.40743**

Find a gPod, put it in your rig, and right-click it to play your own music. Take it into a raid and it keeps playing when you close your inventory. Leave it in your stash and you can still listen while you manage your gear or visit the hideout.

[Releases](https://github.com/norkxxx/gPod-nana-7/releases) · [Русская инструкция](gPod-README-RU.txt) · [Test results](Tests/Results)

> **Test status**  
> The same server DLL loaded on SPT 4.1.0 through 4.1.7. The loader accepts `>=4.1.0 <4.2.0`. Future 4.1 patches can still change game or server APIs. Live EFT playback, controls, rendering and HUD placement need an in-game check.

## Install

**Updating 1.0.1 with the 4K RU/EN textures, including MusicSync?** Close EFT. Extract the Direct patch next to `EscapeFromTarkov.exe` and replace `BepInEx/plugins/gPod/gPod.dll`. Keep the existing PNG files. Check for `EFT MusicVolume sync | Direct output` in `BepInEx/LogOutput.log`. The item ID and version stay the same.

**New installation or any older build**

1. Close the game and server. Back up `SPT_Runtime/user/profiles`.
2. Use the full SPT 4.1.x install archive containing both mod DLLs.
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

Right-click a gPod in your own inventory and select **MANAGE · gPod** or **УПРАВЛЕНИЕ · gPod**. The player follows the EFT interface language. Russian uses Russian controls. English and other languages use English controls. Your file names, tags and imported preset names stay as written.

![Player and HUD settings shown in Russian and English](Media/gPod-RU-EN.png)

*Interface preview using the client textures and simulated playback.*

| English | Русский | Action |
| --- | --- | --- |
| Tracks | Треки | Browse the playlist and select a file |
| Play / Pause / Stop | Играть / Пауза / Выкл. | Control playback |
| EFT Music Volume | Громкость музыки EFT | Change the same music setting as the EFT audio menu |
| Shuffle / Repeat | Случайно / Повтор | Shuffle the library or repeat one track |
| EQ → Presets | EQ → Пресеты | Choose an EQ preset and adjust its bands |
| HUD → In raid / Out of raid | HUD → В рейде / Вне рейда | Move each display independently |
| Back | Назад | Return to the previous screen |
| Close | Закрыть | Press the round button to close the player from any screen |

Drag the timeline to seek. Shuffle remembers the previous track. A playback error stops on the selected file. Press **Играть** to retry or choose another track. At the end of a song, playback advances normally unless repeat is enabled. Closing the inventory leaves playback running. Dropping the active unit, dying or ending the raid stops it.

Long titles scroll. MP3 tracks can show embedded JPEG or PNG cover art up to 2048 × 2048 pixels and 4 MiB. If Unity removes the audio source, the player tries to resume from the last known position with the same volume, EQ and pause state.

During a raid the current track and timeline appear above the stance and stamina panel. Outside a raid they appear above the SPT version in the lower left. Open **HUD**, choose the view and drag the sliders. **Reset position** affects only the selected view. The display is informational and does not intercept clicks. The caption shows artist, album and title. A missing tag falls back to the full filename. Pausing hides the line.

## Make it sound right

The EQ and limiter run on a dedicated gPod audio source. Footsteps, weapon sounds and ambient audio stay on their normal channels.

### Music volume and direct output

Drag the volume slider for large changes. For fine control, hover over the slider on the open player and use the mouse wheel. Each step changes the level by 0.1 percentage point. Closing the player leaves scrolling to the game. The passive HUD never handles input.

The game's Music Volume setting controls the player even when its window is closed. Adjusting gPod also updates EFT at the closest available step. Only zero maps to mute. The player remembers the extra decimal in `MusicFineTenths` while it matches the same EFT step. Changing the level in EFT takes priority.

The player sends audio directly to the Unity output, bypassing EFT's music mixer, listener effects and reverb zones. Your gPod EQ stays active. A quadratic volume curve gives extra precision at low levels. The gain ramps up in 120 ms, down in 60 ms and to silence in 12 ms. Matching slider positions can sound different on gPod and in the menu.

Playback mutes the menu music sources. Pause or stop to hear the menu again. Look for `EFT MusicVolume sync | bus=direct` in `BepInEx/LogOutput.log` during playback.

### EQ presets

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

The script verifies the SHA-256 of the public [4.1.0 reference assembly](https://github.com/SP-Tushonka/modules/tree/4.1.0/project/Shared/Hollowed), builds both projects and writes `release/`. Keep the reference assembly out of your game directory. The supplied Blender file, GLB and generator live in `Art/`. Run `blender -b -P Art/display.py` from the repository root to render the 2048 × 4096 face and the two curved button labels. This step uses Blender 4.3 and DejaVu Sans Bold. Set `GPOD_FONT` to an alternate path to that font if needed. The 1254 × 1254 inventory artwork is separate. The plugin fits it to the native 60 × 60 sprite at startup. The included PNG files are ready to build. The runtime mesh contains 14,861 vertices and 16,476 triangles.

The server references the 4.1.0 SDK because SPT also checks the Core assembly version. Run `dotnet run --project Tests/Compatibility -c Release` to check the build baseline and allowed patch versions.

Run `dotnet run --project Tests/Tracks.csproj -c Release` with FFmpeg on PATH. The console tests use real files, the production EQ processor and stand-ins for Unity playback and EFT's background music. Optional external preset fixtures and server test details are listed in [Tests/README.md](Tests/README.md).

The client hotfix was built with BepInEx 5.4.23.5, Harmony, Unity 2022.3.43 reference modules and TagLibSharp 2.3.0. See [ThirdParty](ThirdParty/NOTICE.txt) for the library license and corresponding source. This is an independent single-player mod.
