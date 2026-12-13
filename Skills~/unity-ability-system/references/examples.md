# AbilitySystem examples

Complete, copy-ready examples. Each ability = `{Name}Data` + `{Name}Ability` + an asset in
`Assets/Resources/AbilitySystem/` with `AbilityName = "{Name}"`.

## Contents
- [1. Projectile with cooldown (Fireball)](#1-projectile-with-cooldown-fireball)
- [2. Timed buff with cleanup (SpeedBoost)](#2-timed-buff-with-cleanup-speedboost)
- [3. Passing a caster / context](#3-passing-a-caster--context)
- [4. Gameplay-side usage (input → ability)](#4-gameplay-side-usage-input--ability)

## 1. Projectile with cooldown (Fireball)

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

namespace AbilitySystem.Runtime.Abilities
{
    public sealed class FireballAbility : BaseAbility<FireballData>
    {
        private float _nextReadyTime;

        public Transform Origin { get; set; }      // set by caller after Spawn
        public bool IsReady => Time.time >= _nextReadyTime;

        public override void Initialize(FireballData abilityData)
        {
            base.Initialize(abilityData);

            // Pooled instances keep old state → reset everything per use.
            _nextReadyTime = 0f;
            Origin = null;
        }

        public override void Execute()
        {
            if (!IsReady || Origin == null || AbilityData.ProjectilePrefab == null)
                return;

            base.Execute();

            GameObject projectile = Object.Instantiate(
                AbilityData.ProjectilePrefab, Origin.position, Origin.rotation);

            if (projectile.TryGetComponent(out Rigidbody body))
                body.linearVelocity = Origin.forward * AbilityData.Speed;

            _nextReadyTime = Time.time + AbilityData.Cooldown;
        }

        public override void Cancel()
        {
            base.Cancel();
            Origin = null;
        }
    }
}
```
(`Rigidbody.linearVelocity` is the Unity 6 name; use `velocity` on older versions.)

## 2. Timed buff with cleanup (SpeedBoost)

Abilities are not MonoBehaviours, so they can't run coroutines themselves. Track time and
let the caller tick it, or hand work to a MonoBehaviour. `Cancel` must undo the effect,
because `Release`/`CancelAll` can happen mid-buff.

```csharp
// Data
[CreateAssetMenu(fileName = "SpeedBoostData", menuName = "AbilitySystem/AbilityData/SpeedBoostData")]
public sealed class SpeedBoostData : AbilityData
{
    [SerializeField] private float multiplier = 1.5f;
    [SerializeField] private float duration = 3f;
    public float Multiplier => multiplier;
    public float Duration => duration;
}

// Logic
public sealed class SpeedBoostAbility : BaseAbility<SpeedBoostData>
{
    private IMovable _target;          // the user's own interface
    private float _endTime;
    private bool _active;

    public void SetTarget(IMovable target) => _target = target;   // NOT named Initialize
    public bool IsFinished => _active && Time.time >= _endTime;

    public override void Initialize(SpeedBoostData abilityData)
    {
        base.Initialize(abilityData);
        _target = null;
        _active = false;
    }

    public override void Execute()
    {
        if (_target == null || _active) return;
        base.Execute();
        _target.SpeedMultiplier *= AbilityData.Multiplier;
        _endTime = Time.time + AbilityData.Duration;
        _active = true;
    }

    public override void Cancel()
    {
        base.Cancel();
        if (_active && _target != null)
            _target.SpeedMultiplier /= AbilityData.Multiplier;
        _active = false;
        _target = null;
    }
}
```

Caller (MonoBehaviour) releases it when finished — outside of any `ExecuteAll` loop:
```csharp
if (_boost is SpeedBoostAbility b && b.IsFinished)
{
    AbilityManager.Release(_boost);
    _boost = null;
}
```

## 3. Passing a caster / context

`Spawn` only passes the data asset. To give an ability runtime context, expose a setter with
a name other than `Initialize`/`Execute`/`Cancel`, and call it after `Spawn`:

```csharp
object handle = AbilityManager.Spawn("Fireball");
if (handle is FireballAbility fireball)
    fireball.Origin = muzzle;
AbilityManager.Execute(handle);
```

Typed access requires the caller to compile in the same assembly as the ability
(`Assembly-CSharp` by default) — see the asmdef note in `api.md`.

## 4. Gameplay-side usage (input → ability)

```csharp
using AbilitySystem.Runtime.Abilities;
using AbilitySystem.Runtime.Managers;
using UnityEngine;

public sealed class PlayerAbilities : MonoBehaviour
{
    [SerializeField] private Transform muzzle;
    private object _fireball;

    private void Awake()
    {
        // Prefer calling this once in a bootstrap; shown here for completeness.
        AbilityManager.InitializeManager();
    }

    private void OnEnable()
    {
        _fireball = AbilityManager.Spawn("Fireball");
        if (_fireball is FireballAbility f) f.Origin = muzzle;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Q))
            AbilityManager.Execute(_fireball);   // cooldown handled inside the ability
    }

    private void OnDisable()
    {
        AbilityManager.Release(_fireball);      // Cancel() + back to pool, exactly once
        _fireball = null;
    }
}
```
