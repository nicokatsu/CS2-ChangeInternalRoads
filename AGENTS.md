# ChangeInternalRoads Agent Notes

## Project Overview

Cities: Skylines II C# mod for using the vanilla road Replace/Upgrade tool on building and building-upgrade internal subnet roads.

V2 patches `Game.Tools.NetToolSystem` with Harmony so the vanilla road tool can raycast and authorize safe building-owned internal `Game.Net.SubNet` edges. It intentionally does instance-level changes through the vanilla tool pipeline only.

## Build / Test Commands

- Build Debug: `dotnet build ChangeInternalRoads.csproj -c Debug`
- Build Release: `dotnet build ChangeInternalRoads.csproj -c Release`
- Build output is deployed by the CS2 mod toolchain to the LocalLow `Mods\ChangeInternalRoads` folder during build.
- The UI is an official `npx-create-csii-ui-mod` scaffold under `UI/`; the csproj runs `npm.cmd install` when `UI\node_modules` is missing and `npm.cmd run build` after the C# build.
- In-game validation still needs manual playtesting in Cities: Skylines II.

## Runtime Behavior

- The `internal roads` tool-options toggle defaults off and persists to `Application.persistentDataPath\ModsData\ChangeInternalRoads\settings.json`.
- The toggle is injected into the vanilla mouse tool options UI using `game-ui/game/components/tool-options/mouse-tool-options/mouse-tool-options.tsx` and binding group `changeInternalRoads`.
- Use the vanilla road tool's Replace/Upgrade mode directly. Select a target road/path or upgrade, then click a supported building-owned internal road edge.
- Changes are instance-level savegame changes produced through the vanilla tool pipeline. The mod does not mutate authoring `ObjectSubNets` or call `PrefabSystem.UpdatePrefab`.

## Tool Options Localization

- Keep player-facing strings in `Locales/<localeId>.json` as flat UTF-8 dictionaries with `ChangeInternalRoads.` keys. All 12 IDs match `Content\Game\Locale.cok` (Steam build `26983845`, checked 2026-12-06). Preserve case, especially `zh-HANS` and `zh-HANT`.
- MSBuild copies `Locales\*.json` beside the DLL under `Locales`. `Services/InternalRoadLocalization.cs` scans that directory on mod load and registers each file as a game-provided `MemorySource`. It removes the same instances on disposal. Check `[Localization]` in `Logs\ChangeInternalRoads.log` for counts, active locale, and skipped files.
- In `UI/src/mods/internal-roads-tool-section.tsx`, call `useLocalization()` before the visibility guard and translate during render. The UI imports `Locales/en-US.json` for its bundled fallback. Rebuild after changing source files. Test the title and hover text in Replace/Upgrade mode after changing languages with the toggle on and off.
- References: https://cs2.paradoxwikis.com/Localize_your_mod (oldid 4770), local `Cities2_Data\Managed\Colossal.Localization.dll` (`LocalizationManager`, `MemorySource`) and `Content\Game\.ModdingToolchain\ColossalOrder.ModTemplate.1.0.0.nupkg` from build `26983845`.

## Publishing Notes

- First-time Paradox Mods publishing uses `Properties\PublishProfiles\PublishNewMod.pubxml`; keep `ModId` empty until the first upload returns an id.
- The publish thumbnail is `Properties\Thumbnail.png` and should stay platform-friendly: `1024x1024`, `1:1`, and under `2MB`.
- Keep `Properties\PublishConfiguration.xml` player-facing and release-specific; remove empty template-only fields instead of publishing blank tags, dependencies, DLCs, or external links.
- Do not treat a build or package as public-release-ready without packaged-build in-game validation, or an explicit user override acknowledging the missing gameplay verification.

## Logging Conventions

- All mod diagnostics go through `Mod.log.Info`.
- Failure-path messages use `[ERROR]` in the message text instead of warning/error logger calls.
- Release builds keep only necessary logs: lifecycle, feature/config state, patch registration/failure, authorized internal-edge summary, verification result, and exceptions.
- Debug builds keep full diagnostics through `Mod.LogDebugInfo` / `Mod.LogDebugException`; debug-only calls use `[Conditional("DEBUG")]` so they are compiled out of Release builds.
- Look under the CS2 `Logs` directory for this mod's own log first when diagnosing ordinary behavior. Check `Player.log` only for startup, Unity, crash, or errors that may not reach the mod logger.
- Debug logs should show target prefab state, skipped work and why, raycast flag changes, authorized internal edge details, owner/entity IDs, lane profile, and other high-volume diagnostic context.
- V2 native-tool logs use `[NativeTool]` and `[NativeTool.Verify]` prefixes. Release logs should identify Harmony patch installation, authorized internal edge owner prefab/subnet index/source-target prefab, and verification result.

