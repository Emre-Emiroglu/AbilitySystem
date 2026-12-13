using System.Text.RegularExpressions;
using AbilitySystem.Runtime.Data;
using AbilitySystem.Runtime.Interfaces;
using AbilitySystem.Runtime.Managers;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AbilitySystem.Tests.PlayMode
{
    public sealed class PlayModeTests
    {
        #region Constants
        private const string TestAbility = "TestAbility";
        private const string SoPath = "AbilitySystem/TestAbilityData";
        #endregion
        
        #region Setup
        [SetUp]
        public void Setup()
        {
            AbilityManager.InitializeManager();

            Assert.NotNull(Resources.Load<AbilityData>(SoPath),
                "AbilityData must exist in Resources for PlayMode tests.");
        }
        #endregion

        #region Tests
        [Test]
        public void Spawn_ReturnsNewInstance_WhenPoolEmpty()
        {
            object instance = AbilityManager.Spawn(TestAbility);

            Assert.NotNull(instance, "Spawn should return a valid instance on first request.");
        }
        [Test]
        public void Release_MovesInstanceToPool()
        {
            object instance = AbilityManager.Spawn(TestAbility);

            AbilityManager.Release(instance);

            object instance2 = AbilityManager.Spawn(TestAbility);

            Assert.AreSame(instance, instance2, "Instance should be the same after Release.");
        }
        [Test]
        public void CancelAll_CancelsEveryActiveInstance()
        {
            AbilityManager.Spawn(TestAbility);
            AbilityManager.Spawn(TestAbility);

            LogAssert.Expect(LogType.Log, $"Ability: {TestAbility} Canceled");
            LogAssert.Expect(LogType.Log, $"Ability: {TestAbility} Canceled");

            AbilityManager.CancelAll(TestAbility);
        }
        [Test]
        public void Execute_CallsAbilityExecute()
        {
            object instance = AbilityManager.Spawn(TestAbility);

            LogAssert.Expect(LogType.Log, $"Ability: {TestAbility} Executed");

            AbilityManager.Execute(instance);
        }
        [Test]
        public void ExecuteAll_ExecutesEveryActiveInstance()
        {
            AbilityManager.Spawn(TestAbility);
            AbilityManager.Spawn(TestAbility);

            LogAssert.Expect(LogType.Log, $"Ability: {TestAbility} Executed");
            LogAssert.Expect(LogType.Log, $"Ability: {TestAbility} Executed");

            AbilityManager.ExecuteAll(TestAbility);
        }
        [Test]
        public void Release_Twice_IsIgnored_AndDoesNotDuplicatePool()
        {
            object instance = AbilityManager.Spawn(TestAbility);

            AbilityManager.Release(instance);

            LogAssert.Expect(LogType.Warning, new Regex("inactive"));

            AbilityManager.Release(instance);

            object first = AbilityManager.Spawn(TestAbility);
            object second = AbilityManager.Spawn(TestAbility);

            Assert.AreSame(instance, first, "Released instance should be reused.");
            Assert.AreNotSame(first, second, "Pool must not contain the same instance twice.");
        }
        [Test]
        public void Execute_AfterRelease_IsIgnored()
        {
            object instance = AbilityManager.Spawn(TestAbility);

            AbilityManager.Release(instance);

            LogAssert.Expect(LogType.Warning, new Regex("inactive"));

            AbilityManager.Execute(instance);
        }
        [Test]
        public void Release_AfterCancelAll_IsIgnored()
        {
            object instance = AbilityManager.Spawn(TestAbility);

            AbilityManager.CancelAll(TestAbility);

            LogAssert.Expect(LogType.Warning, new Regex("inactive"));

            AbilityManager.Release(instance);
        }
        [Test]
        public void Spawn_WithContext_SetsContext_AndReleaseResetsIt()
        {
            GameObject caster = new("Caster");

            object instance = AbilityManager.Spawn(TestAbility, new AbilityContext(caster: caster));

            Assert.AreSame(caster, ((IContextualAbility)instance).Context.Caster);

            AbilityManager.Release(instance);

            Assert.IsNull(((IContextualAbility)instance).Context.Caster, "Context must be reset on release.");

            Object.DestroyImmediate(caster);
        }
        [Test]
        public void Execute_WithContext_UpdatesContext()
        {
            GameObject target = new("Target");

            object instance = AbilityManager.Spawn(TestAbility);

            LogAssert.Expect(LogType.Log, $"Ability: {TestAbility} Executed");

            AbilityManager.Execute(instance, new AbilityContext(target: target));

            Assert.AreSame(target, ((IContextualAbility)instance).Context.Target);

            Object.DestroyImmediate(target);
        }
        [Test]
        public void IsActive_TracksSpawnAndRelease()
        {
            Assert.IsTrue(AbilityManager.IsInitialized);

            object instance = AbilityManager.Spawn(TestAbility);

            Assert.IsTrue(AbilityManager.IsActive(instance));

            AbilityManager.Release(instance);

            Assert.IsFalse(AbilityManager.IsActive(instance));
            Assert.IsFalse(AbilityManager.IsActive(null));
        }
        [Test]
        public void TickAll_WithoutTickableAbilities_DoesNothing()
        {
            object instance = AbilityManager.Spawn(TestAbility);

            AbilityManager.TickAll(1f);

            Assert.IsTrue(AbilityManager.IsActive(instance), "Non-tickable abilities must not be released by TickAll.");
        }
        #endregion
    }
}