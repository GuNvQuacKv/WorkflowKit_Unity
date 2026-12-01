using System;
using Unity.Entities;

namespace WorkflowKit.Core
{
    /// <summary>메인 스레드에서 현재 월드의 게임 시간 싱글톤을 읽고 갱신합니다.</summary>
    public sealed class GameClock
    {
        private readonly Unity.Entities.World world;
        public Entity Entity { get; }

        /// <summary>현재 앱 시간입니다. 한 틱은 1밀리초입니다.</summary>
        public long Tick => GetManager().GetComponentData<GameTimeComponent>(Entity).Tick;

        /// <summary>앱이 소유한 게임 시간 엔티티를 연결합니다.</summary>
        /// <param name="world">시간 엔티티가 속한 월드입니다.</param>
        /// <param name="entity">앱 수명의 게임 시간 엔티티입니다.</param>
        internal GameClock(Unity.Entities.World world, Entity entity)
        {
            this.world = world;
            Entity = entity;
        }

        /// <summary>받은 시간 동기화 응답을 앱의 현재 시간에 반영합니다.</summary>
        /// <param name="tick">응답의 밀리초 단위 게임 시간입니다.</param>
        public void ApplyTick(long tick)
        {
            if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick));
            GetManager().SetComponentData(Entity, new GameTimeComponent { Tick = tick });
        }

        /// <summary>시간 엔티티를 소유한 활성 월드의 매니저를 확인합니다.</summary>
        /// <returns>게임 시간 데이터를 관리하는 엔티티 매니저입니다.</returns>
        private EntityManager GetManager()
        {
            if (!world.IsCreated || !world.EntityManager.HasComponent<GameTimeComponent>(Entity))
                throw new ObjectDisposedException(nameof(GameClock));
            return world.EntityManager;
        }
    }
}
