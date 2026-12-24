using UnityEditor;
using UnityEngine;

namespace DBV.EditorTools
{
    /// <summary>
    /// Assets/Art/Ui/의 PNG를 UI 스프라이트로 임포트한다(docs/specs/m6-8-ui-skin.md §4.5). 같은 이름의 파일을 덮어쓰면 그대로 바뀐다.
    /// 9-slice 테두리와 화면에서의 모서리 크기는 그림의 크기에 맞춰 계산하므로 해상도가 달라도 된다. .meta는 손으로 고치지 않는다.
    /// </summary>
    public sealed class UiSkinImporter : AssetPostprocessor
    {
        public const string Dir = "Assets/Art/Ui/";

        /// <summary>틀 그림의 짧은 변에서 9-slice 테두리가 차지하는 비율. 모서리와 장식은 이 안에 있어야 한다.</summary>
        public const float BorderRatio = 0.3f;

        /// <summary>틀의 모서리가 화면(1280x720 기준)에서 차지하는 크기 [임시].</summary>
        public const float CornerUnits = 16f;

        private const float CanvasPixelsPerUnit = 100f;

        public override uint GetVersion()
        {
            return 1;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Dir))
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;

            int width;
            int height;
            importer.GetSourceTextureWidthAndHeight(out width, out height);

            // 이름이 icon_으로 시작하면 늘이지 않는 아이콘, 나머지는 9-slice 틀이다.
            if (System.IO.Path.GetFileName(assetPath).StartsWith("icon_"))
            {
                importer.spriteBorder = Vector4.zero;
                importer.spritePixelsPerUnit = CanvasPixelsPerUnit;
                return;
            }

            float border = Mathf.Floor(Mathf.Min(width, height) * BorderRatio);
            importer.spriteBorder = new Vector4(border, border, border, border);
            importer.spritePixelsPerUnit = CanvasPixelsPerUnit * border / CornerUnits;
        }
    }
}
