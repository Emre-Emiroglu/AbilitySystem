using AbilitySystem.Runtime.Data;

namespace AbilitySystem.Runtime.Interfaces
{
    /// <summary>
    /// An ability that receives an <see cref="AbilityContext"/> (caster, target, aim...).
    /// <see cref="AbilitySystem.Runtime.Abilities.BaseAbility{TAbilityData}"/> implements it for every ability.
    /// </summary>
    public interface IContextualAbility : IAbility
    {
        /// <summary>
        /// The context set by the last Spawn or Execute call that provided one.
        /// Reset to <see cref="AbilityContext.None"/> when the ability is released.
        /// </summary>
        public AbilityContext Context { get; }
        
        /// <summary>
        /// Replaces the current context.
        /// </summary>
        /// <param name="context">The new context.</param>
        public void SetContext(in AbilityContext context);
    }
}
