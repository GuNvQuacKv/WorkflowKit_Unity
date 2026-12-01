using System;
using NUnit.Framework;
using Unity.Entities;
using UnityEngine;

namespace WorkflowKit.Objects.Tests
{
    public class ObjectBaseTests
    {
        [Test]
        public void DerivedBossCanBindAndReleaseAnEntity()
        {
            var gameObject = new GameObject("Test Boss");
            using (var world = new Unity.Entities.World("ObjectBase test"))
            {
                try
                {
                    var boss = gameObject.AddComponent<TestBossObject>();
                    var entity = world.EntityManager.CreateEntity();

                    boss.Initialize(world, entity);
                    Assert.AreEqual(ObjectKind.Character, boss.Kind);
                    Assert.AreSame(world, boss.BoundWorld);
                    Assert.AreEqual(entity, boss.BoundEntity);

                    boss.Release();
                    Assert.IsNull(boss.BoundWorld);
                    Assert.AreEqual(Entity.Null, boss.BoundEntity);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(gameObject);
                }
            }
        }

        [Test]
        public void InitializeRejectsAnEntityOutsideTheWorld()
        {
            var gameObject = new GameObject("Test Object");
            using (var world = new Unity.Entities.World("ObjectBase test"))
            {
                try
                {
                    var objectBase = gameObject.AddComponent<ObjectBase>();
                    Assert.Throws<ArgumentException>(() => objectBase.Initialize(world, Entity.Null));
                    Assert.IsNull(objectBase.BoundWorld);
                    Assert.AreEqual(Entity.Null, objectBase.BoundEntity);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(gameObject);
                }
            }
        }
    }
}
