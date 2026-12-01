using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using WorkflowKit.Movement;
using WorkflowKit.Save;

namespace WorkflowKit.Object.Tests
{
    public sealed class ObjectSnapshotTests
    {
        private sealed class MemoryStore : ISaveStore
        {
            private readonly Dictionary<string, string> values = new();
            public void Write(string slot, string json) => values[slot] = json;
            public bool TryRead(string slot, out string json) => values.TryGetValue(slot, out json);
        }

        [Test]
        public void SaveAndRestoreUsesStableIdsAndRegisteredComponentCodecs()
        {
            var gameObject = new GameObject("snapshot object");
            using (var world = new Unity.Entities.World("snapshot world"))
            using (var registry = new ObjectRegistry())
            {
                try
                {
                    var instance = gameObject.AddComponent<TestObjectBase>();
                    typeof(ObjectBase).GetField("definitionId", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(instance, "monster_001");
                    var entity = world.EntityManager.CreateEntity(typeof(LocalTransform), typeof(MovementIntentComponent));
                    world.EntityManager.SetComponentData(entity, LocalTransform.FromPositionRotationScale(
                        new float3(1, 2, 3), quaternion.identity, 1));
                    world.EntityManager.SetComponentData(entity, new MovementIntentComponent { Velocity = new float3(4, 0, 0) });
                    instance.Initialize(world, entity);
                    registry.Register("spawn-1", instance);
                    var serializer = new ObjectSnapshotSerializer(registry, new IObjectStateCodec[]
                    {
                        new TransformStateCodec(), new MovementStateCodec()
                    });

                    var save = new SaveService(new MemoryStore());
                    save.Save("slot", 1, serializer.Capture());
                    Assert.IsTrue(save.TryLoad<ObjectSnapshot>("slot", out var version, out var snapshot));
                    Assert.AreEqual(1, version);
                    world.EntityManager.SetComponentData(entity, LocalTransform.FromPositionRotationScale(
                        new float3(9, 9, 9), quaternion.identity, 1));
                    world.EntityManager.SetComponentData(entity, new MovementIntentComponent());
                    serializer.Restore(snapshot);
                    Assert.AreEqual(new float3(1, 2, 3), world.EntityManager.GetComponentData<LocalTransform>(entity).Position);
                    Assert.AreEqual(new float3(4, 0, 0), world.EntityManager.GetComponentData<MovementIntentComponent>(entity).Velocity);

                    snapshot.objects[0].components.Add(new ObjectComponentSnapshot { key = "missing", version = 1, payload = "{}" });
                    world.EntityManager.SetComponentData(entity, new MovementIntentComponent());
                    Assert.Throws<InvalidOperationException>(() => serializer.Restore(snapshot));
                    Assert.AreEqual(float3.zero, world.EntityManager.GetComponentData<MovementIntentComponent>(entity).Velocity);
                    snapshot.objects[0].components.RemoveAt(snapshot.objects[0].components.Count - 1);
                    snapshot.objects[0].components[0].version = 2;
                    Assert.Throws<InvalidOperationException>(() => serializer.Restore(snapshot));
                    Assert.AreEqual(float3.zero, world.EntityManager.GetComponentData<MovementIntentComponent>(entity).Velocity);
                    instance.Release();
                    Assert.IsFalse(registry.TryGet("spawn-1", out _));
                }
                finally { UnityEngine.Object.DestroyImmediate(gameObject); }
            }
        }

        [Test]
        public void RegistryRejectsDuplicateIdsAndEntityBindings()
        {
            var first = new GameObject("first");
            var second = new GameObject("second");
            using (var world = new Unity.Entities.World("registry world"))
            using (var registry = new ObjectRegistry())
            {
                try
                {
                    var entity = world.EntityManager.CreateEntity();
                    var a = first.AddComponent<TestObjectBase>();
                    var b = second.AddComponent<TestObjectBase>();
                    a.Initialize(world, entity);
                    b.Initialize(world, entity);
                    registry.Register("a", a);
                    Assert.Throws<InvalidOperationException>(() => registry.Register("a", b));
                    Assert.Throws<InvalidOperationException>(() => registry.Register("b", b));
                    Assert.IsTrue(registry.Unregister("a"));
                    registry.Register("b", b);
                    Assert.IsTrue(registry.TryGet("b", out var found));
                    Assert.AreSame(b, found);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(first);
                    UnityEngine.Object.DestroyImmediate(second);
                }
            }
        }
    }
}
