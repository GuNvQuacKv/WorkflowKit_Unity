using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using WorkflowKit.Core;

namespace WorkflowKit.Data.Editor
{
    /// <summary>표 파서가 만든 ScriptableObject를 같은 GUID로 갱신하는 Editor 기반입니다.</summary>
    public static class TableAssetWriter
    {
        /// <summary>기존 출력이 지정한 에셋 타입과 호환되는지 검사합니다.</summary>
        /// <param name="path">Assets 아래의 .asset 경로입니다.</param>
        /// <param name="type">출력할 ScriptableObject 타입입니다.</param>
        /// <returns>검사한 출력 경로입니다.</returns>
        public static string CheckOutput(string path, Type type)
        {
            string output = ProjectPath.AssetFolder(path);
            if (Path.GetExtension(output) != ".asset") throw new ArgumentException("출력 경로는 .asset으로 끝나야 합니다.");
            var existing = AssetDatabase.LoadMainAssetAtPath(output);
            if (existing == null ? File.Exists(output) || Directory.Exists(output) : existing.GetType() != type)
                throw new InvalidOperationException($"다른 파일 또는 에셋 타입이 출력 경로를 사용합니다. {output}");
            return output;
        }

        /// <summary>검증을 끝낸 내용을 에셋으로 저장합니다.</summary>
        /// <param name="prepared">검증과 데이터 설정을 마친 임시 에셋입니다.</param>
        /// <param name="path">저장할 Assets 경로입니다.</param>
        /// <returns>새 에셋 또는 갱신한 기존 에셋입니다.</returns>
        public static ScriptableObject Save(ScriptableObject prepared, string path)
        {
            if (prepared == null) throw new ArgumentNullException(nameof(prepared));
            string output = CheckOutput(path, prepared.GetType());
            prepared.name = Path.GetFileNameWithoutExtension(output);
            var existing = AssetDatabase.LoadAssetAtPath<ScriptableObject>(output);
            if (existing != null)
            {
                Undo.RecordObject(existing, "Import WorkflowKit Table");
                EditorUtility.CopySerialized(prepared, existing);
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssetIfDirty(existing);
                return existing;
            }

            EnsureFolder(Path.GetDirectoryName(output).Replace('\\', '/'));
            AssetDatabase.CreateAsset(prepared, output);
            AssetDatabase.SaveAssetIfDirty(prepared);
            return prepared;
        }

        /// <summary>필요한 Assets 하위 폴더를 생성합니다.</summary>
        /// <param name="folder">Unity의 프로젝트 기준 폴더입니다.</param>
        internal static void EnsureFolder(string folder)
        {
            string parent = "Assets";
            var parts = ProjectPath.AssetFolder(folder).Split('/');
            for (int i = 1; i < parts.Length; ++i)
            {
                string child = parent + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(child)) AssetDatabase.CreateFolder(parent, parts[i]);
                parent = child;
            }
        }
    }
}
