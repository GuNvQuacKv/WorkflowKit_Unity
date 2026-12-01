using System;
using Unity.Mathematics;
using Unity.Transforms;
using WorkflowKit.Movement;

namespace WorkflowKit.Object
{
    /// <summary>LocalTransform의 위치, 회전과 균일 배율을 보존합니다.</summary>
    public sealed class TransformStateCodec : ObjectStateCodec<TransformStateCodec.Data>
    {
        [Serializable]
        public sealed class Data
        {
            public float x, y, z;
            public float rotationX, rotationY, rotationZ, rotationW;
            public float scale;
        }

        public override string Key => "workflowkit.transform";

        protected override bool TryCaptureData(ObjectBase instance, out Data data)
        {
            data = null;
            if (!instance.TryGetComponentData<LocalTransform>(out var value)) return false;
            data = new Data
            {
                x = value.Position.x, y = value.Position.y, z = value.Position.z,
                rotationX = value.Rotation.value.x, rotationY = value.Rotation.value.y,
                rotationZ = value.Rotation.value.z, rotationW = value.Rotation.value.w,
                scale = value.Scale
            };
            return true;
        }

        protected override void ValidateData(ObjectBase instance, Data data)
        {
            if (!instance.TryGetComponentData<LocalTransform>(out _))
                throw new InvalidOperationException("변환 상태를 복원할 LocalTransform이 없습니다.");
            if (!IsFinite(data.x) || !IsFinite(data.y) || !IsFinite(data.z) || !IsFinite(data.scale) ||
                !IsFinite(data.rotationX) || !IsFinite(data.rotationY) || !IsFinite(data.rotationZ) || !IsFinite(data.rotationW))
                throw new FormatException("변환 상태에 유효하지 않은 숫자가 있습니다.");
            if (data.rotationX == 0 && data.rotationY == 0 && data.rotationZ == 0 && data.rotationW == 0)
                throw new FormatException("변환 상태의 회전값이 비어 있습니다.");
        }

        protected override void ApplyData(ObjectBase instance, Data data)
        {
            var value = new LocalTransform
            {
                Position = new float3(data.x, data.y, data.z),
                Rotation = new quaternion(data.rotationX, data.rotationY, data.rotationZ, data.rotationW),
                Scale = data.scale
            };
            if (!instance.TrySetComponentData(value)) throw new InvalidOperationException("변환 상태를 복원할 수 없습니다.");
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }

    /// <summary>이동 시스템의 현재 속도 의도를 보존합니다.</summary>
    public sealed class MovementStateCodec : ObjectStateCodec<MovementStateCodec.Data>
    {
        [Serializable]
        public sealed class Data { public float x, y, z; }

        public override string Key => "workflowkit.movement";

        protected override bool TryCaptureData(ObjectBase instance, out Data data)
        {
            data = null;
            if (!instance.TryGetComponentData<MovementIntentComponent>(out var value)) return false;
            data = new Data { x = value.Velocity.x, y = value.Velocity.y, z = value.Velocity.z };
            return true;
        }

        protected override void ValidateData(ObjectBase instance, Data data)
        {
            if (!instance.TryGetComponentData<MovementIntentComponent>(out _))
                throw new InvalidOperationException("이동 상태를 복원할 컴포넌트가 없습니다.");
            if (!IsFinite(data.x) || !IsFinite(data.y) || !IsFinite(data.z))
                throw new FormatException("이동 상태에 유효하지 않은 숫자가 있습니다.");
        }

        protected override void ApplyData(ObjectBase instance, Data data)
        {
            if (!instance.TrySetComponentData(new MovementIntentComponent { Velocity = new float3(data.x, data.y, data.z) }))
                throw new InvalidOperationException("이동 상태를 복원할 수 없습니다.");
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
