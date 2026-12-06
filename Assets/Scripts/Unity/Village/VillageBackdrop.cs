using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 마을의 지형과 배경 장식을 데이터(VillageTerrain, VillageLayout.Background)로 만든다 (docs/specs/_archive/village-terrain.md §4.1).
    /// 에디터 메뉴는 이걸로 VillageBackdrop.prefab을 만들고, 카탈로그에 프리팹이 없으면 VillageView가 직접 부른다.
    /// 오브젝트를 만드는 방법은 부르는 쪽이 정한다(실행 중: ArtManifest.Create, 에디터: 중첩 프리팹).
    /// </summary>
    public static class VillageBackdrop
    {
        public const string GroundGroup = "Ground";
        public const string DecorGroup = "Decor";

        /// <summary>parent 아래 basePos에 artId의 오브젝트를 만든다.</summary>
        public delegate GameObject Factory(string artId, string objectName, Transform parent, Vector3 basePos);

        /// <summary>만든 타일과 장식의 수를 돌려준다.</summary>
        public static int Build(Transform parent, Factory create)
        {
            Transform ground = Group(parent, GroundGroup);
            Transform decor = Group(parent, DecorGroup);
            int count = 0;
            foreach (Vector2Int cell in VillageTerrain.Cells())
            {
                Vector3 center = VillageTerrain.Center(cell);
                foreach (float y in VillageTerrain.Layers(cell))
                {
                    create(ArtManifest.VillageGround, "ground " + cell.x + "," + cell.y, ground, new Vector3(center.x, y, center.z));
                    count++;
                }
            }

            foreach (VillagePlacement p in VillageLayout.Background)
            {
                Place(create(p.ArtId, p.ArtId, decor, p.World), p);
                count++;
            }

            return count;
        }

        /// <summary>바닥 위치에 만들어진 오브젝트에 배치의 배율(크기와 바닥에서의 높이)과 회전을 적용한다.</summary>
        public static void Place(GameObject go, VillagePlacement p)
        {
            float baseY = p.World.y;
            go.transform.localScale *= p.Scale;
            Vector3 position = go.transform.localPosition;
            position.y = baseY + (position.y - baseY) * p.Scale;
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, p.Yaw, 0f) * go.transform.localRotation;
        }

        private static Transform Group(Transform parent, string name)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }
    }
}
