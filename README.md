# AbilitySystem
AbilitySystem is a modular, extendable and editor-friendly ability framework for Unity.  
It allows developers to quickly create ability data (ScriptableObjects), generate ability logic classes, and manage abilities at runtime through a dynamic pooling system.

This package provides a clean workflow for creating, executing, canceling, and managing abilities without requiring boilerplate coding.

## Features
AbilitySystem offers the following capabilities:

### Automatic Class Generation
* Generate AbilityData classes (ScriptableObjects)
* Generate corresponding Ability logic classes
* Create ScriptableObject instances directly from the editor

### Editor Window Tools
* “Ability Creator” editor window for creating abilities with one click
* Debug-friendly logs to trace generation steps

### Runtime Ability Manager
* Loads abilities from Resources automatically
* Spawns, executes and cancels abilities at runtime
* Built-in pooling system (Spawn/Release) for efficient reuse
* Support for multiple simultaneous ability instances
* `AbilityContext` passes caster, target, aim position/direction and custom payload to abilities
* `ITickableAbility` for over-time abilities (buffs, channels, damage over time) with automatic release when finished
* Execute/Cancel/Initialize are called through interfaces; reflection is only used for type discovery (cached)
* Build-safe: abilities are protected against managed code stripping (IL2CPP) and static state is reset when domain reload is disabled
* Safe pooling: double `Release`, `Execute` on released instances and spawning/releasing inside `ExecuteAll` are handled without corrupting the pool

### Build Validation
* Pre-build check and **Tools → AbilitySystem → Validate Abilities** menu warn about ability classes missing `[Preserve]`

### Fully Testable Architecture
* Edit Mode tests for class & asset generation
* Play Mode tests for runtime execution, pooling, and cancellation logic

## Getting Started
Install via UPM with git URL

`https://github.com/Emre-Emiroglu/AbilitySystem.git`

Clone the repository
```bash
git clone https://github.com/Emre-Emiroglu/AbilitySystem.git
```
This project is developed using Unity version 6000.2.6f2.

## Usage
### 1. Creating Abilities from the Editor

Open the ability creation window:

**Tools → Ability Creator**

From this window you can:
* Generate **AbilityData** class
* Generate **Ability logic** class
* Create the **ScriptableObject** for the ability
* Automatically assign the **AbilityName** field

### 2. Writing Ability Logic

An example auto-generated ability class:

```csharp
using AbilitySystem.Runtime.Data;
using UnityEngine.Scripting;

namespace AbilitySystem.Runtime.Abilities
{
    [Preserve]
    public sealed class FireballAbility : BaseAbility<FireballData>
    {
        public override void Execute()
        {
            base.Execute(); // Your fireball execute logic here, e.g. Context.Caster, AbilityData.Damage
        }
    }
}
```

> Keep the `[Preserve]` attribute: abilities are created through reflection, so IL2CPP / stripped builds would otherwise remove them.

> The names must match: `FireballAbility` + `FireballData` + an asset in `Resources/AbilitySystem/` whose **Ability Name** is `Fireball`.

### 3. Using AbilityManager at Runtime

#### Initialize the AbilityManager

Call this once (e.g., in a GameManager):

```csharp
AbilityManager.InitializeManager();
```

#### Spawn an ability instance

Creates a new instance or retrieves one from the pool. Optionally pass an `AbilityContext` (set before `Initialize`):

```csharp
var ability = AbilityManager.Spawn("Fireball");
var owned = AbilityManager.Spawn("Fireball", new AbilityContext(caster: gameObject));
```

#### Release an ability instance (return to pool)

```csharp
AbilityManager.Release(ability);
```

#### Execute an ability instance

```csharp
AbilityManager.Execute(ability);                                          // keeps the current context
AbilityManager.Execute(ability, new AbilityContext(gameObject, enemy));   // updates the context first
```

#### Execute all active abilities of a type

