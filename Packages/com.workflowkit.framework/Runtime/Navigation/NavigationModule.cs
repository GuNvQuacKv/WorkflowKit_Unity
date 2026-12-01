using System;
using System.Collections.Generic;
using Unity.Entities;
using WorkflowKit.Core;

namespace WorkflowKit.Navigation
{
    public struct PathRequestBufferElement : IBufferElementData
    {
        public Entity ReplyTo;
        public int RequestId;
        public int Start;
        public int Goal;
    }

    public struct PathResultComponent : IComponentData
    {
        public int RequestId;
        public bool Succeeded;
    }

    public struct PathNodeBufferElement : IBufferElementData
    {
        public int Value;
    }

    public sealed class NavigationModule : IFrameworkModule
    {
        private readonly IPathfinder pathfinder;

        /// <summary>프로젝트에서 사용하는 경로 탐색기를 연결합니다.</summary>
        /// <param name="pathfinder">경로를 계산할 탐색기입니다.</param>
        public NavigationModule(IPathfinder pathfinder)
        {
            this.pathfinder = pathfinder ?? throw new ArgumentNullException(nameof(pathfinder));
        }

        /// <summary>경로 요청을 소비하고 결과 버퍼를 채울 시스템을 등록합니다.</summary>
        /// <param name="context">경로 모듈을 실행할 월드 문맥입니다.</param>
        public void Register(ModuleContext context)
        {
            var manager = context.World.EntityManager;
            var route = new List<int>();
            context.AddQueue<PathRequestBufferElement>(FrameworkPhase.Plan, request =>
            {
                if (!manager.Exists(request.ReplyTo)) return;
                route.Clear();
                bool found = pathfinder.Find(request.Start, request.Goal, route);
                if (!manager.Exists(request.ReplyTo)) return;
                var path = manager.HasBuffer<PathNodeBufferElement>(request.ReplyTo)
                    ? manager.GetBuffer<PathNodeBufferElement>(request.ReplyTo)
                    : manager.AddBuffer<PathNodeBufferElement>(request.ReplyTo);
                path.Clear();
                if (found)
                    foreach (var node in route) path.Add(new PathNodeBufferElement { Value = node });
                var result = new PathResultComponent { RequestId = request.RequestId, Succeeded = found };
                if (manager.HasComponent<PathResultComponent>(request.ReplyTo)) manager.SetComponentData(request.ReplyTo, result);
                else manager.AddComponentData(request.ReplyTo, result);
            }, 128);
        }
    }
}
