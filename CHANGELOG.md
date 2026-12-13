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