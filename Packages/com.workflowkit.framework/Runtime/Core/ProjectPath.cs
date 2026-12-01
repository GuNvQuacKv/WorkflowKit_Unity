using System;
using System.IO;

namespace WorkflowKit.Core
{
    public static class ProjectPath
    {
        /// <summary>경로의 구분 문자를 통일합니다.</summary>
        /// <param name="path">통일할 경로입니다.</param>
        /// <returns>정규화한 경로입니다.</returns>
        public static string Normalize(string path) => (path ?? string.Empty).Replace('\\', '/');
        /// <summary>프로젝트 루트 기준 경로를 검사하고 해석합니다.</summary>
        /// <param name="root">기준 루트입니다.</param>
        /// <param name="relativePath">루트 기준 상대 경로입니다.</param>
        /// <returns>해석한 경로입니다.</returns>
        public static string UnderRoot(string root, string relativePath)
        {
            if (string.IsNullOrWhiteSpace(root)) throw new ArgumentException("Root is empty.", nameof(root));
            if (Path.IsPathRooted(relativePath)) throw new ArgumentException("Use a relative path.", nameof(relativePath));
            string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string full = Path.GetFullPath(Path.Combine(fullRoot, relativePath ?? string.Empty));
            var comparison = Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (!full.Equals(fullRoot, comparison) &&
                !full.StartsWith(fullRoot + Path.DirectorySeparatorChar, comparison))
                throw new ArgumentException("Path escapes the configured root.", nameof(relativePath));
            return full;
        }
        /// <summary>Assets 아래의 경로를 확인합니다.</summary>
        /// <param name="path">검사할 경로입니다.</param>
        /// <returns>정규화한 에셋 경로입니다.</returns>
        public static string AssetFolder(string path)
        {
            string normalized = Normalize(path).TrimEnd('/');
            if (normalized != "Assets" && !normalized.StartsWith("Assets/", StringComparison.Ordinal))
                throw new ArgumentException("Asset paths must start with Assets/.", nameof(path));
            foreach (string segment in normalized.Split('/'))
                if (segment == ".." || segment == "." || segment.Length == 0 ||
                    segment.IndexOfAny(new[] { ':', '*', '?', '"', '<', '>', '|' }) >= 0)
                    throw new ArgumentException("Invalid asset path.", nameof(path));
            return normalized;
        }
    }
}
