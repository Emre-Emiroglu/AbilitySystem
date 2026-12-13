using AbilitySystem.Runtime.Data;

namespace AbilitySystem.Runtime.Interfaces
{
    /// <summary>
    /// Internal, non-generic initialization hook implemented by BaseAbility.
    /// Lets AbilityManager initialize abilities without reflection (and without relying on
    /// members that managed code stripping could remove).
    /// </summary>
    internal interface IAbilityInitializer
    {
        void InitializeWithData(AbilityData abilityData);
    }
}
