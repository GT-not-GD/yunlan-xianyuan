# YBY portrait fix (round 1 diagnostic patch)

Target: `MOD_Y83Nsc.dll` v0.5.2 (workshop id Y83Nsc).
Symptom: with YBY installed, ALL conversation (dialog) portraits of the
player and every NPC turn blank; removing YBY restores them.

## What was patched

Two methods of `YaoBingYun.NativePortrait` now return immediately
(entry basic block replaced in place with `ret` + `nop` padding;
same file size, no metadata changes, 22 bytes differ):

1. `EnsureResources` - this is the ONLY code path in the mod that
   writes into game-shared state used by the portrait pipeline:
   - injects rows into the shared `roleDress` config table
     (ids 971026300+, weight=0, active=0)
   - injects template GameObjects into `ResMgr.allRes`
     (`Game/Portrait/...` keys, plus lowercase duplicates)
   - installs a postfix hook on `ResMgr.UnloadUnusedAssets`
2. `ValidateNativeModel` - calls the game factory
   `PortraitModel.CreateModel` once at activation and then destroys
   the produced model (possible global-state residue).

Everything else (framing prefix, animation frames, NPC profile,
equipment lock, skill UI) is untouched.

## Install

1. Close the game.
2. Back up
   `TaleofImmortal\ModExportData\【仙逆】姚冰云·寒凤仙姿\ModCode\dll\MOD_Y83Nsc.dll`
   (rename it to `MOD_Y83Nsc.dll.bak` - must NOT end in `.dll`,
   otherwise MelonLoader will load it as a second mod).
3. Copy `MOD_Y83Nsc.dll` from this folder into that `dll` folder.
4. Start the game and open any conversation.

## Expected result / next step

- If dialog portraits come back for the player and all NPCs:
  the culprit is inside `EnsureResources`. Round 2 will re-enable
  its three writes one at a time (dress rows / allRes / unload hook)
  to isolate the exact one, then keep only that one disabled or
  reworked.
- If portraits are still blank: next suspects are the
  `CreateTextureInModelData` framing prefix and the
  `WorldUnitBase.CreateAllEquip` snapshot prefix (round 2).
- Side effect of this round: Yao BingYun's own dialog portrait may
  also be blank/failed (her dress rows are no longer injected).
  Her world model, skills, audio and profile are unaffected.

`MOD_Y83Nsc.dll.bak` in this folder is the untouched original.
