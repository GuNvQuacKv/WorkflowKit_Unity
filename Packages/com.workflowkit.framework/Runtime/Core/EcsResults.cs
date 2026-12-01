using Unity.Entities;

namespace WorkflowKit.Core
{
    public static class EcsResults
    {
        /// <summary>살아 있는 대상에게 결과 컴포넌트를 추가하거나 갱신합니다.</summary>
        /// <typeparam name="T">저장할 불관리 컴포넌트 타입입니다.</typeparam>
        /// <param name="manager">대상이 속한 월드 매니저입니다.</param>
        /// <param name="target">결과를 받을 엔티티입니다.</param>
        /// <param name="data">기록할 결과 데이터입니다.</param>
        /// <returns>결과를 저장했으면 참입니다.</returns>
        public static bool TryWrite<T>(EntityManager manager, Entity target, T data) where T : unmanaged, IComponentData
        {
            if (target == Entity.Null || !manager.Exists(target)) return false;
            if (manager.HasComponent<T>(target)) manager.SetComponentData(target, data);
            else manager.AddComponentData(target, data);
            return true;
        }
    }
}
