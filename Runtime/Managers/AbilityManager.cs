using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using AbilitySystem.Runtime.Data;
using AbilitySystem.Runtime.Interfaces;
using UnityEngine;

namespace AbilitySystem.Runtime.Managers
{
    /// <summary>
    /// Manages to load, spawning, executing and pooling ability instances at runtime.
    /// 
    /// This manager:
    /// - Loads all AbilityData assets from Resources.
    /// - Automatically detects all ability classes derived from BaseAbility&lt;&gt;
    /// - Supports pooling of multiple instances per ability.
    /// - Allows execution and cancellation of specific or all active instances.
    /// 
    /// Designed to be fully dynamic and independent of gameplay code.
    /// </summary>
    public static class AbilityManager
    {
        #region Constants
        private const string ResourcesAbilityDataFolder = "AbilitySystem";
        private const string AbilityClassSuffix = "Ability";
        #endregion
        
        #region Types
        private sealed class AbilityTypeInfo
        {
            public Type Type;
            public MethodInfo Initialize;
        }
        #endregion
        
        #region Data Maps
        private static readonly Dictionary<string, AbilityData> DataMap = new();
        private static readonly Dictionary<string, Stack<IAbility>> DeActiveAbilityInstanceMap = new();
        private static readonly Dictionary<string, HashSet<IAbility>> ActiveAbilityInstanceMap = new();
        private static readonly Dictionary<IAbility, string> InstanceAbilityNameMap = new();
        private static readonly Dictionary<string, AbilityTypeInfo> AbilityTypeCache = new();
        #endregion
        
        #region Executes
        /// <summary>
        /// Initializes the AbilityManager by loading AbilityData assets and preparing instance containers.
        /// Call this once at game startup before using any ability logic.
        /// Calling it again clears all pools; previously spawned instances are no longer tracked.
        /// </summary>
        public static void InitializeManager()
        {
            Debug.Log("<color=yellow>[AbilityManager] Initializing...</color>");

            LoadAllAbilityData();
            
            PrepareDictionaries();

            Debug.Log("<color=green>[AbilityManager] Ready.</color>");
        }
        private static void LoadAllAbilityData()
        {
            DataMap.Clear();

            AbilityData[] allData = Resources.LoadAll<AbilityData>(ResourcesAbilityDataFolder);

            foreach (AbilityData data in allData)
            {
                if (string.IsNullOrWhiteSpace(data.AbilityName))
                {
                    Debug.LogWarning($"[AbilityManager] Skipped AbilityData with empty AbilityName → {data.name}");
                    
                    continue;
                }

                if (DataMap.TryGetValue(data.AbilityName, out AbilityData existing))
                    Debug.LogWarning(
                        $"[AbilityManager] Duplicate AbilityName '{data.AbilityName}' → {existing.name} is overridden by {data.name}");

                DataMap[data.AbilityName] = data;
            }

            Debug.Log($"[AbilityManager] Loaded {DataMap.Count} AbilityData assets.");
        }
        private static void PrepareDictionaries()
        {
            DeActiveAbilityInstanceMap.Clear();
            
            ActiveAbilityInstanceMap.Clear();
            
            InstanceAbilityNameMap.Clear();
            
            AbilityTypeCache.Clear();

            foreach (string ability in DataMap.Keys)
            {
                DeActiveAbilityInstanceMap[ability] = new Stack<IAbility>(8);
                
                ActiveAbilityInstanceMap[ability] = new HashSet<IAbility>();
            }
        }

        /// <summary>
        /// Spawns a new ability instance.  
        /// If a pooled instance exists, it is reused.  
        /// Otherwise, a new instance is created via reflection.
        /// Initialize is called with the ability's data in both cases.
        /// </summary>
        /// <param name="abilityName">The name of the ability to spawn.</param>
        /// <returns>The spawned ability instance, or null if spawning fails.</returns>
        public static object Spawn(string abilityName)
        {
            if (string.IsNullOrWhiteSpace(abilityName) || !DataMap.TryGetValue(abilityName, out AbilityData data))
            {
                Debug.LogError($"[AbilityManager] No AbilityData found for {abilityName}");
                
                return null;
            }

            AbilityTypeInfo typeInfo = GetAbilityTypeInfo(abilityName, data);

            if (typeInfo == null)
                return null;

            IAbility instance;

            if (DeActiveAbilityInstanceMap[abilityName].Count > 0)
                instance = DeActiveAbilityInstanceMap[abilityName].Pop();
            else
            {
                instance = (IAbility)Activator.CreateInstance(typeInfo.Type);
                
                InstanceAbilityNameMap[instance] = abilityName;
            }

            try
            {
                typeInfo.Initialize.Invoke(instance, new object[] { data });
            }
            catch (TargetInvocationException exception) when (exception.InnerException != null)
            {
                DeActiveAbilityInstanceMap[abilityName].Push(instance);
                
                ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            }

            ActiveAbilityInstanceMap[abilityName].Add(instance);

            return instance;
        }
        
