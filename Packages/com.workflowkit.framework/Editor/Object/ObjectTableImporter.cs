using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using WorkflowKit.Data;
using WorkflowKit.Data.Editor;

namespace WorkflowKit.Object.Editor
{
    public static class ObjectTableImporter
    {
        [MenuItem("Tools/WorkflowKit/Object/Import Definition CSV")]
        private static void Import()
        {
            string input = EditorUtility.OpenFilePanel("오브젝트 정의 CSV 선택", "", "csv");
            if (string.IsNullOrEmpty(input)) return;
            string output = EditorUtility.SaveFilePanelInProject("오브젝트 테이블 저장", "ObjectDefinitions", "asset", "저장할 위치를 선택하세요.");
            if (string.IsNullOrEmpty(output)) return;

            TableAsset prepared = null;
            try
            {
                TableAssetWriter.CheckOutput(output, typeof(TableAsset));
                using var stream = File.OpenRead(input);
                var table = new CsvTableReader().Read(stream);
                TableValidation.ValidateUniqueKey(table, "DefinitionId");
                table.Column("Features");
                prepared = ScriptableObject.CreateInstance<TableAsset>();
                prepared.Configure(table);
                var saved = TableAssetWriter.Save(prepared, output);
                Selection.activeObject = saved;
                EditorGUIUtility.PingObject(saved);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorUtility.DisplayDialog("오브젝트 테이블 가져오기 실패", error.Message, "확인");
            }
            finally
            {
                if (prepared != null && !AssetDatabase.Contains(prepared)) UnityEngine.Object.DestroyImmediate(prepared);
            }
        }
    }
}