## V2 Architecture Notes

- `InternalRoadNativeToolPatchSystem` runs at `SystemUpdatePhase.ToolUpdate`.
- `InternalRoadOptionsUISystem` runs at `SystemUpdatePhase.UIUpdate` and controls `InternalRoadNativeToolPatchSystem.SetInternalRoadsEnabled`; keep Harmony patches installed and gate behavior through that shared feature state.
- Harmony dependency: `Lib.Harmony` 2.2.2. The local debug deploy should include `0Harmony.dll`.
- Patched vanilla methods on local `Game.dll` Steam build `23700737`:
  - `NetToolSystem.InitializeRaycast`: in Replace mode, keep sub-element raycast and clear `IgnoreSecondary`. Do not force `UpgradeIsMain`; it can make the owner building highlight instead of the internal edge.
  - `NetToolSystem.FilterRaycastResult`: when vanilla returns no usable result for a raycast hit, authorize a supported building-owned internal edge and return that edge as the replace control point. Do not override a non-null vanilla result.
  - static `NetToolSystem.AllowUpgrade(Entity,bool,bool,ref ComponentLookup<Owner>,ref ComponentLookup<Edge>)`: allow only the short-lived edge whitelist produced by the filter patch.
  - `NetToolSystem.UpdateCourse`: replace `GameModeExtensions.IsEditor()` calls with the internal-edge whitelist helper so Burst-generated course/update logic accepts building-owned internal edges.
  - `NetToolSystem.SnapControlPoints`: replace `GameModeExtensions.IsEditor()` calls so owned internal curves can snap.
- Compatibility check on `23700737` (2026-06-22):
  - All existing Harmony target members still exist.
  - `SnapControlPoints` and `UpdateCourse` still contain one `GameModeExtensions.IsEditor()` call each.
  - The vanilla UI module paths used by `VanillaComponentResolver` are still present in `Cities2_Data\Content\Game\UI\index.js`.
  - The game added a longer static `NetToolSystem.AllowUpgrade` overload used by `AddControlPoints`; it calls the existing shorter static overload after new auxiliary/fixed-net prefab checks. Keep the current shorter-overload postfix unless in-game evidence shows a supported building-owned road is rejected specifically by the new pre-checks.
- Internal-road previews use `InternalRoadPreviewSystem` in `Modification1` before `GenerateObjectsSystem`. Match updated, aligned `NetCourse` definitions to the authorized edge and active tool prefab. Vanilla also emits unaligned sibling courses. Only clear `CreationFlags.Parent` on the matching owner object definition, including an attachment host matched by original entity and attached prefab. Preserve road/node definitions and the owner's `Upgrade` flag.
- Preview references from local `Game.dll` (Steam build `26983845`): `NetToolSystem.CreateDefinitionsJob.UpdateOwnerObject`, `UpdateSubNets`, `GenerateObjectsSystem`, `BuildingLotRenderSystem`, and `BatchInstanceSystem`. Check `[NativeTool.Preview]` in Debug while moving between airport roads and extension roads, applying or cancelling, and testing a conflict.
- Internal edge authorization state is centralized in `InternalRoadNativeToolPatchSystem.AllowedEdgeHistory`; use it instead of adding new ad hoc loops over recent allowed edges.
- Supported subnet filter is intentionally broad in V2: any non-null `NetGeometryPrefab` can pass. Lane/profile details are logged in Debug builds, while track, waterway, pedestrian, utility, and similar geometry nets are left for the vanilla tool pipeline to accept or reject.
- Verification watches the clicked owner entity's `Game.Net.SubNet` buffer at the recorded subnet index for target prefab or upgrade state.
- Known limitation: node-only upgrades and exotic internal networks may still be rejected or fail verification. Treat in-game testing with pathfinding/debug gizmos as required.

## References

- CS2 Steam build id observed via Cities2-MCP source status: `23700737` (checked 2026-06-22); previous compatibility notes used `23468665`.
- Wiki: https://cs2.paradoxwikis.com/Creating_a_Tool oldid 4680
- Wiki: https://cs2.paradoxwikis.com/Creating_UI_And_Code_Mods
- Wiki: https://cs2.paradoxwikis.com/Modding_Toolchain
- Wiki: https://cs2.paradoxwikis.com/Assets:_Package%2C_Share_and_Upload
- Wiki: https://cs2.paradoxwikis.com/Systems
- Official local UI scaffold: `<GAME_ROOT>\Cities2_Data\Content\Game\.ModdingToolchain\npx-create-csii-ui-mod` from installed game build `23468665`.
- Local decompiled reference: `<GAME_ROOT>\Cities2_Data\Managed\Game.dll`
