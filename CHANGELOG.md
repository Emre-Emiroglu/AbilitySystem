## [1.2.1] - 2026-12-15

### Added
- N/A

### Changed
- N/A

### Fixed
- Assembly definitions and other package assets now have their own GUIDs. In 1.2.0 they reused the GUIDs of another package (Utilities, SkillSystem and DesignPatterns), so installing them in the same project made Unity resolve the GUID references to the wrong assembly (e.g. `error CS0234: The type or namespace name 'Runtime' does not exist in the namespace ...` in the Editor assembly) and log GUID conflicts

### Removed
- N/A

## [1.2.0] - 2026-12-13

### Added
- **AbilityContext**: caster, target, position, direction and payload for abilities; `Spawn`, `Execute` and `ExecuteAll` overloads that take a context
- **IContextualAbility**: `BaseAbility` exposes `Context`, `SetContext` and the `OnContextChanged` hook; the context is set before `Initialize` and reset on release
- **ITickableAbility**: over-time abilities ticked by `AbilityManager.TickAll(deltaTime)` and auto-released when `IsFinished` (`AbilityManager.AutoReleaseFinished`)
- **AbilityTicker** component that calls `TickAll` every frame (scaled or unscaled time)
- `AbilityManager.IsActive(instance)` and `AbilityManager.IsInitialized`
- **AbilityBuildValidator**: pre-build warning and *Tools → AbilitySystem → Validate Abilities* menu for ability classes missing `[Preserve]`
- `ROADMAP.md` with planned features
- Play Mode tests for context, `IsActive` and `TickAll`

### Changed
- Generated ability classes are marked with `[Preserve]`; `IAbility` is marked `[Preserve, RequireImplementors]`
- `BaseAbility` abilities are initialized without reflection
- Static manager state is reset on entering Play Mode (safe with domain reload disabled)
- `Spawn` before `InitializeManager` now logs a clear "not initialized" error
- Agent skill updated for context, tickable abilities and build safety

### Fixed
- Ability classes could be stripped from IL2CPP / stripped builds because they are only created through reflection

## [1.1.0] - 2026-12-13

### Added
- **Claude Agent Skill** (`Skills~/unity-ability-system`): teaches AI assistants the ability workflow, naming and pooling rules, API and troubleshooting

- **IAbility** interface: non-generic `Execute`/`Cancel`; `IAbilityLogic<T>` now extends it
- Warnings for duplicate or empty `AbilityName` on assets
- Play Mode tests for double release, execute after release and release after `CancelAll`

### Changed
- `AbilityManager` calls `Execute`/`Cancel` through `IAbility` instead of reflection, and invokes `Initialize` through the `IAbilityLogic<T>` interface method
- Ability type lookup is cached per ability name and only accepts non-abstract classes with a public parameterless constructor implementing `IAbilityLogic<{Name}Data>`
- `Execute` on an instance that is not active (released, or not created by `Spawn`) is now ignored with a warning
- Exceptions thrown inside `Initialize` are rethrown unwrapped (no `TargetInvocationException`)

### Fixed
- Releasing the same instance twice no longer pushes it into the pool twice
- `ExecuteAll` no longer throws `InvalidOperationException` when an ability releases/spawns instances during execution
- Overloaded `Initialize`/`Execute`/`Cancel` methods on an ability no longer cause `AmbiguousMatchException`
- A class from another namespace with the same `{Name}Ability` name can no longer be picked instead of the real ability; multiple matches are reported
- README: ability example now uses `BaseAbility<TAbilityData>`; fixed `CancelAll` typo

## [1.0.0] - 2026-01-29

### Added
- **Ability Creator Editor Window**: Create abilities from `Tools → Ability Creator`
- **Automatic Class Generation**: Generate AbilityData and Ability logic classes
- **ScriptableObject Creation**: Automatically create ability assets with assigned AbilityName
- **AbilityManager Runtime System**: Centralized ability management with pooling support
- **BaseAbility<T>**: Generic base class for implementing ability logic
- **AbilityData**: ScriptableObject base class for storing ability data
- **Pooling System**: Efficient Spawn/Release mechanism for ability instances
- **Batch Operations**: ExecuteAll and CancelAll methods for managing multiple ability instances
- **Edit Mode Tests**: Tests for class generation and asset creation
- **Play Mode Tests**: Tests for runtime execution, pooling, and cancellation logic
- **Debug Logging**: Built-in logging for ability lifecycle (Initialize, Execute, Cancel)

### Changed
- N/A

### Fixed
- N/A

### Removed
- N/A