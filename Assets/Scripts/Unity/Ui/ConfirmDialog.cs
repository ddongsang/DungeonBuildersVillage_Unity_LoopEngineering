using System;
using UnityEngine;
using UnityEngine.UI;

namespace DBV.Unity
{
    /// <summary>
    /// 확인 대화창 (docs/specs/_archive/m5-3-room-preset.md §4.7 6번). 화면 가운데에 뜨는 작은 모달: 설명, 썸네일, 취소 / 실행 버튼.
    /// 뒤쪽 입력은 화면 전체를 덮는 막(raycast)이 막는다. Esc 처리는 호스트가 Cancel을 부른다. 규칙은 갖지 않는다.
    /// </summary>
    public sealed class ConfirmDialog
    {
        public const float ThumbScale = 2f;

        private Font _font;
        private readonly GameObject _root;
        private readonly Text _message;
        private readonly Button _cancelButton;
        private readonly RectTransform _pictureSlot;
        private readonly Text _confirmLabel;
        private Action _onConfirm;
        private RawImage _picture;

        public ConfirmDialog(Transform canvas, Font font)
        {
            _font = font;
            _root = new GameObject("ConfirmDialog");
            _root.transform.SetParent(canvas, false);
            RectTransform rootRect = _root.AddComponent<RectTransform>();
            UiKit.Stretch(rootRect);
            Image blocker = _root.AddComponent<Image>();
            blocker.color = UiTheme.Dim;

            RectTransform box = UiKit.Rect("Box", _root.transform);
            box.anchorMin = new Vector2(0.5f, 0.5f);
            box.anchorMax = new Vector2(0.5f, 0.5f);
            box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(320f, 190f);
            Image boxBg = box.gameObject.AddComponent<Image>();
            boxBg.color = UiTheme.DialogBox;
            UiKit.SkinPanel(boxBg);

            _message = UiKit.Label("Message", box, font, UiTheme.FontBody, TextAnchor.UpperCenter);
            _message.rectTransform.anchorMin = new Vector2(0f, 1f);
            _message.rectTransform.anchorMax = new Vector2(1f, 1f);
            _message.rectTransform.pivot = new Vector2(0.5f, 1f);
            _message.rectTransform.anchoredPosition = new Vector2(0f, -14f);
            _message.rectTransform.sizeDelta = new Vector2(-28f, 44f);

            _pictureSlot = UiKit.Rect("Picture", box);
            _pictureSlot.anchorMin = new Vector2(0.5f, 0.5f);
            _pictureSlot.anchorMax = new Vector2(0.5f, 0.5f);
            _pictureSlot.pivot = new Vector2(0.5f, 0.5f);
            _pictureSlot.anchoredPosition = new Vector2(0f, 4f);
            _pictureSlot.sizeDelta = new Vector2(96f, 72f);

            Button cancel = UiKit.Button("Cancel", box, font, UiText.Get("common.cancel"), UiTheme.ButtonDialog, UiTheme.Cancel, () => Cancel());
            _cancelButton = cancel;
            Place(cancel, -66f);
            Button confirm = UiKit.Button("Confirm", box, font, string.Empty, UiTheme.ButtonDialog, UiTheme.DangerStrong, () => Confirm());
            Place(confirm, 66f);
            _confirmLabel = UiKit.Label("Label", confirm.transform, font, UiTheme.FontSmall, TextAnchor.MiddleCenter);
            UiKit.Stretch(_confirmLabel.rectTransform);

            _root.SetActive(false);
        }

        private static void Place(Button button, float x)
        {
            RectTransform r = (RectTransform)button.transform;
            r.anchorMin = new Vector2(0.5f, 0f);
            r.anchorMax = new Vector2(0.5f, 0f);
            r.pivot = new Vector2(0.5f, 0f);
            r.anchoredPosition = new Vector2(x, 14f);
        }

        public bool IsOpen
        {
            get { return _root.activeSelf; }
        }

        /// <summary>UI 언어가 바뀌면 취소 버튼 문구와 글꼴을 다시 적용한다(메시지와 실행 문구는 Show가 새로 정한다).</summary>
        public void ApplyLanguage(Font font)
        {
            _font = font;
            UiKit.SetButtonText(_cancelButton, UiText.Get("common.cancel"));
            UiKit.ApplyFont(_root.transform, font);
        }

        public string Message
        {
            get { return _message.text; }
        }

        public string ConfirmLabel
        {
            get { return _confirmLabel.text; }
        }

        /// <summary>대화창을 연다. 이미 열려 있으면 내용만 바꾼다(앞의 동작은 실행되지 않는다).</summary>
        public void Show(string message, Texture2D picture, string confirmLabel, Action onConfirm)
        {
            _message.text = message;
            _confirmLabel.text = confirmLabel;
            _onConfirm = onConfirm;
            if (_picture != null)
            {
                UiKit.Detach(_picture.gameObject);
                _picture = null;
            }

            if (picture != null)
            {
                _picture = UiKit.Picture("Thumb", _pictureSlot, picture, ThumbScale);
                RectTransform pr = _picture.rectTransform;
                pr.anchorMin = new Vector2(0.5f, 0.5f);
                pr.anchorMax = new Vector2(0.5f, 0.5f);
                pr.pivot = new Vector2(0.5f, 0.5f);
                pr.anchoredPosition = Vector2.zero;
            }

            _root.SetActive(true);
        }

        /// <summary>취소: 닫기만 한다.</summary>
        public void Cancel()
        {
            _onConfirm = null;
            _root.SetActive(false);
        }

        private void Confirm()
        {
            Action action = _onConfirm;
            _onConfirm = null;
            _root.SetActive(false);
            if (action != null)
            {
                action();
            }
        }

        /// <summary>실행 버튼을 누른 것처럼 동작한다(테스트용). 열려 있지 않으면 false.</summary>
        public bool InvokeConfirm()
        {
            if (!IsOpen)
            {
                return false;
            }

            Confirm();
            return true;
        }

        /// <summary>취소 버튼을 누른 것처럼 동작한다(테스트용). 열려 있지 않으면 false.</summary>
        public bool InvokeCancel()
        {
            if (!IsOpen)
            {
                return false;
            }

            Cancel();
            return true;
        }
    }
}
