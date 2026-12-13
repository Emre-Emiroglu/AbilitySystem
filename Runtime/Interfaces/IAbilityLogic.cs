using AbilitySystem.Runtime.Data;

namespace AbilitySystem.Runtime.Interfaces
{
    /// <summary>
    /// Interface defining the standard ability lifecycle: initialize, execute, cancel.
    /// Execute and Cancel are inherited from <see cref="IAbility"/>.
    /// </summary>
    /// <typeparam name="TAbilityData">The AbilityData type used by this ability.</typeparam>
    public interface IAbilityLogic<in TAbilityData> : IAbility where TAbilityData : AbilityData
    {
        /// <summary>
        /// Initializes the ability using the provided data.
        /// </summary>
        /// <param name="abilityData">The data used to initialize the ability.</param>
        public void Initialize(TAbilityData abilityData);
    }
}
