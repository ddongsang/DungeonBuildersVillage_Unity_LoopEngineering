using System.Collections.Generic;
using DBV.Unity;
using UnityEditor;
using UnityEngine;

namespace DBV.EditorTools
{
    /// <summary>
    /// 메뉴 DBV/Village/Build Backdrop Prefab: 지형과 배경 장식으로 VillageBackdrop.prefab을 만들고 카탈로그를 갱신한다
    /// (docs/specs/_archive/village-terrain.md §4.1). 모델은 카탈로그의 것을 중첩 프리팹 연결을 유지한 채 놓는다.
    /// 이미 있으면 사람이 확인해야 덮어쓴다. 배치모드에서는 덮어쓰지 않는다(손으로 고친 내용을 지키기 위해서다).
    /// </summary>
    public static class VillageBackdropMenu
    {
        public const string PrefabPath = "Assets/Art/Village/VillageBackdrop.prefab";
        private const string Folder = "Assets/Art/Village";
        private const string CatalogPath = "Assets/Art/Resources/ArtCatalog.asset";

        [MenuItem("DBV/Village/Build Backdrop Prefab")]
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
            {
                if (Application.isBatchMode)
                {
                    Debug.LogError("DBV: " + PrefabPath + " already exists. Not overwritten in batch mode.");
                    return;
                }

                if (!EditorUtility.DisplayDialog("마을 배경 프리팹",
                    PrefabPath + " 이(가) 이미 있습니다.\n다시 만들면 손으로 고친 내용이 모두 사라집니다.", "덮어쓰기", "취소"))
                {
                    return;
                }
            }

            var catalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogError("DBV: art catalog not found: " + CatalogPath);
                return;
            }

            var missing = new HashSet<string>();
            var root = new GameObject("VillageBackdrop");
            try
            {
                int count = VillageBackdrop.Build(root.transform, (id, name, parent, basePos) => Create(catalog, missing, id, name, parent, basePos));
                if (missing.Count > 0)
                {
                    Debug.LogError("DBV: backdrop not saved, no catalog model for: " + string.Join(", ", missing));
                    return;
                }

                if (!AssetDatabase.IsValidFolder(Folder))
                {
                    AssetDatabase.CreateFolder("Assets/Art", "Village");
                }

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log("DBV: built " + PrefabPath + " with " + count + " objects");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            ArtCatalogBuilder.Build();
        }

        private static GameObject Create(ArtCatalog catalog, HashSet<string> missing, string id, string name, Transform parent, Vector3 basePos)
        {
            ArtCatalog.Entry entry;
            if (!catalog.TryGet(id, out entry) || entry.Prefab == null)
            {
                missing.Add(id);
                var empty = new GameObject(name);
                empty.transform.SetParent(parent, false);
                return empty;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(entry.Prefab, parent);
            go.name = name;
            go.transform.localScale = entry.Scale;
            go.transform.localRotation = Quaternion.Euler(0f, entry.YawDegrees, 0f);
            go.transform.localPosition = basePos + entry.Offset;
            return go;
        }
    }
}
