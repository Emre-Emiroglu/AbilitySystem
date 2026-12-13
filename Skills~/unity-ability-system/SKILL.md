---
name: unity-ability-system
description: Create, implement and run abilities in a Unity project that uses the AbilitySystem package (com.emreemiroglu.abilitysystem). Use whenever the user wants to add a new ability/skill/spell (e.g. "add a Fireball ability", "make a dash skill"), write or change ability logic, add data fields to an ability, spawn/execute/cancel/pool abilities at runtime with AbilityManager, pass a caster/target (AbilityContext), make timed/over-time abilities (ITickableAbility, buffs, channels, DoT), fix abilities missing in IL2CPP builds, debug "No AbilityData found" / "No Ability class found" errors, or write tests for abilities. Also use when the code references BaseAbility<T>, AbilityData, IAbilityLogic, AbilityContext, ITickableAbility, AbilityTicker or AbilityManager.
---

# Unity AbilitySystem

AbilitySystem is a data-driven ability framework for Unity (6000.2+). Every ability is
**three things tied together by one name** (`{Name}`, e.g. `Fireball`):

| Piece | Type / location | Role |
|---|---|---|
| `{Name}Data` | `ScriptableObject` deriving `AbilityData`, file in `Assets/AbilitySystem/Runtime/Data/` | Tunable data (damage, cooldown, prefab…) |
| `{Name}Data.asset` | Instance of the above in `Assets/Resources/AbilitySystem/`, with **`AbilityName = "{Name}"`** | The asset the runtime loads |
| `{Name}Ability` | Plain C# class deriving `BaseAbility<{Name}Data>`, file in `Assets/AbilitySystem/Runtime/Abilities/` | The logic: `Initialize` / `Execute` / `Cancel` |

`AbilityManager` (static) loads the assets, finds the logic class **by name via reflection**,
and pools instances. If the three names do not line up, nothing works — this is the
number-one source of bugs.

## Hard rules (the runtime depends on them)

1. **Naming:** logic class must be named exactly `{Name}Ability`, data class `{Name}Data`,
   and the asset's `AbilityName` field must be exactly `{Name}` (case-sensitive, no spaces).
   The manager looks up `abilityName + "Ability"` by simple type name across all loaded
   assemblies, keeping only non-abstract classes with a public parameterless constructor that
   implement `IAbilityLogic<{Name}Data>`. Unrelated classes with the same name are ignored,
   but two *ability* classes for the same data (e.g. in different namespaces) are an error.
2. **Asset location:** the `.asset` must be inside a `Resources/AbilitySystem/` folder
   (loaded via `Resources.LoadAll<AbilityData>("AbilitySystem")`). Assets with an empty
   `AbilityName` are ignored. The asset *file* name does not matter; `AbilityName` does.
3. **Initialization:** call `AbilityManager.InitializeManager()` once before any other
   `AbilityManager` call. Assets added after that are not seen until it is called again
   (calling it again clears all pools).
4. **Ability classes are plain C# objects, not MonoBehaviours.** They must have a public
   parameterless constructor (created with `Activator.CreateInstance`). Get scene objects
   through the ability's `Context` (caster, target, aim — see below) or from references in
   the data asset (prefabs, etc.). Need per-frame work? Implement `ITickableAbility`.
5. **Mark every ability class with `[Preserve]`** (`using UnityEngine.Scripting;`). Abilities are
   only created via reflection, so IL2CPP/stripped builds can remove unmarked classes
   (`No Ability class found` only in builds). The generator/templates add it; when editing an
   older ability, add it. **Tools → AbilitySystem → Validate Abilities** lists missing ones,
   and the same check runs as a warning before every build.
6. **Always call `base.Initialize(abilityData)`** in an `Initialize` override — it is what
   sets the protected `AbilityData` field. Calling `base.Execute()` / `base.Cancel()` is
   optional (they only `Debug.Log`), but keep them unless the user wants quieter logs;
   PlayMode tests assert on those log lines.

## Workflow: creating a new ability

Decide `{Name}` in PascalCase with no spaces (the editor window strips spaces the same way).

### Step 1 — Generate the two classes

Either ask the user to use **Tools → Ability Creator → "Generate Ability Classes"**, or,
when you are editing files directly, write them yourself from the templates — they are
identical to what the generator produces:

- `templates/AbilityData.cs.txt` → `Assets/AbilitySystem/Runtime/Data/{Name}Data.cs`
- `templates/Ability.cs.txt` → `Assets/AbilitySystem/Runtime/Abilities/{Name}Ability.cs`

