using Unity.Entities;

namespace WorkflowKit.Core
{
    /// <summary>직접 사용할 Unity ECS 엔티티를 등록 범위 안에서 생성합니다.</summary>
    public interface IBaseEntity
    {
        /// <summary>엔티티와 초기 컴포넌트를 구성합니다.</summary>
        /// <param name="scope">엔티티를 소유할 ECS 수명 범위입니다.</param>
        /// <returns>생성한 Unity ECS 엔티티입니다.</returns>
        Entity Create(EntityScope scope);
    }
}
