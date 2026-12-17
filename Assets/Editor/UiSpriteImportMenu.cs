using UnityEditor;
using UnityEngine;

namespace DBV.EditorTools
{
    /// <summary>
    /// 메뉴 DBV/Art/Import UI Sprites: Kenney UI Pack(Grey, Double) PNG를 9-slice 스프라이트로 임포트한다(docs/specs/_archive/combat-and-look.md §4.6).
    /// .meta를 손으로 고치지 않으려는 도구다. 배치모드 -executeMethod로도 돌린다. 테두리는 그림의 모서리 크기에 맞춘 값 [임시].
    /// </summary>
    public static class UiSpriteImportMenu
    {
        private const string Dir = "Assets/Art/Kenney/UI/";

        // 파일, 테두리(왼, 아래, 오른, 위 픽셀). 아이콘은 테두리 없음.
        private static readonly object[,] Table =
        {
            { "button_rectangle_depth_flat.png", new Vector4(32, 40, 32, 32) },
            { "button_rectangle_flat.png", new Vector4(32, 32, 32, 32) },
            { "button_rectangle_border.png", new Vector4(32, 32, 32, 32) },
            { "button_square_depth_flat.png", new Vector4(32, 40, 32, 32) },
            { "input_rectangle.png", new Vector4(32, 32, 32, 32) },
            { "input_square.png", new Vector4(32, 32, 32, 32) },
            { "slide_horizontal_grey.png", new Vector4(14, 12, 14, 12) },
            { "slide_horizontal_grey_section_wide.png", new Vector4(14, 12, 14, 12) },
            { "divider.png", new Vector4(8, 0, 8, 0) },
            { "icon_checkmark.png", Vector4.zero },
            { "icon_cross.png", Vector4.zero },
        };

        [MenuItem("DBV/Art/Import UI Sprites")]
        public static void Apply()
        {
            int changed = 0;
            for (int i = 0; i < Table.GetLength(0); i++)
            {
                string path = Dir + (string)Table[i, 0];
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    Debug.LogError("DBV: UI sprite not found: " + path);
                    continue;
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.spriteBorder = (Vector4)Table[i, 1];
                importer.SaveAndReimport();
                changed++;
            }

            Debug.Log("DBV: imported " + changed + " UI sprites");
        }
    }
}
