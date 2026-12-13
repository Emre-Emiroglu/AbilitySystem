# AbilitySystem examples

Complete, copy-ready examples (package 1.2.0+). Each ability = `{Name}Data` + `{Name}Ability` +
an asset in `Assets/Resources/AbilitySystem/` with `AbilityName = "{Name}"`.

## Contents
- [1. Projectile with cooldown (Fireball) — uses Context](#1-projectile-with-cooldown-fireball--uses-context)
- [2. Timed buff (SpeedBoost) — ITickableAbility](#2-timed-buff-speedboost--itickableability)
- [3. Damage over time on a target (Burn)](#3-damage-over-time-on-a-target-burn)
- [4. Gameplay-side usage (bootstrap + input)](#4-gameplay-side-usage-bootstrap--input)

## 1. Projectile with cooldown (Fireball) — uses Context

`Assets/AbilitySystem/Runtime/Data/FireballData.cs`
```csharp
using UnityEngine;

namespace AbilitySystem.Runtime.Data
{
    [CreateAssetMenu(fileName = "FireballData", menuName = "AbilitySystem/AbilityData/FireballData")]
    public sealed class FireballData : AbilityData
    {
        [Header("Fireball")]
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField, Min(0f)] private float speed = 15f;
        [SerializeField, Min(0f)] private float damage = 25f;
        [SerializeField, Min(0f)] private float cooldown = 1.5f;

        public GameObject ProjectilePrefab => projectilePrefab;
        public float Speed => speed;
        public float Damage => damage;
        public float Cooldown => cooldown;
    }
}
```

`Assets/AbilitySystem/Runtime/Abilities/FireballAbility.cs`
```csharp
using AbilitySystem.Runtime.Data;
using UnityEngine;
using UnityEngine.Scripting;

namespace AbilitySystem.Runtime.Abilities
{
    [Preserve]
    public sealed class FireballAbility : BaseAbility<FireballData>
    {
        private float _nextReadyTime;

        public bool IsReady => Time.time >= _nextReadyTime;

        public override void Initialize(FireballData abilityData)
        {
            base.Initialize(abilityData);

            // Pooled instances keep old state → reset everything per use.
            _nextReadyTime = 0f;
        }

        public override void Execute()
        {
            if (!IsReady || !Context.HasCaster || AbilityData.ProjectilePrefab == null)
                return;

            base.Execute();

            Transform caster = Context.Caster.transform;

            // Aim: explicit direction from the context, else the caster's forward.
            Vector3 direction = Context.Direction != Vector3.zero ? Context.Direction.normalized : caster.forward;
            Vector3 origin = Context.Position != Vector3.zero ? Context.Position : caster.position;

            GameObject projectile = Object.Instantiate(
                AbilityData.ProjectilePrefab, origin, Quaternion.LookRotation(direction));

            if (projectile.TryGetComponent(out Rigidbody body))
                body.linearVelocity = direction * AbilityData.Speed;

            _nextReadyTime = Time.time + AbilityData.Cooldown;
        }
    }
}
```
(`Rigidbody.linearVelocity` is the Unity 6 name; use `velocity` on older versions.)

Not tickable on purpose: it is a long-lived "slot" ability the player keeps and executes many
times. `Position`/`Direction` default to zero, hence the fallbacks.

## 2. Timed buff (SpeedBoost) — ITickableAbility

The manager ticks it and **releases it automatically** when `IsFinished` becomes true, and
`Cancel` undoes the effect — so the effect is removed whether the buff expires, is released
manually or is cancelled with `CancelAll`.

```csharp
using UnityEngine;

namespace AbilitySystem.Runtime.Data
{
    [CreateAssetMenu(fileName = "SpeedBoostData", menuName = "AbilitySystem/AbilityData/SpeedBoostData")]
    public sealed class SpeedBoostData : AbilityData
    {
        [SerializeField] private float multiplier = 1.5f;
        [SerializeField] private float duration = 3f;
        public float Multiplier => multiplier;
        public float Duration => duration;
    }
}
```

```csharp
using AbilitySystem.Runtime.Data;
using AbilitySystem.Runtime.Interfaces;
using UnityEngine.Scripting;

namespace AbilitySystem.Runtime.Abilities
{
    [Preserve]
    public sealed class SpeedBoostAbility : BaseAbility<SpeedBoostData>, ITickableAbility
    {
        private IMovable _target;      // the user's own component interface
        private float _remaining;
        private bool _executed;
        private bool _applied;

        // Not finished before Execute; afterwards finished when the time is up
        // (immediately if it could not be applied, so it never lingers in the active set).
        public bool IsFinished => _executed && _remaining <= 0f;

        public override void Initialize(SpeedBoostData abilityData)
        {
            base.Initialize(abilityData);
            _remaining = 0f;
            _executed = false;
            _applied = false;
            _target = null;
        }

        public override void Execute()
        {
            if (_executed)
                return;

            _executed = true;

            if (!Context.HasCaster || !Context.Caster.TryGetComponent(out _target))
                return;   // IsFinished is now true → auto-released on the next tick

            base.Execute();
            _target.SpeedMultiplier *= AbilityData.Multiplier;
            _remaining = AbilityData.Duration;
            _applied = true;
        }

        public void Tick(float deltaTime)
        {
            if (_applied)
                _remaining -= deltaTime;
        }

        public override void Cancel()
        {
            base.Cancel();
            if (_applied && _target != null)
                _target.SpeedMultiplier /= AbilityData.Multiplier;
            _applied = false;
            _target = null;
        }
    }
}
```

Usage — fire and forget:
```csharp
object boost = AbilityManager.Spawn("SpeedBoost", new AbilityContext(caster: gameObject));
AbilityManager.Execute(boost);   // applies; TickAll counts down and auto-releases → Cancel() reverts
```

Note `IsFinished` checks `_executed`: a spawned but not yet executed boost is *not* finished, so
it is not auto-released before `Execute`; a boost that could not be applied finishes at once. (`TryGetComponent` with an interface type works.)

## 3. Damage over time on a target (Burn)

Uses `Context.Target`, starts in `Initialize` (runs as soon as it is spawned) and stops early
if the target is destroyed.

```csharp
[Preserve]
public sealed class BurnAbility : BaseAbility<BurnData>, ITickableAbility
{
    private float _remaining;
    private float _tickTimer;

    public bool IsFinished => _remaining <= 0f || !Context.HasTarget;

    public override void Initialize(BurnData abilityData)
    {
        base.Initialize(abilityData);
        _remaining = AbilityData.Duration;
        _tickTimer = 0f;
    }

    public void Tick(float deltaTime)
    {
        _remaining -= deltaTime;
        _tickTimer += deltaTime;

        if (_tickTimer < AbilityData.Interval || !Context.HasTarget)
            return;

        _tickTimer -= AbilityData.Interval;
        if (Context.Target.TryGetComponent(out IDamageable damageable))   // user's interface
            damageable.TakeDamage(AbilityData.DamagePerTick, Context.Caster);
    }
}
```

```csharp
// e.g. when a fire projectile hits:
AbilityManager.Spawn("Burn", new AbilityContext(caster: shooter, target: hitObject));
```

## 4. Gameplay-side usage (bootstrap + input)

```csharp
using AbilitySystem.Runtime.Data;
using AbilitySystem.Runtime.Managers;
using UnityEngine;

// Once per game, on a persistent object.
public sealed class GameBootstrap : MonoBehaviour
{
    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        AbilityManager.InitializeManager();
        gameObject.AddComponent<AbilityTicker>();   // or add it in the Inspector — only one!
    }
}

public sealed class PlayerAbilities : MonoBehaviour
{
    [SerializeField] private Transform muzzle;
    private object _fireball;

    private void OnEnable() =>
        _fireball = AbilityManager.Spawn("Fireball", new AbilityContext(caster: gameObject));

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Q))
            AbilityManager.Execute(_fireball,
                new AbilityContext(caster: gameObject).WithAim(muzzle.position, muzzle.forward));

        if (Input.GetKeyDown(KeyCode.E))
            AbilityManager.Execute(AbilityManager.Spawn("SpeedBoost", new AbilityContext(caster: gameObject)));
    }

    private void OnDisable()
    {
        if (AbilityManager.IsActive(_fireball))
            AbilityManager.Release(_fireball);   // Cancel() + context reset + back to pool
        _fireball = null;
    }
}
```
