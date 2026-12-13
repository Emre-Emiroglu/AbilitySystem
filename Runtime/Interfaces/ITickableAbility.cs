namespace AbilitySystem.Runtime.Interfaces
{
    /// <summary>
    /// An ability that runs over time (buffs, channels, damage over time...).
    /// Active instances are ticked by <see cref="AbilitySystem.Runtime.Managers.AbilityManager.TickAll"/>
    /// (e.g. through an <see cref="AbilitySystem.Runtime.Managers.AbilityTicker"/> component) and are
    /// released automatically once <see cref="IsFinished"/> becomes true.
    /// </summary>
    public interface ITickableAbility : IAbility
    {
        /// <summary>
        /// True when the ability has finished its work and can be released.
        /// </summary>
        public bool IsFinished { get; }
        
        /// <summary>
        /// Advances the ability. Called once per TickAll for every active instance.
        /// </summary>
        /// <param name="deltaTime">Elapsed time in seconds since the previous tick.</param>
        public void Tick(float deltaTime);
    }
}
