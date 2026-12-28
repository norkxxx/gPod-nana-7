# gPod nana 7 v1.0.1

One install archive now covers the SPT 4.1.x line. Version 1.0.0 requested exactly 4.1.6, which prevented loading on 4.1.7.

- The server declares `>=4.1.0 <4.2.0` and uses the 4.1.0 Core assembly as its build baseline.
- The client uses the 4.1.0 game reference and reports the 4.1.x branch in its startup log.
- The player ID, traders, loot settings, music folders and configuration paths are unchanged.

## Player display and localization

- The inventory player has a 2048 × 4096 face, a new one-slot icon and a localized engraving on the round button. The button closes the player from any page. Use Back on the display to go up one level.
- The player reads the active EFT language when its inventory action opens. Russian gets Russian controls, all other languages get English. Track tags and user-defined EQ names stay intact.
- The passive track display appears above the SPT version outside raids. The in-raid display stays above stamina. Each view has independent offsets and a reset button. Existing raid offsets carry over.

## Client fixes in 1.0.1

- The inventory sprite fits one slot. The custom model is active again on the individual item.
- The player can recreate its audio object and reconnect the EQ. A missing audio source no longer prevents the controls, timeline or volume settings from working.
- HUD settings keep the player open. If the stance panel is unavailable, the preview falls back to the lower left. Playback controls stay in the inventory.
- Long titles scroll and supported embedded MP3 covers appear beside the spectrum. A bad track stops playback so you can retry it or choose a different song.

## Direct audio and shared volume

- gPod uses a dedicated Unity output with local EQ. EFT's music mixer and listener effects are bypassed. Menu music still returns on pause or stop.
- Hover over the volume slider on the open player and scroll for steps of 0.1 percentage point. The HUD has no mouse controls.
- EFT receives the nearest supported music level. Its slider controls gPod even while the player is closed. A quadratic taper and sample-by-sample fades smooth level changes.

## Upgrade

From the 4K RU/EN or MusicSync build of 1.0.1, close EFT and extract the Direct patch into the SPT root. It replaces only `BepInEx/plugins/gPod/gPod.dll`. Look for `EFT MusicVolume sync | Direct output` in the BepInEx log.

For all other builds, close SPT and EFT. Back up `SPT_Runtime/user/profiles`. Extract the full archive next to `EscapeFromTarkov.exe`, merging both folders and replacing the existing mod files. Keep your Music, Presets and configuration. Start the server and look for `[gPod] nana 7 registered`.

## Verification

The unchanged server DLL loaded and registered the item on SPT 4.1.0 through 4.1.7. API checks covered the corresponding client references. The range allows later 4.1 patches, subject to API compatibility. Gameplay, live audio and HUD positioning still need testing in EFT.
