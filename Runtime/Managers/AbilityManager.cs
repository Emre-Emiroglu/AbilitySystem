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
    /// Manages to load, spawning, executing, ticking and pooling ability instances at runtime.
    /// 
    /// This manager:
    /// - Loads all AbilityData assets from Resources.
    /// - Automatically detects all ability classes derived from BaseAbility&lt;&gt;
    /// - Supports pooling of multiple instances per ability.
    /// - Allows execution and cancellation of specific or all active instances.
    /// - Passes an AbilityContext (caster, target, aim) to abilities.
    /// - Ticks ITickableAbility instances and releases them when they finish.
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
            public bool IsTickable;
        }
        #endregion
        
        #region Data Maps
        private static readonly Dictionary<string, AbilityData> DataMap = new();
        private static readonly Dictionary<string, Stack<IAbility>> DeActiveAbilityInstanceMap = new();
        private static readonly Dictionary<string, HashSet<IAbility>> ActiveAbilityInstanceMap = new();
        private static readonly Dictionary<IAbility, string> InstanceAbilityNameMap = new();
        private static readonly Dictionary<string, AbilityTypeInfo> AbilityTypeCache = new();
        private static readonly HashSet<string> TickableAbilityNames = new();
        private static readonly List<ITickableAbility> TickBuffer = new();
        #endregion
        
        #region Fields
        private static bool _isTicking;
        #endregion
        
        #region Properities
        /// <summary>
        /// True after <see cref="InitializeManager"/> has run (reset when entering Play Mode).
        /// </summary>
        public static bool IsInitialized { get; private set; }
        
        /// <summary>
        /// When true (default), <see cref="TickAll"/> releases tickable abilities whose IsFinished is true.
        /// </summary>
        public static bool AutoReleaseFinished { get; set; } = true;
        #endregion
        
        #region Core
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            DataMap.Clear();
            
            ClearInstanceState();
            
            IsInitialized = false;
            
            AutoReleaseFinished = true;
        }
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
            
            IsInitialized = true;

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
            ClearInstanceState();

            foreach (string ability in DataMap.Keys)
            {
                DeActiveAbilityInstanceMap[ability] = new Stack<IAbility>(8);
                
                ActiveAbilityInstanceMap[ability] = new HashSet<IAbility>();
            }
        }
        private static void ClearInstanceState()
        {
            DeActiveAbilityInstanceMap.Clear();
            
            ActiveAbilityInstanceMap.Clear();
            
            InstanceAbilityNameMap.Clear();
            
            AbilityTypeCache.Clear();
            
            TickableAbilityNames.Clear();
            
            TickBuffer.Clear();
            
            _isTicking = false;
        }

        /// <summary>
        /// Spawns a new ability instance with an empty context.
        /// If a pooled instance exists, it is reused.  
        /// Otherwise, a new instance is created via reflection.
        /// Initialize is called with the ability's data in both cases.
        /// </summary>
        /// <param name="abilityName">The name of the ability to spawn.</param>
        /// <returns>The spawned ability instance, or null if spawning fails.</returns>
        public static object Spawn(string abilityName) => Spawn(abilityName, AbilityContext.None);
        
        /// <summary>
        /// Spawns a new ability instance with the given context.
        /// The context is set before Initialize, so the ability can use it there already.
        /// </summary>
        /// <param name="abilityName">The name of the ability to spawn.</param>
        /// <param name="context">Caster, target and aim information for the ability.</param>
        /// <returns>The spawned ability instance, or null if spawning fails.</returns>
        public static object Spawn(string abilityName, in AbilityContext context)
        {
            if (!IsInitialized)
            {
                Debug.LogError(
                    $"[AbilityManager] Cannot spawn {abilityName}: AbilityManager is not initialized. Call InitializeManager() first.");
                
                return null;
            }
            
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
                if (instance is IContextualAbility contextual)
                    contextual.SetContext(context);
                
                InitializeInstance(instance, typeInfo, data);
            }
            catch
            {
                if (instance is IContextualAbility contextual)
                    contextual.SetContext(AbilityContext.None);
                
                DeActiveAbilityInstanceMap[abilityName].Push(instance);
                
                throw;
            }

            ActiveAbilityInstanceMap[abilityName].Add(instance);

            return instance;
        }
        private static void InitializeInstance(IAbility instance, AbilityTypeInfo typeInfo, AbilityData data)
        {
            if (instance is IAbilityInitializer initializer)
            {
                initializer.InitializeWithData(data);
                
                return;
            }

            try
            {
                typeInfo.Initialize.Invoke(instance, new object[] { data });
            }
            catch (TargetInvocationException exception) when (exception.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            }
        }
        
        /// <summary>
        /// Releases an active ability instance back into the pool.
        /// Cancel is called on it, its context is reset, then it becomes available for the next Spawn.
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
                if (ability is IContextualAbility contextual)
                    contextual.SetContext(AbilityContext.None);
                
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
        /// Executes a single active ability instance with its current context.
        /// Instances that are not active (released or never spawned by the manager) are ignored with a warning.
        /// </summary>
        /// <param name="instance">The ability of instance to execute.</param>
        public static void Execute(object instance)
        {
            if (TryGetActiveAbility(instance, "execute", out IAbility ability))
                ability.Execute();
        }
        
        /// <summary>
        /// Sets the context of a single active ability instance, then executes it.
        /// </summary>
        /// <param name="instance">The ability of instance to execute.</param>
        /// <param name="context">Caster, target and aim information for this execution.</param>
        public static void Execute(object instance, in AbilityContext context)
        {
            if (!TryGetActiveAbility(instance, "execute", out IAbility ability))
                return;

            SetContextOrWarn(ability, context);
            
            ability.Execute();
        }
        
        /// <summary>
        /// Executes all active instances of the specified ability with their current context.
        /// Instances may safely spawn, release or cancel abilities (including themselves) while executing;
        /// instances released during the loop are skipped, instances spawned during it are not executed.
        /// </summary>
        /// <param name="abilityName">The ability to execute all active instances for.</param>
        public static void ExecuteAll(string abilityName) => ExecuteAllInternal(abilityName, false, AbilityContext.None);
        
        /// <summary>
        /// Sets the context of all active instances of the specified ability, then executes them.
        /// </summary>
        /// <param name="abilityName">The ability to execute all active instances for.</param>
        /// <param name="context">Caster, target and aim information for this execution.</param>
        public static void ExecuteAll(string abilityName, in AbilityContext context) =>
            ExecuteAllInternal(abilityName, true, context);
        private static void ExecuteAllInternal(string abilityName, bool hasContext, in AbilityContext context)
        {
            if (abilityName == null ||
                !ActiveAbilityInstanceMap.TryGetValue(abilityName, out HashSet<IAbility> activeAbilityInstances))
                return;

            IAbility[] snapshot = activeAbilityInstances.ToArray();

            foreach (IAbility instance in snapshot)
            {
                if (!activeAbilityInstances.Contains(instance))
                    continue;
                
                if (hasContext)
                    SetContextOrWarn(instance, context);
                
                instance.Execute();
            }
        }
        
        /// <summary>
        /// Ticks every active <see cref="ITickableAbility"/> instance and, when <see cref="AutoReleaseFinished"/>
        /// is true, releases the ones that report IsFinished after their tick.
        /// Call it once per frame (or add an <see cref="AbilityTicker"/> component, which does it for you).
        /// </summary>
        /// <param name="deltaTime">Elapsed time in seconds since the previous tick.</param>
        public static void TickAll(float deltaTime)
        {
            if (_isTicking)
            {
                Debug.LogWarning("[AbilityManager] TickAll was called from inside a tick. Ignored.");
                
                return;
            }

            if (TickableAbilityNames.Count == 0)
                return;

            _isTicking = true;

            try
            {
                TickBuffer.Clear();

                foreach (string abilityName in TickableAbilityNames)
                foreach (IAbility instance in ActiveAbilityInstanceMap[abilityName])
                    if (instance is ITickableAbility tickable)
                        TickBuffer.Add(tickable);

                foreach (ITickableAbility tickable in TickBuffer)
                {
                    if (!IsActive(tickable))
                        continue;

                    tickable.Tick(deltaTime);

                    if (AutoReleaseFinished && tickable.IsFinished && IsActive(tickable))
                        Release(tickable);
                }
            }
            finally
            {
                TickBuffer.Clear();
                
                _isTicking = false;
            }
        }
        
        /// <summary>
        /// Returns true if the instance was spawned by the manager and has not been released yet.
        /// Use it to check handles of abilities that may have been released automatically (TickAll) or by CancelAll.
        /// </summary>
        /// <param name="instance">The ability instance to check.</param>
        public static bool IsActive(object instance) =>
            TryGetTrackedAbility(instance, out IAbility ability, out string abilityName) &&
            ActiveAbilityInstanceMap[abilityName].Contains(ability);
        private static bool TryGetTrackedAbility(object instance, out IAbility ability, out string abilityName)
        {
            abilityName = null;
            ability = instance as IAbility;

            return ability != null && InstanceAbilityNameMap.TryGetValue(ability, out abilityName);
        }
        private static bool TryGetActiveAbility(object instance, string action, out IAbility ability)
        {
            ability = null;
            
            if (instance == null)
                return false;

            if (!TryGetTrackedAbility(instance, out ability, out string abilityName))
            {
                Debug.LogWarning($"[AbilityManager] Tried to {action} unknown ability → {instance.GetType().Name}");
                
                return false;
            }

            if (ActiveAbilityInstanceMap[abilityName].Contains(ability))
                return true;
            
            Debug.LogWarning(
                $"[AbilityManager] Tried to {action} an inactive (released) instance of {abilityName}. Ignored.");
                
            return false;
        }
        private static void SetContextOrWarn(IAbility ability, in AbilityContext context)
        {
            if (ability is IContextualAbility contextual)
                contextual.SetContext(context);
            else
                Debug.LogWarning(
                    $"[AbilityManager] {ability.GetType().Name} does not implement IContextualAbility; context ignored.");
        }
        private static AbilityTypeInfo GetAbilityTypeInfo(string abilityName, AbilityData data)
        {
            if (AbilityTypeCache.TryGetValue(abilityName, out AbilityTypeInfo cached))
                return cached;

            AbilityTypeInfo typeInfo = FindAbilityType(abilityName, data);

            if (typeInfo == null)
                return null;
            
            AbilityTypeCache[abilityName] = typeInfo;

            if (typeInfo.IsTickable)
                TickableAbilityNames.Add(abilityName);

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
                    Initialize = logicInterface.GetMethod(nameof(IAbilityLogic<AbilityData>.Initialize)),
                    IsTickable = typeof(ITickableAbility).IsAssignableFrom(type)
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
