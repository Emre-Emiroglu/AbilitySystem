using AbilitySystem.Runtime.Data;
using AbilitySystem.Runtime.Interfaces;
using UnityEngine;
using UnityEngine.Scripting;

namespace AbilitySystem.Runtime.Abilities
{
    /// <summary>
    /// Base class for all ability implementations.
    /// Provides initialization, execution, cancellation flow and the ability context.
    /// </summary>
    /// <typeparam name="TAbilityData">The data type associated with the ability.</typeparam>
    [Preserve]
    public abstract class BaseAbility<TAbilityData> : IAbilityLogic<TAbilityData>, IContextualAbility,
        IAbilityInitializer where TAbilityData : AbilityData
    {
        #region Fields
        protected TAbilityData AbilityData;
        #endregion
        
        #region Properities
        /// <summary>
        /// The current context (caster, target, aim...). Set before Initialize when spawned with a context,
        /// updated by Execute calls that pass a context and reset when the ability is released.
        /// </summary>
        public AbilityContext Context { get; private set; }
        #endregion

        #region Core
        /// <summary>
        /// Initializes the ability with its associated data.
        /// </summary>
        /// <param name="abilityData">The data used for initialization.</param>
        public virtual void Initialize(TAbilityData abilityData)
        {
            AbilityData = abilityData;
            
            LogMessage($"Ability: {AbilityData.AbilityName} Initialized");
        }
        
        /// <summary>
        /// Executes the ability logic.
        /// </summary>
        public virtual void Execute() => LogMessage($"Ability: {AbilityData.AbilityName} Executed");
        
        /// <summary>
        /// Cancels the ability.
        /// </summary>
        public virtual void Cancel() => LogMessage($"Ability: {AbilityData.AbilityName} Canceled");
        #endregion

        #region Executes
        /// <summary>
        /// Replaces the current context and calls <see cref="OnContextChanged"/>.
        /// </summary>
        /// <param name="context">The new context.</param>
        public void SetContext(in AbilityContext context)
        {
            Context = context;
            
            OnContextChanged();
        }
        
        /// <summary>
        /// Called after the context changes (including the reset on release).
        /// </summary>
        protected virtual void OnContextChanged()
        {
        }
        void IAbilityInitializer.InitializeWithData(AbilityData abilityData) => Initialize((TAbilityData)abilityData);
        private static void LogMessage(string message) => Debug.Log(message);
        #endregion
    }
}
