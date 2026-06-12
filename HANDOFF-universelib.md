# HAModHelper × UniverseLib — Status (updated 2026-06-11, evening)

**THE UI WORKS.** Text renders, touch input works (tap + drag). This doc is now a
record of how, plus remaining cleanup. Two repos: `/home/eris/Projects/HAModHelper`
(the mod) and `/home/eris/Projects/UniverseLib` (our fork). Changes in both repos
are UNCOMMITTED as of writing.

## What fixed what (this session)
1. **Invisible text was an INIT ORDERING bug in HAModHelper, not fonts/shaders.**
   `Universe.Init` is async (startup delay + bundle load); `DebugHelper` created the
   UI synchronously in `Load()`, so `UIFactory.CreateLabel` captured a null
   `UniversalUI.DefaultFont`. Fix: UI creation moved to `Universe.Init`'s `onInited`
   callback (`OnUniverseInited` → `DebugHelper.InitializeUI()`). **Rule: never
   RegisterUI before onInited fires.**
2. **Input: `InputActionSetupExtensions` is FULLY stripped** from the game (0 hits in
   metadata dump — not "unproxied", *gone*; no icall/runtime_invoke can help).
   Fix in UniverseLib `InputSystem.AddUIInputModule`: when the type is missing, call
   `InputSystemUIInputModule.AssignDefaultActions()` via managed proxy (it survived,
   the game needs it), then `actionsAsset.FindActionMap("UI")` + `Enable()`. The
   DefaultInputActions UI map ships mouse AND touchscreen bindings.
3. **Touch→mouse bridge** in UniverseLib `InputSystem`: when `Mouse.current` is null,
   `MousePosition` reads `Touchscreen.current.primaryTouch.position`, and button 0
   maps to `primaryTouch.press` (a ButtonControl, so existing accessors work).
   This is what makes PanelDragger work by finger.
4. **Per-frame TargetException spam fixed**: all Mouse/Keyboard accessors in
   `InputSystem` null-guard the device object before `PropertyInfo.GetValue`.
5. The icall/native-invoke experiment (`InputActionSetupNative`) was deleted —
   wrong tool, the code doesn't exist on device.

## Hard-won gotchas (do not relearn these)
- **Check the metadata dump BEFORE writing native-invoke/icall code.**
  `~/Applications/Il2CppInspectorRedux.CLI-linux-x64/HA_200597_arm64_meta/il2cpp.json`
  → `json['addressMap']['methodDefinitions']`, each entry has `name` (mangled),
  `dotNetSignature`, `group` (`Assembly.dll/Name/Space/Type`). If a method isn't
  there, it doesn't exist natively. 200613 metadata: extract from
  `HA_200613/com.abstractsoft.hybridanimals.apk` → `assets/bin/Data/Managed/Metadata/global-metadata.dat`.
- **`Font.GetCharacterInfo(char, out CharacterInfo, ...)` CRASHES** (SIGABRT in
  libcoreclr) through Il2CppInterop — avoid byref-struct interop calls generally.
- Real icalls (engine externs like `ImageConversion::LoadImage`) → xtracube pattern
  `IL2CPP.ResolveICall<Delegate>("Type::Method")`. Managed-but-unproxied (in metadata,
  no proxy) → `il2cpp_class_get_method_from_name` + `il2cpp_runtime_invoke`.
  Fully stripped → find a surviving alternate path (deserialization APIs like
  `FromJson`/`AssignDefaultActions` usually survive because the game itself needs them).
- AssetBundle inspection without a device cycle: UnityPy in a venv
  (`/tmp/unitypy-venv` had it). Bundle fonts have full TTF payloads.
- `~/log.log` is NOT auto-updated — ask Eris for fresh logs, don't adb logcat
  without asking.

## Remaining cleanup / next steps
- **Commit both repos!** UniverseLib fork: `InputSystem.cs` (fallback + touch bridge
  + null guards), `UniversalUI.cs` (font fallback, now mostly safety net),
  `modern.bundle` (Eris's Android rebuild). HAModHelper: init-callback change,
  Debug.cs split, plus all the pre-existing uncommitted API work.
- Dummy `DefaultUI` shader in the bundle still logs `Desired shader compiler
  platform 5` once — cosmetic only (game's real UI/Default is used). Fix = replace
  with real UI/Default source built for Android, outside any `Editor/` folder.
- `aborting patch of UnityEngine.AssetBundle.UnloadAllAssetBundles` — UniverseLib's
  unload-protection patch doesn't apply (method body stripped). Harmless so far
  (nothing calls it), but if fonts ever vanish mid-game, look here first.
- Touch caveat: when not touching, `primaryTouch.position` reports the last touch
  position — may cause odd hover behavior; no scroll-by-touch.
- Possible upstreaming: the AssignDefaultActions fallback + touch bridge + null
  guards are generic enough for a UniverseLib PR.

## Build + deploy chain (unchanged)
```bash
cd /home/eris/Projects/UniverseLib && dotnet build src/UniverseLib.csproj -c Release_IL2CPP_Interop_BIE --no-incremental
cp Release/UniverseLib.Il2Cpp.Interop/UniverseLib.BIE.IL2CPP.Interop.dll /home/eris/Projects/HAModHelper/HAModHelper.GamePlugin/Resources/UniverseLib.BIE.IL2CPP.Interop.dll
cd /home/eris/Projects/HAModHelper && dotnet build HAModHelper.GamePlugin/HAModHelper.GamePlugin.csproj -c Debug --no-incremental
adb push HAModHelper.GamePlugin/bin/Debug/net10.0/HAModHelper.GamePlugin.dll \
  /sdcard/FusionCore/com.abstractsoft.hybridanimals/BepInEx/plugins/HAModHelper.GamePlugin.dll
```
Embed sanity check: csproj resource paths MUST use forward slashes; dll ~2.9 MB
(30 KB = embed silently failed).

## Unrelated session work (carried over from previous handoff)
- Mod APIs: Entity management, PerkCastEvent, PerkManager singleton fix, unit test fixes.
- HAMP server (Rust): debug-build gate, kick-reason fix, world-entry gate.
- RE: 200597-vs-200613 diff, `LayoutAsPublicServer` restored. See HAMP memory.
