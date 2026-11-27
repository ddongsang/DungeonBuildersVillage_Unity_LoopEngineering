using System.Collections.Generic;
using DBV.Core.Dungeon.Edit;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 프리셋 썸네일 픽셀 계산과 텍스처 캐시 (docs/specs/_archive/m5-3-room-preset.md §4.7). 이미지 파일은 쓰지 않고 칸 종류 격자
    /// (Core의 PresetThumbnail)를 칸당 PixelsPerCell 픽셀의 색 점으로 칠한다. 색은 ArtManifest의 thumb.* ID로만 정한다.
    /// </summary>
    public static class PresetThumbnails
    {
        /// <summary>[임시] 칸 하나가 차지하는 픽셀 수.</summary>
        public const int PixelsPerCell = 4;

        /// <summary>썸네일 픽셀(왼쪽 아래부터 행 우선, 텍스처 규칙)을 계산한다. 방이 없으면 null.</summary>
        public static Color32[] Pixels(PresetThumbnail thumb, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (thumb == null)
            {
                return null;
            }

            width = thumb.W * PixelsPerCell;
            height = thumb.H * PixelsPerCell;
            var pixels = new Color32[width * height];
            for (int cy = 0; cy < thumb.H; cy++)
            {
                for (int cx = 0; cx < thumb.W; cx++)
                {
                    Color color;
                    if (!ArtManifest.TryThumbColor(ArtManifest.ThumbId(thumb.At(cx, cy)), out color))
                    {
                        color = Color.magenta;
                    }

                    Color32 c = color;
                    // 방의 y(위에서 아래로)를 텍스처의 y(아래에서 위로)로 뒤집는다.
                    int ty = thumb.H - 1 - cy;
                    for (int py = 0; py < PixelsPerCell; py++)
                    {
                        for (int px = 0; px < PixelsPerCell; px++)
                        {
                            pixels[(ty * PixelsPerCell + py) * width + cx * PixelsPerCell + px] = c;
                        }
                    }
                }
            }

            return pixels;
        }

        /// <summary>프리셋의 썸네일 텍스처를 새로 만든다. 방이 없으면 null. 호출한 쪽이 파괴한다.</summary>
        public static Texture2D CreateTexture(RoomPreset preset)
        {
            if (preset == null || preset.Room == null)
            {
                return null;
            }

            int w;
            int h;
            Color32[] pixels = Pixels(PresetThumbnail.Build(preset.Room), out w, out h);
            if (pixels == null)
            {
                return null;
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = "PresetThumb_" + preset.Id;
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(pixels);
            tex.Apply(false);
            return tex;
        }
    }

    /// <summary>프리셋 id별 썸네일 텍스처 캐시. 삭제되거나 다시 쓰이는 id는 Remove로 비운다. Clear는 모든 텍스처를 파괴한다.</summary>
    public sealed class PresetThumbnailCache
    {
        private readonly Dictionary<string, Texture2D> _textures = new Dictionary<string, Texture2D>();

        public int Count
        {
            get { return _textures.Count; }
        }

        public Texture2D Get(RoomPreset preset)
        {
            if (preset == null)
            {
                return null;
            }

            string key = (preset.IsBuiltIn ? "b:" : "u:") + preset.Id;
            Texture2D tex;
            if (_textures.TryGetValue(key, out tex) && tex != null)
            {
                return tex;
            }

            tex = PresetThumbnails.CreateTexture(preset);
            if (tex != null)
            {
                _textures[key] = tex;
            }

            return tex;
        }

        public void RemoveUser(string id)
        {
            string key = "u:" + id;
            Texture2D tex;
            if (_textures.TryGetValue(key, out tex))
            {
                ViewObjects.Dispose(tex);
                _textures.Remove(key);
            }
        }

        public void Clear()
        {
            foreach (Texture2D tex in _textures.Values)
            {
                ViewObjects.Dispose(tex);
            }

            _textures.Clear();
        }
    }
}
