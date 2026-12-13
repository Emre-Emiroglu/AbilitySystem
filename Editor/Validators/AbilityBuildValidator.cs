using System;
using System.Linq;
using AbilitySystem.Runtime.Interfaces;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Scripting;

namespace AbilitySystem.Editor.Validators
{
    /// <summary>
    /// Warns before a build about ability classes that managed code stripping could remove.
    /// Ability classes are only created through reflection, so they need the [Preserve] attribute
    /// to be safe in IL2CPP / stripped builds.
    /// </summary>
    public sealed class AbilityBuildValidator : IPreprocessBuildWithReport
    {
        #region Properities
        public int callbackOrder => 0;
        #endregion

        #region Core
        public void OnPreprocessBuild(BuildReport report) => ValidateAbilities();
        #endregion

        #region Executes
        [MenuItem("Tools/AbilitySystem/Validate Abilities")]
        private static void ValidateAbilitiesMenu() => ValidateAbilities();
        
        /// <summary>
        /// Logs a warning listing ability classes without the [Preserve] attribute.
        /// </summary>
        /// <returns>The full names of the ability classes missing [Preserve].</returns>
        public static string[] ValidateAbilities()
        {
            string[] missing = TypeCache.GetTypesDerivedFrom<IAbility>()
                .Where(IsConcreteAbility)
                .Where(t => !t.IsDefined(typeof(PreserveAttribute), false))
                .Select(t => t.FullName)
                .OrderBy(n => n)
                .ToArray();

            if (missing.Length == 0)
            {
                Debug.Log("[AbilityBuildValidator] ✔ All ability classes are marked with [Preserve].");
                
                return missing;
            }

            Debug.LogWarning(
                "[AbilityBuildValidator] These ability classes are missing [UnityEngine.Scripting.Preserve] and may be " +
                "removed by managed code stripping (\"No Ability class found\" in builds): " +
                string.Join(", ", missing));

            return missing;
        }
        private static bool IsConcreteAbility(Type type) =>
            type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters;
        #endregion
    }
}