```csharp
AbilityManager.ExecuteAll("Fireball");

```

#### Cancel all active abilities of a type

```csharp
AbilityManager.CancelAll("Fireball");
```

#### Ability context

`AbilityContext` carries `Caster`, `Target`, `Position`, `Direction` and an optional `Payload`.
Inside an ability, read it from `Context` (e.g. `Context.Caster`, `Context.HasTarget`) and override
`OnContextChanged()` to react to changes. The context is reset when the ability is released.

```csharp
var context = new AbilityContext(caster: gameObject).WithAim(muzzle.position, muzzle.forward);
AbilityManager.ExecuteAll("Fireball", context);
```

#### Over-time abilities (ITickableAbility)

Implement `ITickableAbility` and add **one** `AbilityTicker` component to a persistent object
(or call `AbilityManager.TickAll(Time.deltaTime)` yourself). Finished abilities are released automatically
(`AbilityManager.AutoReleaseFinished`, default `true`).

```csharp
[Preserve]
public sealed class SpeedBoostAbility : BaseAbility<SpeedBoostData>, ITickableAbility
{
    private float _remaining;
    private bool _executed;

    public bool IsFinished => _executed && _remaining <= 0f;

    public override void Initialize(SpeedBoostData data) { base.Initialize(data); _remaining = 0f; _executed = false; }
    public override void Execute() { base.Execute(); _remaining = AbilityData.Duration; _executed = true; /* apply */ }
    public void Tick(float deltaTime) => _remaining -= deltaTime;
    public override void Cancel() { base.Cancel(); /* revert */ }
}
```

Use `AbilityManager.IsActive(handle)` to check whether a handle has been released (manually, by `CancelAll` or automatically).

#### Pooling rules

* `Spawn` calls `Initialize` again on reused instances — reset per-use state there.
* `Release` / `CancelAll` call `Cancel` and make the instance **inactive**. Releasing it again or executing it afterwards
  is ignored with a warning, so set your handle to `null` after releasing.
* An ability may release itself or spawn/cancel other instances inside `Execute`, even when called from `ExecuteAll`.
* Exactly one ability class may match a name: `{Name}Ability` deriving from `BaseAbility<{Name}Data>`.
  Unrelated classes with the same name are ignored; duplicate ability classes are reported as an error.

## Upgrading to 1.2.0

* Add `[Preserve]` (`using UnityEngine.Scripting;`) to your existing ability classes. Run **Tools → AbilitySystem → Validate Abilities** to list the ones missing it.
* Nothing else is required; all 1.1.0 APIs keep working.

## Roadmap

Planned features for upcoming versions are listed in [ROADMAP.md](ROADMAP.md).

## Using with AI assistants (Claude Skill)

The package ships an [Agent Skill](https://docs.claude.com/en/docs/agents-and-tools/agent-skills/overview) in
`Skills~/unity-ability-system/` that teaches AI coding assistants (Claude Code, Claude.ai, etc.) how to create
abilities, wire up `AbilityManager`, respect the naming/pooling rules and troubleshoot common errors.
(The `~` suffix makes Unity ignore the folder, so it adds nothing to your project build.)

**Claude Code** – copy the folder into your Unity project's skills directory:

```bash
mkdir -p .claude/skills && cp -r Packages/com.emreemiroglu.abilitysystem/Skills~/unity-ability-system .claude/skills/
```

If the package was installed via git URL, it lives in `Library/PackageCache/com.emreemiroglu.abilitysystem@<hash>/` instead;
or clone this repository and copy the folder from there. Use `~/.claude/skills/` to make it available in all projects.

**Claude.ai / Claude Desktop** – zip the `unity-ability-system` folder and upload it under *Settings → Capabilities → Skills*.

Then just ask, e.g. *"Add a Fireball ability with damage, speed and cooldown"*.

## Acknowledgments
Special thanks to the Unity community for their invaluable resources and tools.

For more information, visit the GitHub repository.
