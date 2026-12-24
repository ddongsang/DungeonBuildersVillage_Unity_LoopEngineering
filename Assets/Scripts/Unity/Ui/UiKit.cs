using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DBV.Unity
{
    /// <summary>모든 uGUI 화면이 같이 쓰는 만들기 도우미(캔버스, 이벤트 시스템, 버튼, 라벨, 글꼴/문구 다시 적용). 규칙은 없다.</summary>
    internal static class UiKit
    {
        /// <summary>지연 파괴(Destroy)가 끝나기 전에도 보이지 않고 레이아웃에 남지 않도록 떼어낸 뒤 파괴한다.</summary>
        public static void Detach(GameObject go)
        {
            if (go == null)
            {
                return;
            }

            go.SetActive(false);
            go.transform.SetParent(null, false);
            ViewObjects.Dispose(go);
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rect = go.AddComponent<RectTransform>();
            // 새 RectTransform의 기본 크기는 (100,100)이라 늘이기 앵커와 함께 쓰면 부모보다 100 커진다. 0으로 시작한다.
            rect.sizeDelta = Vector2.zero;
            return rect;
        }

        public static Text Label(string name, Transform parent, Font font, int size, TextAnchor anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Text text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return text;
        }

        public static Button Button(string name, Transform parent, Font font, string label, Vector2 size, Color color, Action onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = color;
            Skin(img, ArtManifest.UiButton, UiTheme.ButtonSliceScale);
            Button button = go.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(() => onClick());
            ((RectTransform)go.transform).sizeDelta = size;
            if (!string.IsNullOrEmpty(label))
            {
                Text text = Label("Label", go.transform, font, UiTheme.FontSmall, TextAnchor.MiddleCenter);
                text.text = label;
                Stretch(text.rectTransform);
            }

            return button;
        }

        /// <summary>
        /// 이미지에 Kenney UI 9-slice 스프라이트를 입힌다(docs/specs/_archive/combat-and-look.md §4.6). 색은 그대로 곱해진다(회색 그림 × UiTheme 색).
        /// sliceScale은 모서리를 줄이는 배율(Double 팩이라 크다). 카탈로그에 스프라이트가 없으면 단색 사각형으로 둔다.
        /// </summary>
        public static void Skin(Image img, string spriteId, float sliceScale)
        {
            Sprite sprite = ArtManifest.UiSprite(spriteId);
            if (img == null || sprite == null)
            {
                return;
            }

            img.sprite = sprite;
            img.type = sprite.border == Vector4.zero ? Image.Type.Simple : Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = sliceScale;
        }

        /// <summary>팝업과 대화창 바탕(UiTheme.PanelBackground/DialogBox 색)에 패널 스프라이트를 입힌다.</summary>
        public static void SkinPanel(Image img)
        {
            Skin(img, ArtManifest.UiPanel, UiTheme.PanelSliceScale);
        }

        public static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }

        public static RawImage Picture(string name, Transform parent, Texture2D texture, float scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RawImage raw = go.AddComponent<RawImage>();
            raw.texture = texture;
            raw.raycastTarget = false;
            if (texture != null)
            {
                raw.rectTransform.sizeDelta = new Vector2(texture.width * scale, texture.height * scale);
            }

            return raw;
        }

        /// <summary>이벤트 시스템이 없으면 하나 만든다(Input System UI 모듈 사용).</summary>
        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null)
            {
                return;
            }

            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            InputSystemUIInputModule module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        /// <summary>화면 전체를 덮는 Screen Space Overlay 캔버스(기준 해상도 1280x720)를 만든다.</summary>
        public static GameObject CreateCanvas(string name, Transform parent)
        {
            var canvasGo = new GameObject(name);
            canvasGo.transform.SetParent(parent, false);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            canvasGo.AddComponent<GraphicRaycaster>();
            return canvasGo;
        }

        /// <summary>교체용 UI 그림(ui.skin.*)을 입힌 버튼. 그림의 색을 그대로 쓰고 글자는 진한 색이다.</summary>
        public static Button SkinButton(string name, Transform parent, Font font, string label, Vector2 size, string spriteId, Action onClick)
        {
            Button button = Button(name, parent, font, label, size, Color.white, onClick);
            Skin((Image)button.targetGraphic, spriteId, 1f);
            Text text = button.GetComponentInChildren<Text>(true);
            if (text != null)
            {
                text.color = UiTheme.TextDark;
                text.fontSize = UiTheme.FontMenu;
            }

            return button;
        }

        /// <summary>비율을 지키는 아이콘 그림. 누름을 막지 않는다.</summary>
        public static Image Icon(string name, Transform parent, string spriteId, Vector2 size)
        {
            RectTransform rect = Rect(name, parent);
            rect.sizeDelta = size;
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = ArtManifest.UiSprite(spriteId);
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>밝은 배경 위에서도 읽히게 글자에 진한 외곽선을 두른다.</summary>
        public static void AddOutline(Text text)
        {
            Outline outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = UiTheme.TextOutline;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
        }

        /// <summary>버튼 안의 글자(첫 Text)를 바꾼다. 글자가 없는 버튼이면 아무 일도 없다.</summary>
        public static void SetButtonText(Button button, string text)
        {
            Text label = button != null ? button.GetComponentInChildren<Text>(true) : null;
            if (label != null)
            {
                label.text = text;
            }
        }

        /// <summary>루트 아래 모든 uGUI 글자의 글꼴을 바꾼다(언어 전환용, 드물게만 부른다).</summary>
        public static void ApplyFont(Transform root, Font font)
        {
            foreach (Text text in root.GetComponentsInChildren<Text>(true))
            {
                text.font = font;
            }
        }
    }
}
