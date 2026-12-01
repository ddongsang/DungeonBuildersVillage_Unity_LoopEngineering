using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DBV.Unity
{
    /// <summary>마을과 탐험 화면이 같이 쓰는 uGUI 바탕 만들기(규칙은 없다).</summary>
    internal static class ShareUiHelpers
    {
        public static void EnsureEventSystem()
        {
            if (Object.FindFirstObjectByType<EventSystem>() != null)
            {
                return;
            }

            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            InputSystemUIInputModule module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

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