Replace `__NAME__` with `{Name}`. Keep the namespaces `AbilitySystem.Runtime.Data` and
`AbilitySystem.Runtime.Abilities` unless the project already uses others consistently
(namespace is not part of the lookup, but stay consistent with existing abilities).
Check first that neither file already exists — the generator silently skips existing files,
and you must not overwrite the user's logic.

### Step 2 — Add data fields and logic

Add `[SerializeField] private` fields + read-only properties to `{Name}Data`, and read them in
the ability via the inherited `AbilityData` field (already typed as `{Name}Data`).
See `references/examples.md` for complete, realistic examples (projectile, cooldown,
duration buffs, state reset for pooling).

### Step 3 — Create the asset (needs Unity to have compiled the new data class)

The asset can only be created after Unity recompiles. Options, in order of preference:

1. Tell the user: in **Tools → Ability Creator**, type the same name and press
   **"Create ScriptableObject"**. This creates `Assets/Resources/AbilitySystem/{Name}Data.asset`
   with `AbilityName` already filled in.
2. Or: **Assets → Create → AbilitySystem → AbilityData → {Name}Data**, save it under
   `Assets/Resources/AbilitySystem/`, then set **Ability Name** to `{Name}` in the Inspector.
3. From code (editor script / test): `AbilitySystem.Editor.Generators.AbilityDataGenerator.CreateSo("{Name}");`

Do **not** hand-write `.asset` YAML unless you can read the script GUID from the existing
`{Name}Data.cs.meta`; a wrong GUID produces a broken asset.

Always end by telling the user which manual Unity step (if any) is still required.

### Step 4 — Use it at runtime

```csharp
using AbilitySystem.Runtime.Abilities;
using AbilitySystem.Runtime.Managers;

using AbilitySystem.Runtime.Data;          // AbilityContext

AbilityManager.InitializeManager();         // once, e.g. in a bootstrap/GameManager Awake

var ctx = new AbilityContext(caster: gameObject);           // all parameters optional
object handle = AbilityManager.Spawn("Fireball", ctx);      // pooled or new; SetContext(ctx) then Initialize(data)
AbilityManager.Execute(handle);                             // Execute() with the current context
AbilityManager.Execute(handle, ctx.WithTarget(enemy));      // update context, then Execute()
if (AbilityManager.IsActive(handle))                        // false once released (manually, CancelAll or auto)
    AbilityManager.Release(handle);                         // Cancel(), context reset, back to pool

AbilityManager.ExecuteAll("Fireball");                      // every active Fireball (overload with context too)
AbilityManager.CancelAll("Fireball");                       // Release() every active Fireball

if (handle is FireballAbility fireball) { /* typed access to your own public members */ }
```

### Context (caster, target, aim)

`AbilityContext` is a readonly struct: `Caster`, `Target` (GameObjects), `Position`,
`Direction` (Vector3), `Payload` (any object), `HasCaster`/`HasTarget` (false if unset *or
destroyed*), and `WithTarget(...)` / `WithAim(pos, dir)` copies. Inside an ability read
`Context` (from `BaseAbility`); override `protected virtual void OnContextChanged()` to react.
The context is set **before** `Initialize` on `Spawn`, replaced by `Execute`/`ExecuteAll` calls
that pass one, kept by calls that don't, and reset to `AbilityContext.None` on release.
Prefer the context over custom setter properties for "who/what/where".

### Over-time abilities (`ITickableAbility`)

```csharp
[Preserve]
public sealed class BurnAbility : BaseAbility<BurnData>, ITickableAbility
{
    private float _remaining;
    public bool IsFinished => _remaining <= 0f;

    public override void Initialize(BurnData data) { base.Initialize(data); _remaining = 0f; }
    public override void Execute() { base.Execute(); _remaining = AbilityData.Duration; }
    public void Tick(float deltaTime) { /* damage Context.Target */ _remaining -= deltaTime; }
}
```

- Ticks come from `AbilityManager.TickAll(deltaTime)`. Easiest: add **one** `AbilityTicker`
  component (Add Component → AbilitySystem → Ability Ticker, optional unscaled time) to a
  persistent bootstrap object. More than one ticker = multiple ticks per frame. Or call
  `TickAll` yourself from your own update loop — never both.
- After each tick, instances with `IsFinished == true` are **released automatically**
  (`Cancel()` runs; handle becomes inactive). Make sure `IsFinished` is false right after
  `Initialize` unless you want it released on the next tick — the example starts the timer
  in `Execute`, so a spawned-but-not-executed burn is finished and gets auto-released;
  start it in `Initialize` if the ability should run as soon as it is spawned.
  `AbilityManager.AutoReleaseFinished = false` disables auto-release globally.