        /// <summary>
        /// Releases an active ability instance back into the pool.
        /// Cancel is called on it, then it becomes available for the next Spawn.
        /// Releasing an instance that is not active (e.g. already released) is ignored with a warning.
        /// </summary>
        /// <param name="instance">The ability instance to release.</param>
        public static void Release(object instance)
        {
            if (instance == null)
                return;

            if (!TryGetTrackedAbility(instance, out IAbility ability, out string abilityName))
            {
                Debug.LogWarning($"[AbilityManager] Tried to release unknown ability → {instance.GetType().Name}");
                
                return;
            }

            if (!ActiveAbilityInstanceMap[abilityName].Remove(ability))
            {
                Debug.LogWarning(
                    $"[AbilityManager] Tried to release an inactive (already released) instance of {abilityName}. Ignored.");
                
                return;
            }

            try
            {
                ability.Cancel();
            }
            finally
            {
                DeActiveAbilityInstanceMap[abilityName].Push(ability);
            }
        }
        
        /// <summary>
        /// Cancels and releases all active instances of the specified ability.
        /// </summary>
        /// <param name="abilityName">The ability to cancel all instances for.</param>
        public static void CancelAll(string abilityName)
        {
            if (abilityName == null ||
                !ActiveAbilityInstanceMap.TryGetValue(abilityName, out HashSet<IAbility> activeAbilityInstances))
                return;

            IAbility[] snapshot = activeAbilityInstances.ToArray();

            foreach (IAbility instance in snapshot)
                Release(instance);
        }
        
        /// <summary>
        /// Executes a single active ability instance.
        /// Instances that are not active (released or never spawned by the manager) are ignored with a warning.
        /// </summary>
        /// <param name="instance">The ability of instance to execute.</param>
        public static void Execute(object instance)
        {
            if (instance == null)
                return;

            if (!TryGetTrackedAbility(instance, out IAbility ability, out string abilityName))
            {
                Debug.LogWarning($"[AbilityManager] Tried to execute unknown ability → {instance.GetType().Name}");
                
                return;
            }

            if (!ActiveAbilityInstanceMap[abilityName].Contains(ability))
            {
                Debug.LogWarning(
                    $"[AbilityManager] Tried to execute an inactive (released) instance of {abilityName}. Ignored.");
                
                return;
            }

            ability.Execute();
        }
        
        /// <summary>
        /// Executes all active instances of the specified ability.
        /// Instances may safely spawn, release or cancel abilities (including themselves) while executing;
        /// instances released during the loop are skipped, instances spawned during it are not executed.
        /// </summary>
        /// <param name="abilityName">The ability to execute all active instances for.</param>
        public static void ExecuteAll(string abilityName)
        {
            if (abilityName == null ||
                !ActiveAbilityInstanceMap.TryGetValue(abilityName, out HashSet<IAbility> activeAbilityInstances))
                return;

            IAbility[] snapshot = activeAbilityInstances.ToArray();

            foreach (IAbility instance in snapshot)
                if (activeAbilityInstances.Contains(instance))
                    instance.Execute();
        }
        private static bool TryGetTrackedAbility(object instance, out IAbility ability, out string abilityName)
        {
            abilityName = null;
            ability = instance as IAbility;

            return ability != null && InstanceAbilityNameMap.TryGetValue(ability, out abilityName);
        }
        private static AbilityTypeInfo GetAbilityTypeInfo(string abilityName, AbilityData data)
        {
            if (AbilityTypeCache.TryGetValue(abilityName, out AbilityTypeInfo cached))
                return cached;

            AbilityTypeInfo typeInfo = FindAbilityType(abilityName, data);

            if (typeInfo != null)
                AbilityTypeCache[abilityName] = typeInfo;

            return typeInfo;
        }
        private static AbilityTypeInfo FindAbilityType(string abilityName, AbilityData data)
        {
            string expected = abilityName + AbilityClassSuffix;

            Type[] namedTypes = AppDomain.CurrentDomain.GetAssemblies().SelectMany(a =>
            {
                try
                {
                    return a.GetTypes();
                }
                catch (ReflectionTypeLoadException exception)
                {
                    return exception.Types.Where(t => t != null).ToArray();
                }
                catch
                {
                    return Array.Empty<Type>();
                }
            }).Where(t => t.Name == expected).ToArray();

            List<AbilityTypeInfo> candidates = new();

            foreach (Type type in namedTypes)
            {
                if (!type.IsClass || type.IsAbstract || type.ContainsGenericParameters ||
                    type.GetConstructor(Type.EmptyTypes) == null)
                    continue;

                Type logicInterface = type.GetInterfaces().FirstOrDefault(i =>
                    i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IAbilityLogic<>) &&
                    i.GetGenericArguments()[0].IsInstanceOfType(data));

                if (logicInterface == null)
                    continue;

                candidates.Add(new AbilityTypeInfo
                {
                    Type = type,
                    Initialize = logicInterface.GetMethod(nameof(IAbilityLogic<AbilityData>.Initialize))
                });
            }

            if (candidates.Count == 1)
                return candidates[0];

            if (candidates.Count > 1)
            {
                Debug.LogError(
                    $"[AbilityManager] Multiple Ability classes match {abilityName}: " +
                    $"{string.Join(", ", candidates.Select(c => c.Type.FullName))}. Rename or remove the duplicates.");
                
                return null;
            }

            if (namedTypes.Length > 0)
                Debug.LogError(
                    $"[AbilityManager] Found {string.Join(", ", namedTypes.Select(t => t.FullName))} for {abilityName}, " +
                    $"but it must be a non-abstract class with a public parameterless constructor " +
                    $"implementing IAbilityLogic<{data.GetType().Name}> (e.g. BaseAbility<{data.GetType().Name}>).");
            else
                Debug.LogError($"[AbilityManager] No Ability class found for {abilityName}");

            return null;
        }
        #endregion
    }
}
