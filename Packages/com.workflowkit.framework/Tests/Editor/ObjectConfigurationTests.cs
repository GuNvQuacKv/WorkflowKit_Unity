using System;
using NUnit.Framework;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using WorkflowKit.AI;
using WorkflowKit.Core;
using WorkflowKit.Data;
using WorkflowKit.Movement;

namespace WorkflowKit.Object.Tests
{
    public sealed class ObjectConfigurationTests
    {
        [Test]
        public void TableResolvesSelectedFeaturesAndRejectsUnknownOrDuplicateComponents()
        {
            var source = ScriptableObject.CreateInstance<TableAsset>();
            var definitions = ScriptableObject.CreateInstance<ObjectDefinitionTable>();
            var movement = ScriptableObject.CreateInstance<MovementFeatureDefinition>();
            var otherMovement = ScriptableObject.CreateInstance<MovementFeatureDefinition>();
            var ai = ScriptableObject.CreateInstance<AiFeatureDefinition>();
            try
            {
                source.Configure(new TableDocument(new[] { "DefinitionId", "Features" }, new[]
                {
                    new[] { "monster", "move,ai" },
                    new[] { "door", "" },
                    new[] { "broken", "unknown" },
                    new[] { "duplicate", "move,move2" }
                }));
                definitions.Configure(source, new[]
                {
                    new ObjectFeatureEntry("move", movement),
                    new ObjectFeatureEntry("move2", otherMovement),
                    new ObjectFeatureEntry("ai", ai)
                });
                var monster = definitions.Resolve("monster");
                Assert.AreEqual(2, monster.Count);
                Assert.AreSame(movement, monster[0]);
                Assert.AreSame(ai, monster[1]);
                Assert.AreEqual(0, definitions.Resolve("door").Count);
                Assert.Throws<FormatException>(() => definitions.Resolve("broken"));
                Assert.Throws<InvalidOperationException>(() => definitions.Resolve("duplicate"));
                Assert.Throws<System.Collections.Generic.KeyNotFoundException>(() => definitions.Resolve("missing"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(source);
                UnityEngine.Object.DestroyImmediate(definitions);
                UnityEngine.Object.DestroyImmediate(movement);
                UnityEngine.Object.DestroyImmediate(otherMovement);
                UnityEngine.Object.DestroyImmediate(ai);
            }
        }

        [Test]
        public void BoundObjectControlsOnlyExistingComponentsAndReleasesOnDestroy()
        {
            var go = new GameObject("object test");
            using (var world = new Unity.Entities.World("object test"))
            {
                try
                {
                    var instance = go.AddComponent<TestObjectBase>();
                    var entity = world.EntityManager.CreateEntity(typeof(MovementIntentComponent));
                    instance.Initialize(world, entity);
                    Assert.IsTrue(instance.IsBound);
                    Assert.AreEqual(1, instance.BoundCount);
                    Assert.Throws<InvalidOperationException>(() => instance.Initialize(world, entity));
                    Assert.IsTrue(instance.TrySetComponentData(new MovementIntentComponent { Velocity = new float3(1, 2, 3) }));
                    Assert.IsTrue(instance.TryGetComponentData<MovementIntentComponent>(out var motion));
                    Assert.AreEqual(new float3(1, 2, 3), motion.Velocity);
                    Assert.IsFalse(instance.TrySetComponentData(new AiDecisionComponent()));
                    Assert.IsFalse(world.EntityManager.HasComponent<AiDecisionComponent>(entity));
                    instance.Release();
                    instance.Release();
                    Assert.AreEqual(1, instance.ReleasedCount);
                    Assert.IsFalse(instance.IsBound);
                    instance.Initialize(world, entity);
                    world.EntityManager.DestroyEntity(entity);
                    Assert.IsFalse(instance.IsBound);
                    instance.Release();
                    Assert.AreEqual(2, instance.ReleasedCount);
                    instance.Initialize(world, world.EntityManager.CreateEntity());
                    UnityEngine.Object.DestroyImmediate(go);
                    go = null;
                    Assert.AreEqual(3, instance.ReleasedCount);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }

        [Test]
        public void PrefabInstanceIsOwnedByTheRegistryScope()
        {
            var go = new GameObject("scoped object test");
            using (var world = new Unity.Entities.World("scoped object test"))
            {
                try
                {
                    var instance = go.AddComponent<TestObjectBase>();
                    var prefab = world.EntityManager.CreateEntity(typeof(Prefab), typeof(MovementIntentComponent));
                    var scope = new ModuleRegistry(world);
                    try
                    {
                        Assert.IsTrue(instance.TryInitializeFromPrefab(scope, prefab));
                        Assert.IsTrue(instance.IsBound);
                        Assert.IsTrue(world.EntityManager.HasComponent<MovementIntentComponent>(instance.BoundEntity));
                    }
                    finally
                    {
                        scope.Dispose();
                    }
                    Assert.IsFalse(instance.IsBound);
                    instance.Release();
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }
    }
}
