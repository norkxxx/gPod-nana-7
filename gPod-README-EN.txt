gPod nana 7  /  v1.0.1  /  SPT 4.1.x  /  EFT 0.16.9.5.40743

The loader accepts SPT >=4.1.0 <4.2.0. Future patches may change APIs.

UPDATE FROM 1.0.1
Exit EFT and merge the entire client patch into the SPT root. Replace the DLL
and both old textures, keeping both new home label textures with them.

FULL INSTALL
Close the client and server. Back up SPT_Runtime/user/profiles.
Extract the two directories into your SPT root next to EscapeFromTarkov.exe.
When updating from 1.0.0, merge both folders and overwrite both mod DLLs.
Your Music, Presets, item ID and BepInEx settings are preserved.

Check both paths
  BepInEx/plugins/gPod/gPod.dll
  SPT_Runtime/user/mods/gPod/gPod.Server.dll

Start the server. It creates two local folders inside BepInEx/plugins/gPod.
The client can recreate either folder. Start the game through SPT Launcher.

MUSIC
Copy MP3, Ogg Vorbis or PCM WAV tracks directly into Music.
The client checks the folder every second. New files usually appear in 1–2 s
after copying finishes. Subfolders are ignored. Music stays on your PC.

PRESETS
Copy Winamp .eqf files, Winamp.q1 or AIMP EQPresetsLibrary.ini into Presets.
On Windows look in %APPDATA%\AIMP or in Profile beside portable AIMP.exe.
Select EQ, then Presets. Four built-in curves are included. PRE adjusts gain.
Use the arrows to change the group of frequency bands. Use Reset for a flat EQ.
The EQ runs on the gPod source. The original players may sound different.

CONTROLS
The player follows the EFT interface language. Russian selects Russian controls.
English and all other languages select English controls. Right-click a gPod
you own and choose MANAGE · gPod. Choose Tracks or press Play. Use Pause,
Stop, Shuffle and Repeat as needed. Drag the timeline to seek.
Back returns to the previous page. The round Close button hides the player
from any page. There are no global hotkeys.

Use the player from your stash or gear outside a raid. In raid carry that
specific gPod. Losing it, dying or leaving the raid stops playback.
The game's background music is suppressed during playback. Its latest
requested state is restored on pause or stop. Only the now-playing line
appears above stamina during a raid. Outside raids the line sits above the
SPT version. Use HUD to set both positions independently. Reset position
affects only the selected view. Pause and Stop hide the line.

FIND A PLAYER
Look for gPod nana 7 on the flea market or barter with Fence or Peacekeeper.
Fence asks for a working LCD, a powerbank and a broken GPhone.
Peacekeeper asks for a CPU, a gas analyzer and an electric motor.
Sell a gPod to Skier separately from items priced in roubles.

TROUBLESHOOTING
Check the server for [gPod] and the client log BepInEx/LogOutput.log.
Two DLLs are required, one on the client and one on the server, plus the
included TagLibSharp and assets. Test first on a spare profile. Server
startup was verified on SPT 4.1.0 through 4.1.7. Live EFT visuals, controls
and audio still need a gameplay check. Other mods may affect UI positioning
or trader behaviour.

UNINSTALL
Remove gPods from your profile and active offers first. Close the game and
server. Save your music and presets, then remove only the two gPod folders
from BepInEx/plugins and SPT_Runtime/user/mods.
