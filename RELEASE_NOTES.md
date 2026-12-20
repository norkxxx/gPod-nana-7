# gPod nana 7 v1.0.1

One install archive now covers the SPT 4.1.x line. Version 1.0.0 requested exactly 4.1.6, which prevented loading on 4.1.7.

- The server declares `>=4.1.0 <4.2.0` and uses the 4.1.0 Core assembly as its build baseline.
- The client uses the 4.1.0 game reference and reports the 4.1.x branch in its startup log.
- The player ID, traders, loot settings, controls, music folders and configuration paths are unchanged.

## Upgrade

Close SPT and EFT. Back up `SPT_Runtime/user/profiles`. Extract `gPod-nana-7-SPT-4.1.x-v1.0.1.zip` next to `EscapeFromTarkov.exe`, merging both folders and replacing the existing mod files. Keep your Music, Presets and configuration. Start the server and look for `[gPod] nana 7 registered`.

## Verification

The same DLL loaded and registered the item on SPT 4.1.0 through 4.1.7. API checks covered the corresponding client references. The range allows later 4.1 patches, subject to API compatibility. Gameplay, live audio and HUD positioning still need testing in EFT.
