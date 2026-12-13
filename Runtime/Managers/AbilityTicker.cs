using UnityEngine;

namespace AbilitySystem.Runtime.Managers
{
    /// <summary>
    /// Calls <see cref="AbilityManager.TickAll"/> every frame.
    /// Add exactly one to a persistent bootstrap object when you use tickable abilities;
    /// several tickers would tick abilities several times per frame.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("AbilitySystem/Ability Ticker")]
    public sealed class AbilityTicker : MonoBehaviour
    {
        #region Fields
        [Header("Ability Ticker Fields")]
        [SerializeField] private bool useUnscaledTime;
        #endregion

        #region Core
        private void Update() => AbilityManager.TickAll(useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime);
        #endregion
    }
}