- Callers holding a handle to a tickable ability must check `AbilityManager.IsActive(handle)`
  before using it again.
- Only active instances are ticked. `TickAll` is ignored (warning) if called from inside a tick.

Full API semantics and edge cases: `references/api.md`.

## Pooling lifecycle — design abilities for reuse

```
Spawn ──► SetContext(ctx) ──► Initialize(data) ──► [active] ──► Execute() / Tick() (0..n times)
                                                       │
        Release / CancelAll / auto-release (finished) ──► Cancel() ──► context reset ──► [pooled]
```

- A pooled instance **keeps its field values**. `Initialize` runs again on every `Spawn`,
  so reset all per-use state (timers, targets, counters, spawned GameObjects) in
  `Initialize` and/or clean up in `Cancel`.
- `Cancel` runs on every release, even if `Execute` never ran — make it safe to call anytime.
- After `Release` (or `CancelAll`) the handle is **inactive**: drop it (`handle = null`).
  The manager ignores a second `Release` or an `Execute` on an inactive handle with a
  warning (`... inactive (already released) instance ...`), so such a warning means a
  stale handle is being reused — fix the caller.
- An ability may `Release` itself or `Spawn`/`CancelAll` other instances inside `Execute`,
  even during `ExecuteAll` (it iterates a snapshot; instances released mid-loop are skipped,
  ones spawned mid-loop are not executed this time).
- `Spawn` returns `object` (the instance also implements `IAbility`); keep the handle you got
  from `Spawn` and pass it back. Only instances created by `Spawn` can be executed/released.

## Troubleshooting

| Log / symptom | Cause → fix |
|---|---|
| `AbilityManager is not initialized` | `InitializeManager()` was not called this Play session (state is reset on every Play, even with domain reload disabled). |
| `No AbilityData found for X` | `InitializeManager()` not called, asset not under `Resources/AbilitySystem/`, or asset's `AbilityName` ≠ `X` (check spelling/case). |
| `No Ability class found for X` | No class named exactly `XAbility`, or project has compile errors. **Only in builds:** the class was stripped — add `[Preserve]` (rule 5). |
| `missing [UnityEngine.Scripting.Preserve]` (before build) | Add `[Preserve]` to the listed ability classes. |
| `does not implement IContextualAbility; context ignored` | Ability implements `IAbilityLogic<T>` directly; derive from `BaseAbility<T>` to get `Context`. |
| Tickable ability never ticks | No `AbilityTicker` in the scene and `TickAll` not called; or the ability doesn't implement `ITickableAbility`. |
| Tickable ability ticks twice per frame | Two `AbilityTicker`s, or a ticker plus a manual `TickAll`. |
| Tickable ability disappears right after spawn | `IsFinished` is true after `Initialize`, so it was auto-released on the first tick. |
| `Found … for X, but it must be …` | A class `XAbility` exists but is abstract, has no public parameterless constructor, or doesn't derive `BaseAbility<XData>`. |
| `Multiple Ability classes match X` | Two ability classes named `XAbility` for the same data (different namespaces); rename/remove one. |
| `Duplicate AbilityName 'X'` | Two assets share the same `AbilityName`; only one is used. |
| `… inactive (already released) instance …` | `Release`/`Execute` on a handle that was already released or cancelled; null the handle after releasing. |
| `Loaded 0 AbilityData assets.` | Folder wrong (`Resources/AbilitySystem/`), or `AbilityName` empty on all assets. |
| `Tried to release/execute unknown ability → X` | The object wasn't created by `AbilityManager.Spawn` (or `InitializeManager` ran again after spawning, which forgets old instances). |
| `Spawn` returns `null` | See the two errors above; always null-check the handle. |
| Stale values on a reused ability | Per-use state not reset in `Initialize` (pooling). |
| `NullReferenceException` on `AbilityData` | `Initialize` override doesn't call `base.Initialize`. |

## Tests

The package ships EditMode/PlayMode tests that use an ability named `TestAbility`
(they expect `Assets/Resources/AbilitySystem/TestAbilityData.asset`). When writing tests for
a new ability, follow `references/api.md#testing`: call `InitializeManager()` in `[SetUp]`,
and use `LogAssert.Expect(LogType.Log, "Ability: {Name} Executed")` / `"... Canceled"` /
`"... Initialized"` to verify lifecycle calls.
