using UnityEngine;

namespace AbilitySystem.Runtime.Data
{
    /// <summary>
    /// Runtime information about who uses an ability and on what.
    /// Passed through <see cref="AbilitySystem.Runtime.Managers.AbilityManager"/> Spawn/Execute overloads
    /// and exposed to abilities as <c>Context</c>.
    /// </summary>
    public readonly struct AbilityContext
    {
        #region ReadonlyFields
        /// <summary>
        /// An empty context (no caster, no target, zero vectors, no payload).
        /// </summary>
        public static readonly AbilityContext None = default;
        #endregion

        #region Properities
        /// <summary>
        /// The object using the ability (player, enemy, turret...).
        /// </summary>
        public GameObject Caster { get; }
        
        /// <summary>
        /// The object the ability is aimed at, if any.
        /// </summary>
        public GameObject Target { get; }
        
        /// <summary>
        /// A world position related to the ability (aim point, spawn point...).
        /// </summary>
        public Vector3 Position { get; }
        
        /// <summary>
        /// A world direction related to the ability (aim direction...).
        /// </summary>
        public Vector3 Direction { get; }
        
        /// <summary>
        /// Any extra game-specific data. Cast it to your own type.
        /// </summary>
        public object Payload { get; }

        /// <summary>
        /// True when a caster is set and has not been destroyed.
        /// </summary>
        public bool HasCaster => Caster;
        
        /// <summary>
        /// True when a target is set and has not been destroyed.
        /// </summary>
        public bool HasTarget => Target;
        #endregion

        #region Constructor
        /// <summary>
        /// Creates a new ability context. Every parameter is optional.
        /// </summary>
        /// <param name="caster">The object using the ability.</param>
        /// <param name="target">The object the ability is aimed at.</param>
        /// <param name="position">A world position related to the ability.</param>
        /// <param name="direction">A world direction related to the ability.</param>
        /// <param name="payload">Any extra game-specific data.</param>
        public AbilityContext(GameObject caster = null, GameObject target = null, Vector3 position = default,
            Vector3 direction = default, object payload = null)
        {
            Caster = caster;
            Target = target;
            Position = position;
            Direction = direction;
            Payload = payload;
        }
        #endregion

        #region Executes
        /// <summary>
        /// Returns a copy of this context with a different target.
        /// </summary>
        /// <param name="target">The new target.</param>
        public AbilityContext WithTarget(GameObject target) => new(Caster, target, Position, Direction, Payload);
        
        /// <summary>
        /// Returns a copy of this context with a different position and direction.
        /// </summary>
        /// <param name="position">The new position.</param>
        /// <param name="direction">The new direction.</param>
        public AbilityContext WithAim(Vector3 position, Vector3 direction) =>
            new(Caster, Target, position, direction, Payload);
        #endregion
    }
}
