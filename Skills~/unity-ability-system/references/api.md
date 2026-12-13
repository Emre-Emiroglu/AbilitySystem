# AbilitySystem API reference

Package: `com.emreemiroglu.abilitysystem` · Assemblies: `AbilitySystem.Runtime` (auto-referenced),
`AbilitySystem.Editor` (editor-only).

## Contents
- [Runtime types](#runtime-types)
- [AbilityManager](#abilitymanager)
- [Editor generators](#editor-generators)
- [File and folder conventions](#file-and-folder-conventions)
- [Testing](#testing)

## Runtime types

### `AbilitySystem.Runtime.Data.AbilityData` (abstract, `ScriptableObject`)
| Member | Notes |
|---|---|
| `string AbilityName { get; set; }` | Serialized as `abilityName`. Key used by `AbilityManager`; must equal the `{Name}` prefix of the classes. |

Subclass it (`sealed class {Name}Data : AbilityData`) and add your own serialized fields.

### `AbilitySystem.Runtime.Interfaces.IAbilityLogic<in TAbilityData>` where `TAbilityData : AbilityData`
```csharp
void Initialize(TAbilityData abilityData);
void Execute();
void Cancel();
```

### `AbilitySystem.Runtime.Abilities.BaseAbility<TAbilityData>` (abstract) : `IAbilityLogic<TAbilityData>`
| Member | Behaviour |
|---|---|
| `protected TAbilityData AbilityData` | Set by `Initialize`. Typed to your data class. |
| `virtual void Initialize(TAbilityData)` | Stores data; logs `Ability: {AbilityName} Initialized`. |
| `virtual void Execute()` | Logs `Ability: {AbilityName} Executed`. |
| `virtual void Cancel()` | Logs `Ability: {AbilityName} Canceled`. |

Implementing `IAbilityLogic<T>` directly (without `BaseAbility`) also works with the
manager, as long as the class is named `{Name}Ability` and has public
`Initialize`/`Execute`/`Cancel` methods — but prefer `BaseAbility<T>`.

## AbilityManager

`AbilitySystem.Runtime.Managers.AbilityManager` — `static class`, not thread-safe, main thread only.
Internal state: `DataMap` (name → data), per-name pooled `Stack<object>` and active `HashSet<object>`.

| Method | Behaviour | Edge cases |
|---|---|---|
| `void InitializeManager()` | `Resources.LoadAll<AbilityData>("AbilitySystem")`, maps by `AbilityName` (later duplicates overwrite earlier ones), creates empty pools. | Clears all pools/active sets — existing handles become untracked. Duplicate `AbilityName`s: only one asset wins. |
| `object Spawn(string abilityName)` | Pops a pooled instance or creates one (`Activator.CreateInstance` of type named `abilityName + "Ability"`); invokes `Initialize(data)`; adds to active set. | Returns `null` and logs an error if no data or no class. Type lookup scans all assemblies on every non-pooled spawn (cache-free) — pre-warm by spawning/releasing during loading if hitches matter. |
| `void Release(object instance)` | Invokes `Cancel()`; removes from active set; pushes to pool. Name derived from the type name minus the `Ability` suffix. | `null` is ignored. Not idempotent: no check that the instance was active, so double release = duplicate in pool. |
| `void Execute(object instance)` | Invokes `Execute()` via reflection. | `null` ignored. Works on any object with a public `Execute()`; does not check it is active. |
| `void ExecuteAll(string abilityName)` | `Execute()` on every active instance (iterates the live set). | Unknown name: no-op. Don't modify the same ability's active set during the loop. Order is unspecified (HashSet). |
| `void CancelAll(string abilityName)` | Snapshot of active instances, then `Release` each (so `Cancel()` + return to pool). | Unknown name: no-op. Safe to call from anywhere except inside that ability's `ExecuteAll` loop. |

There is no `ExecuteAll()`/`CancelAll()` across all abilities, no query for active count, and
no typed `Spawn<T>`. If the user needs them, write a thin wrapper in *their* code rather than
editing the package (it is installed via UPM git URL and read-only in `Packages/`). Example:

```csharp
public static class AbilityManagerExtensions
{
    public static T Spawn<T>(string abilityName) where T : class
        => AbilitySystem.Runtime.Managers.AbilityManager.Spawn(abilityName) as T;
}
```

## Editor generators

Namespace `AbilitySystem.Editor.Generators` (editor-only; use from `Editor` folders/asmdefs or tests).

| Method | Effect |
|---|---|
| `AbilityDataGenerator.CreateAbilityData(string name)` | Writes `Assets/AbilitySystem/Runtime/Data/{name}Data.cs`; ensures `Assets/Resources/AbilitySystem/` exists; `AssetDatabase.Refresh()`. Skips if file exists. |
| `AbilityClassGenerator.CreateAbilityClass(string name)` | Writes `Assets/AbilitySystem/Runtime/Abilities/{name}Ability.cs`; refresh. Skips if file exists. |
| `AbilityDataGenerator.CreateSo(string name)` | Finds `MonoScript` `{name}Data`, creates `Assets/Resources/AbilitySystem/{name}Data.asset` with `AbilityName = name`, selects & pings it. Skips if asset exists. Fails (logs error) if the class hasn't compiled yet. |

Editor window: **Tools → Ability Creator** (`AbilitySystem.Editor.Windows.AbilityCreator`).
"Generate Ability Classes" runs the first two, "Create ScriptableObject" runs `CreateSo`.
The name field is trimmed and spaces are removed.

`CreateSo` cannot run in the same editor tick as `CreateAbilityData` — the new class needs a
domain reload first.

## File and folder conventions

```
Assets/
├─ AbilitySystem/Runtime/
│  ├─ Abilities/{Name}Ability.cs      // logic (generated, then edited by you)
│  └─ Data/{Name}Data.cs              // data class
└─ Resources/AbilitySystem/
   └─ {Name}Data.asset                // AbilityName = "{Name}"
```

The generated files compile into `Assembly-CSharp` (no asmdef). If the user's gameplay code
lives in its own asmdef, it can't reference `Assembly-CSharp`; either add an asmdef in
`Assets/AbilitySystem/Runtime/` that references `AbilitySystem.Runtime` (and have gameplay
reference it), or keep interacting through string names + `object` handles.

## Testing

PlayMode test pattern (asmdef must reference `AbilitySystem.Runtime`, and the ability's assembly
if you need its type):

```csharp
using AbilitySystem.Runtime.Managers;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class FireballTests
{
    [SetUp]
    public void SetUp() => AbilityManager.InitializeManager();

    [Test]
    public void Spawn_Execute_Release_Lifecycle()
    {
        LogAssert.Expect(LogType.Log, "Ability: Fireball Initialized");
        object h = AbilityManager.Spawn("Fireball");
        Assert.NotNull(h);

        LogAssert.Expect(LogType.Log, "Ability: Fireball Executed");
        AbilityManager.Execute(h);

        LogAssert.Expect(LogType.Log, "Ability: Fireball Canceled");
        AbilityManager.Release(h);

        Assert.AreSame(h, AbilityManager.Spawn("Fireball"), "Released instance should be reused");
    }
}
```

Note: `InitializeManager()` and the base class also emit other `Debug.Log` lines; `LogAssert`
only fails on unexpected *errors/exceptions*, so extra info logs are fine.
