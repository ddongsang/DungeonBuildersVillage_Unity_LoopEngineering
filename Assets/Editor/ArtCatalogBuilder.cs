using System.Collections.Generic;
using DBV.Unity;
using UnityEditor;
using UnityEngine;

namespace DBV.EditorTools
{
    /// <summary>
    /// 메뉴 DBV/Art/Build Catalog: 아래 표(ID → 프리팹 경로, 스케일, 오프셋, 회전, 피벗)로 Assets/Art/Resources/ArtCatalog.asset을 만들고 갱신한다
    /// (docs/specs/m6-3-ui-art.md §4.4). 씬/프리팹 YAML을 직접 쓰지 않기 위한 도구다. 표는 ④단계에서 모델을 연결하며 채운다(지금은 비어 있다).
    /// 표에 없는 ID는 플레이스홀더로 남는다.
    /// </summary>
    public static class ArtCatalogBuilder
    {
        private const string AssetPath = "Assets/Art/Resources/ArtCatalog.asset";

        private struct Row
        {
            public string Id;
            public string PrefabPath;
            public Vector3 Scale;
            public Vector3 Offset;
            public float Yaw;
            public bool PivotAtBase;

            public Row(string id, string prefabPath, Vector3 scale, Vector3 offset, float yaw, bool pivotAtBase)
            {
                Id = id;
                PrefabPath = prefabPath;
                Scale = scale;
                Offset = offset;
                Yaw = yaw;
                PivotAtBase = pivotAtBase;
            }
        }

        // ④단계에서 채운다. 예:
        // new Row("tile.wall", "Assets/Art/KayKit/Dungeon/floor_tile_small.fbx", Vector3.one, Vector3.zero, 0f, false),
        private static readonly Row[] Table = new Row[0];

        [MenuItem("DBV/Art/Build Catalog")]
        public static void Build()
        {
            var known = new HashSet<string>(ArtManifest.AllIds);
            var entries = new List<ArtCatalog.Entry>();
            foreach (Row row in Table)
            {
                if (!known.Contains(row.Id))
                {
                    Debug.LogError("DBV: unknown art id in the catalog table: " + row.Id);
                    continue;
                }

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(row.PrefabPath);
                if (prefab == null)
                {
                    Debug.LogError("DBV: prefab not found for " + row.Id + ": " + row.PrefabPath);
                    continue;
                }

                entries.Add(new ArtCatalog.Entry
                {
                    Id = row.Id,
                    Prefab = prefab,
                    Scale = row.Scale,
                    Offset = row.Offset,
                    YawDegrees = row.Yaw,
                    PivotAtBase = row.PivotAtBase
                });
            }

            var catalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(AssetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ArtCatalog>();
                AssetDatabase.CreateAsset(catalog, AssetPath);
            }

            catalog.SetEntries(entries);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("DBV: built " + AssetPath + " with " + entries.Count + " entries");
        }
    }
}
