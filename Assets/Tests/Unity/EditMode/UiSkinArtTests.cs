using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/m6-8-ui-skin.md §4.5: 교체용 UI 그림은 파일을 바꿔도 틀은 9-slice, 아이콘은 통짜로 들어온다.</summary>
    public class UiSkinArtTests
    {
        private static readonly string[] Frames =
        {
            ArtManifest.UiSkinPanel, ArtManifest.UiSkinButton, ArtManifest.UiSkinButtonPrimary,
            ArtManifest.UiSkinTitleTab, ArtManifest.UiSkinPill, ArtManifest.UiSkinBubble,
        };

        private static readonly string[] Icons =
        {
            ArtManifest.UiSkinIconWood, ArtManifest.UiSkinIconStone, ArtManifest.UiSkinIconGold,
            ArtManifest.UiSkinIconBuild, ArtManifest.UiSkinIconMine, ArtManifest.UiSkinIconImported,
        };

        [Test]
        public void Frames_AreNineSliced_WithTheSameCornerSizeOnScreen()
        {
            foreach (string id in Frames)
            {
                Sprite sprite = ArtManifest.UiSprite(id);
                Assert.IsNotNull(sprite, id);
                Assert.Greater(sprite.border.x, 0f, id);
                // 화면 모서리 크기 = 테두리 픽셀 * 캔버스 100 / 스프라이트 PPU. 해상도가 달라도 같아야 한다.
                Assert.AreEqual(16f, sprite.border.x * 100f / sprite.pixelsPerUnit, 0.01f, id);
            }
        }

        [Test]
        public void Icons_AreNotSliced()
        {
            foreach (string id in Icons)
            {
                Sprite sprite = ArtManifest.UiSprite(id);
                Assert.IsNotNull(sprite, id);
                Assert.AreEqual(Vector4.zero, sprite.border, id);
            }
        }
    }
}
