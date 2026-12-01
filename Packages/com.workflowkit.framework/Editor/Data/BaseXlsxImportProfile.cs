using System;
using System.IO;
using UnityEngine;
using WorkflowKit.Core;

namespace WorkflowKit.Data.Editor
{
    /// <summary>원본 XLSX와 생성할 에셋 위치를 연결합니다.</summary>
    public abstract class BaseXlsxImportProfile : ScriptableObject
    {
        [Tooltip("Assets에서 시작하는 원본 .xlsx 경로입니다.")]
        public string sourcePath;

        [Tooltip("Assets에서 시작하는 출력 .asset 경로입니다.")]
        public string outputPath;

        [Tooltip("읽을 시트입니다. 비우면 첫 시트를 사용합니다.")]
        public string sheetName;

        public string BookName => Path.GetFileNameWithoutExtension(ProjectPath.Normalize(sourcePath));

        /// <summary>설정한 파일의 XLSX 스트림을 엽니다.</summary>
        /// <returns>사용 후 닫을 읽기 전용 스트림입니다.</returns>
        public Stream OpenWorkbook()
        {
            string path = ProjectPath.AssetFolder(sourcePath);
            if (!string.Equals(Path.GetExtension(path), ".xlsx", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("원본 파일은 .xlsx여야 합니다.");
            string project = Directory.GetParent(Application.dataPath).FullName;
            return File.Open(ProjectPath.UnderRoot(project, path), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        }
    }
}
