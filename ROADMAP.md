# AbilitySystem Roadmap

Planned work after **1.2.0**. Items are grouped by target version; minor versions (1.x) stay
backward compatible, breaking changes wait for 2.0. Order inside a group is the suggested priority.

## 1.3.0 — Typed API & data loading

### Typed, safer runtime API
- `TrySpawn<T>(string abilityName, out T ability)` and `TrySpawn<T>(..., in AbilityContext, out T)`.
- Generator emits an `AbilityNames` constants class (`AbilityNames.Fireball`) so ability names are checked at compile time instead of failing at runtime.
- Query helpers: `GetActiveCount(name)`, `GetActive(name, List<object> results)` (allocation-free).
- Lifecycle events: `AbilityManager.Spawned / Released / Executed` (for UI, VFX, analytics). Also lets callers react to auto-released tickable abilities.

### Resources dependency becomes optional
- `InitializeManager(IEnumerable<AbilityData> data)` overload for Addressables or custom loading.
- Optional `AbilityDatabase` ScriptableObject that lists ability data assets explicitly.
- `RegisterAbilityData(AbilityData)` / `UnregisterAbilityData(string)` for runtime-added abilities (also makes tests self-contained, without assets in `Resources`).
- `Resources/AbilitySystem` stays the default.

## 1.4.0 — Editor workflow

- **One-click creation:** generate classes and create the asset automatically after Unity recompiles (`[DidReloadScripts]` + `SessionState`), removing the second button press.
- **Name validation** in Ability Creator: valid C# identifier, not a C# keyword, no existing `{Name}Ability`/`{Name}Data` type or asset.
- **Configurable output** (Project Settings → AbilitySystem): class folder, data folder, namespace. Today generated files go to `Assets/AbilitySystem/Runtime/`, which is the same folder a `.unitypackage` install uses, so user abilities end up inside the package's `AbilitySystem.Runtime` assembly.
- Option to generate an asmdef for user abilities that references `AbilitySystem.Runtime`.
- Optional ability templates in the creator (instant, tickable, projectile).

## 1.5.0 — Performance & diagnostics

- `Initialize` for non-`BaseAbility` implementations through a compiled delegate instead of `MethodInfo.Invoke` (no per-spawn `object[]` allocation).
- `ExecuteAll` / `CancelAll` without per-call array allocation (pooled snapshot buffers, re-entrancy aware).
- Log level setting (`None / Errors / Warnings / All`) and/or a `ABILITYSYSTEM_VERBOSE` define; `BaseAbility` currently logs on every Initialize/Execute/Cancel.
- **Ability Debugger** editor window: active and pooled instance counts per ability, contexts and remaining tickable abilities during Play Mode.
- Pool pre-warming: `Prewarm(string abilityName, int count)` to avoid first-use allocations and the first type lookup during gameplay.

## 2.0.0 — Breaking changes (only when needed)

- Replace `object` handles with a typed `AbilityHandle` struct (version-checked, safe after release).
- Spawn by data reference (`Spawn(FireballData data)`) in addition to / instead of strings.
- Revisit name-based type discovery (e.g. data asset references its ability type explicitly).
- Built-in, optional cooldown/charges module if user feedback shows it is commonly re-implemented.

## Ongoing

- Keep the AI agent skill (`Skills~/unity-ability-system`) in sync with every API change.
- Add evaluation prompts for the skill (create ability, add tickable buff, fix stripping issue) and check them on each release.
- Continuous integration running Edit/Play Mode tests (e.g. GameCI) so releases are verified in Unity, not only locally.
