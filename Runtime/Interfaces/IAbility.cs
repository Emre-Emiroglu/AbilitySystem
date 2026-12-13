namespace AbilitySystem.Runtime.Interfaces
{
    /// <summary>
    /// Non-generic part of the ability lifecycle.
    /// Lets <see cref="AbilitySystem.Runtime.Managers.AbilityManager"/> execute and cancel abilities
    /// without reflection, regardless of their data type.
    /// </summary>
    public interface IAbility
    {
        /// <summary>
        /// Executes the ability logic.
        /// </summary>
        public void Execute();
        
        /// <summary>
        /// Cancels the ability logic.
        /// </summary>
        public void Cancel();
    }
}
