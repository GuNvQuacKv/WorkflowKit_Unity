using System;
using System.Collections.Generic;

namespace WorkflowKit.Navigation
{
    public readonly struct PathEdge
    {
        public readonly int Node;
        public readonly float Cost;

        /// <summary>이웃 노드까지의 이동 정보를 만듭니다.</summary>
        /// <param name="node">인접 노드 식별자입니다.</param>
        /// <param name="cost">한 번 이동하는 데 필요한 0 이상의 비용입니다.</param>
        public PathEdge(int node, float cost)
        {
            Node = node;
            Cost = cost;
        }
    }

    public interface IPathGraph
    {
        /// <summary>노드에서 직접 이동할 수 있는 경로를 추가합니다.</summary>
        /// <param name="node">현재 노드입니다.</param>
        /// <param name="edges">결과를 추가할 재사용 목록입니다.</param>
        void GetEdges(int node, List<PathEdge> edges);

        /// <summary>실제 최단 비용 이하인 남은 비용을 계산합니다.</summary>
        /// <param name="node">현재 노드입니다.</param>
        /// <param name="goal">목표 노드입니다.</param>
        /// <returns>0 이상의 예상 비용입니다.</returns>
        float Estimate(int node, int goal);
    }

    public interface IPathfinder
    {
        /// <summary>시작점부터 도착점까지의 경로를 계산합니다.</summary>
        /// <param name="start">시작 노드입니다.</param>
        /// <param name="goal">도착 노드입니다.</param>
        /// <param name="path">검색 경로를 받을 목록입니다.</param>
        /// <returns>경로를 찾았으면 참입니다.</returns>
        bool Find(int start, int goal, List<int> path);
    }

    public sealed class AStarPathfinder : IPathfinder
    {
        private readonly IPathGraph graph;
        private readonly int maximumExpansions;
        private readonly Dictionary<int, float> cost = new();
        private readonly Dictionary<int, int> previous = new();
        private readonly List<PathEdge> edges = new();
        private readonly SortedSet<(float priority, int order, int node, float cost)> candidates = new();

        /// <summary>노드 그래프를 사용하는 A* 검색기를 생성합니다.</summary>
        /// <param name="graph">인접 노드와 비용을 제공할 그래프입니다.</param>
        /// <param name="maximumExpansions">탐색 한 건당 확장할 최대 노드 수입니다.</param>
        public AStarPathfinder(IPathGraph graph, int maximumExpansions = 4096)
        {
            if (maximumExpansions < 1) throw new ArgumentOutOfRangeException(nameof(maximumExpansions));
            this.graph = graph ?? throw new ArgumentNullException(nameof(graph));
            this.maximumExpansions = maximumExpansions;
        }

        /// <summary>최대 확장 수 안에서 A* 경로를 계산합니다.</summary>
        /// <param name="start">시작 노드입니다.</param>
        /// <param name="goal">도착 노드입니다.</param>
        /// <param name="path">시작점과 도착점을 포함해 채울 목록입니다.</param>
        /// <returns>제한 안에서 경로를 찾았으면 참입니다.</returns>
        public bool Find(int start, int goal, List<int> path)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            path.Clear();
            cost.Clear();
            previous.Clear();
            candidates.Clear();
            cost[start] = 0;
            candidates.Add((Estimate(start, goal), 0, start, 0));
            int seen = 0;
            int order = 1;
            while (candidates.Count != 0)
            {
                var current = candidates.Min;
                candidates.Remove(current);
                if (cost[current.node] != current.cost) continue;
                if (current.node == goal)
                {
                    for (int node = goal; ; node = previous[node])
                    {
                        path.Add(node);
                        if (node == start) break;
                    }
                    path.Reverse();
                    return true;
                }

                if (seen >= maximumExpansions) return false;
                seen++;
                edges.Clear();
                graph.GetEdges(current.node, edges);
                foreach (var edge in edges)
                {
                    if (edge.Cost < 0 || float.IsNaN(edge.Cost) || float.IsInfinity(edge.Cost))
                        throw new InvalidOperationException("이동 비용은 유한한 양수 또는 0이어야 합니다.");
                    float nextCost = current.cost + edge.Cost;
                    if (float.IsInfinity(nextCost) || (cost.TryGetValue(edge.Node, out var best) && best <= nextCost)) continue;
                    cost[edge.Node] = nextCost;
                    previous[edge.Node] = current.node;
                    candidates.Add((nextCost + Estimate(edge.Node, goal), order++, edge.Node, nextCost));
                }
            }

            return false;
        }

        /// <summary>그래프가 제공한 휴리스틱이 유한하고 음수가 아닌지 확인합니다.</summary>
        /// <param name="node">현재 노드입니다.</param>
        /// <param name="goal">도착 노드입니다.</param>
        /// <returns>검사한 예상 비용입니다.</returns>
        private float Estimate(int node, int goal)
        {
            float estimate = graph.Estimate(node, goal);
            if (estimate < 0 || float.IsNaN(estimate) || float.IsInfinity(estimate))
                throw new InvalidOperationException("예상 비용은 유한한 양수 또는 0이어야 합니다.");

            return estimate;
        }
    }
}
