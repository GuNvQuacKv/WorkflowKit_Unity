using System;
using System.Collections.Generic;
using Unity.Entities;
using UnityEngine;

namespace WorkflowKit.Core
{
    /// <summary>월드별로 ECS 버퍼에 요청을 저장하고 메인 스레드에서 순서대로 소비합니다.</summary>
    /// <typeparam name="T">불관리 버퍼 요소 타입입니다.</typeparam>
    public sealed class EcsQueue<T> : IDisposable where T : unmanaged, IBufferElementData
    {
        private readonly Unity.Entities.World world;
        private readonly int capacity;
        private readonly List<T> batch = new();
        private bool disposed;
        public Entity Entity { get; }

        /// <summary>요청을 보관할 ECS 엔티티와 버퍼를 만듭니다.</summary>
        /// <param name="world">버퍼가 속할 월드입니다.</param>
        /// <param name="capacity">대기할 수 있는 최대 요청 수입니다.</param>
        internal EcsQueue(Unity.Entities.World world, int capacity)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            this.world = world;
            this.capacity = capacity;
            Entity = world.EntityManager.CreateEntity();
            world.EntityManager.AddBuffer<T>(Entity);
        }

        /// <summary>다음 실행에서 처리할 요청을 큐에 보관합니다.</summary>
        /// <param name="request">기록할 요청입니다.</param>
        /// <returns>기록에 성공했으면 참입니다.</returns>
        public bool TryEnqueue(T request)
        {
            if (disposed || !world.IsCreated) return false;
            var buffer = world.EntityManager.GetBuffer<T>(Entity);
            if (buffer.Length >= capacity) return false;
            buffer.Add(request);
            return true;
        }

        /// <summary>현재 대기 중인 요청을 한 묶음으로 처리합니다.</summary>
        /// <param name="handler">이 묶음의 요청 한 건을 처리하는 함수입니다.</param>
        internal void Drain(Action<T> handler)
        {
            if (disposed || !world.IsCreated) return;
            var buffer = world.EntityManager.GetBuffer<T>(Entity);
            if (buffer.IsEmpty) return;
            for (int i = 0; i < buffer.Length; i++) batch.Add(buffer[i]);
            buffer.Clear();
            try
            {
                foreach (var request in batch)
                {
                    if (disposed) break;
                    try { handler(request); }
                    catch (Exception error) { Debug.LogException(error); }
                }
            }
            finally { batch.Clear(); }
        }

        /// <summary>큐가 소유한 ECS 버퍼 엔티티를 제거합니다.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (world.IsCreated && world.EntityManager.Exists(Entity)) world.EntityManager.DestroyEntity(Entity);
        }
    }
}
