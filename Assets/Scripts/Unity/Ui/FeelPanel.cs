using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DBV.Unity
{
    /// <summary>
    /// 효과 조합을 플레이하며 비교하는 임시 패널(docs/specs/_archive/m6-7-combat-feel.md §4.4). 에디터와 개발 빌드에서만 만든다.
    /// 키보드 탐색을 끄고 누른 뒤 선택을 풀어, 공격 키(Space)가 버튼을 누르지 않게 한다.
    /// </summary>
    public sealed class FeelPanel
    {
        private static readonly string[] Rows =
        {
            "play.fx.row.hit_normal", "play.fx.row.hit_boss", "play.fx.row.hurt_normal", "play.fx.row.hurt_slash", "play.fx.row.hurt_slam"
        };

        private static readonly string[] Columns =
        {
            "play.fx.col.hitstop", "play.fx.col.flash", "play.fx.col.knockback", "play.fx.col.shake", "play.fx.col.shockwave",
            "play.fx.col.blink"
        };

        private const float RowHeight = 30f;
        private const float LabelWidth = 190f;
        private const float CellWidth = 90f;
        private const float Pad = 10f;

        private readonly GameObject _panel;
        private readonly Button[,] _cells = new Button[FeelSetting.SituationCount, FeelSetting.EffectCount];
        private readonly Button _scale;
        private readonly Button _ground;
        private readonly Button[] _markers = new Button[FeelSetting.MarkerCount];
        private readonly string[] _markerKeys = new string[FeelSetting.MarkerCount];
        private static readonly Vector2 MarkerSize = new Vector2(150f, 26f);

        /// <summary>쇼크웨이브 열을 뺀 화면 열 번호.</summary>
        private static int Column(int effect)
        {
            return effect > (int)FeelEffect.Shockwave ? effect - 1 : effect;
        }

        public FeelPanel(Transform parent)
        {
            Font font = UiFonts.Get();
            UiKit.EnsureEventSystem();
            Transform root = UiKit.CreateCanvas("FeelPanel", parent).transform;

            Button open = MakeButton("FxOpen", root, font, UiText.Get("play.fx.open"), UiTheme.ButtonSmall, UiTheme.Button, Toggle);
            Place((RectTransform)open.transform, new Vector2(1f, 0.5f), new Vector2(-12f, 0f));

            RectTransform panel = UiKit.Rect("FxGrid", root);
            panel.sizeDelta = new Vector2(LabelWidth + CellWidth * (FeelSetting.EffectCount - 1) + Pad * 2f, RowHeight * (FeelSetting.SituationCount + 4) + Pad * 2f);
            Place(panel, new Vector2(1f, 0.5f), new Vector2(-20f - UiTheme.ButtonSmall.x, 0f));
            Image bg = panel.gameObject.AddComponent<Image>();
            bg.color = UiTheme.PanelBackground;
            UiKit.SkinPanel(bg);
            _panel = panel.gameObject;

            for (int e = 0; e < FeelSetting.EffectCount; e++)
            {
                if (e == (int)FeelEffect.Shockwave)
                {
                    continue; // 쇼크웨이브는 나중에 스킬 이펙트로 쓴다: 패널에서는 숨긴다.
                }

                Cell(UiKit.Label("Col" + e, panel, font, UiTheme.FontSmall, TextAnchor.MiddleCenter), Columns[e], LabelWidth + CellWidth * Column(e), 0, CellWidth);
            }

            for (int s = 0; s < FeelSetting.SituationCount; s++)
            {
                Cell(UiKit.Label("Row" + s, panel, font, UiTheme.FontSmall, TextAnchor.MiddleLeft), Rows[s], 0f, s + 1, LabelWidth);
                for (int e = 0; e < FeelSetting.EffectCount; e++)
                {
                    var situation = (FeelSituation)s;
                    var effect = (FeelEffect)e;
                    Button cell = MakeButton("Fx" + s + "_" + e, panel, font, UiText.Get("play.fx.off"), UiTheme.ButtonSmall, UiTheme.Cancel,
                        () => ToggleCell(situation, effect));
                    cell.interactable = FeelSetting.IsAvailable(situation, effect);
                    Place((RectTransform)cell.transform, new Vector2(0f, 1f),
                        new Vector2(Pad + LabelWidth + CellWidth * Column(e) + (CellWidth - UiTheme.ButtonSmall.x) * 0.5f, -Pad - RowHeight * (s + 1)));
                    cell.gameObject.SetActive(effect != FeelEffect.Shockwave);
                    _cells[s, e] = cell;
                }
            }

            string[] markerKeys = { "play.fx.marker.normal", "play.fx.marker.boss_slash", "play.fx.marker.boss_slam" };
            Cell(UiKit.Label("MarkerRow", panel, font, UiTheme.FontSmall, TextAnchor.MiddleLeft), "play.fx.marker", 0f, FeelSetting.SituationCount + 1, LabelWidth);
            for (int m = 0; m < FeelSetting.MarkerCount; m++)
            {
                var marker = (FeelMarker)m;
                _markers[m] = MakeButton("FxMarker" + m, panel, font, UiText.Get(markerKeys[m]), MarkerSize, UiTheme.Cancel, () =>
                {
                    FeelSetting.SetMarker(marker, !FeelSetting.GetMarker(marker));
                    Refresh();
                });
                _markerKeys[m] = markerKeys[m];
                Place((RectTransform)_markers[m].transform, new Vector2(0f, 1f),
                    new Vector2(Pad + LabelWidth + (MarkerSize.x + 8f) * m, -Pad - RowHeight * (FeelSetting.SituationCount + 1)));
            }

            string[] footer = { "play.fx.reset", "play.fx.all_on", "play.fx.all_off" };
            Action[] actions = { FeelSetting.Reset, () => FeelSetting.SetAll(true), () => FeelSetting.SetAll(false) };
            for (int i = 0; i < footer.Length; i++)
            {
                Action action = actions[i];
                Button b = MakeButton("FxAll" + i, panel, font, UiText.Get(footer[i]), UiTheme.ButtonToggle, UiTheme.Action, () =>
                {
                    action();
                    Refresh();
                });
                Place((RectTransform)b.transform, new Vector2(0f, 1f),
                    new Vector2(Pad + (UiTheme.ButtonToggle.x + 8f) * i, -Pad - RowHeight * (FeelSetting.SituationCount + 2)));
            }

            _scale = MakeButton("FxStopScale", panel, font, UiText.Format("play.fx.stop_scale", FeelSetting.HitStopScale), UiTheme.ButtonToggle,
                UiTheme.Button, () =>
                {
                    FeelSetting.CycleHitStopScale();
                    Refresh();
                });
            Place((RectTransform)_scale.transform, new Vector2(0f, 1f),
                new Vector2(Pad + (UiTheme.ButtonToggle.x + 8f) * footer.Length, -Pad - RowHeight * (FeelSetting.SituationCount + 2)));

            Cell(UiKit.Label("GroundRow", panel, font, UiTheme.FontSmall, TextAnchor.MiddleLeft), "play.fx.ground", 0f, FeelSetting.SituationCount + 3, LabelWidth);
            _ground = MakeButton("FxGround", panel, font, UiText.Get("play.fx.ground.floor"), MarkerSize, UiTheme.Cancel, () =>
            {
                FeelSetting.ToggleIceGround();
                Refresh();
            });
            Place((RectTransform)_ground.transform, new Vector2(0f, 1f),
                new Vector2(Pad + LabelWidth, -Pad - RowHeight * (FeelSetting.SituationCount + 3)));

            _panel.SetActive(false);
            Refresh();
        }

        /// <summary>시험용: 바닥 표시 칸을 누른 것처럼 한다.</summary>
        public void InvokeMarker(FeelMarker marker)
        {
            _markers[(int)marker].onClick.Invoke();
        }

        /// <summary>시험용: 임시 지면 버튼을 누른 것처럼 한다.</summary>
        public void InvokeGround()
        {
            _ground.onClick.Invoke();
        }

        /// <summary>시험용: 히트 스톱 길이 버튼을 누른 것처럼 한다.</summary>
        public void InvokeStopScale()
        {
            _scale.onClick.Invoke();
        }

        public bool IsOpen { get { return _panel.activeSelf; } }

        /// <summary>시험용: 그 칸이 눌리는가.</summary>
        public bool CellEnabled(FeelSituation situation, FeelEffect effect)
        {
            return _cells[(int)situation, (int)effect].interactable;
        }

        /// <summary>시험용: 그 칸을 누른 것처럼 한다.</summary>
        public void InvokeCell(FeelSituation situation, FeelEffect effect)
        {
            _cells[(int)situation, (int)effect].onClick.Invoke();
        }

        public void Toggle()
        {
            _panel.SetActive(!_panel.activeSelf);
            Refresh();
        }

        private void ToggleCell(FeelSituation situation, FeelEffect effect)
        {
            FeelSetting.Set(situation, effect, !FeelSetting.Get(situation, effect));
            Refresh();
        }

        private void Refresh()
        {
            UiKit.SetButtonText(_scale, UiText.Format("play.fx.stop_scale", FeelSetting.HitStopScale));
            UiKit.SetButtonText(_ground, UiText.Get(FeelSetting.IceGround ? "play.fx.ground.ice" : "play.fx.ground.floor"));
            _ground.targetGraphic.color = FeelSetting.IceGround ? UiTheme.Selected : UiTheme.Cancel;
            for (int m = 0; m < FeelSetting.MarkerCount; m++)
            {
                bool shown = FeelSetting.GetMarker((FeelMarker)m);
                _markers[m].targetGraphic.color = shown ? UiTheme.Selected : UiTheme.Cancel;
                UiKit.SetButtonText(_markers[m], UiText.Format(_markerKeys[m], UiText.Get(shown ? "play.fx.on" : "play.fx.off")));
            }

            for (int s = 0; s < FeelSetting.SituationCount; s++)
            {
                for (int e = 0; e < FeelSetting.EffectCount; e++)
                {
                    Button cell = _cells[s, e];
                    var situation = (FeelSituation)s;
                    var effect = (FeelEffect)e;
                    bool on = FeelSetting.Get(situation, effect);
                    cell.targetGraphic.color = on ? UiTheme.Selected : UiTheme.Cancel;
                    UiKit.SetButtonText(cell, FeelSetting.IsAvailable(situation, effect) ? UiText.Get(on ? "play.fx.on" : "play.fx.off") : "-");
                }
            }
        }

        private static Button MakeButton(string name, Transform parent, Font font, string label, Vector2 size, Color color, Action onClick)
        {
            Button button = UiKit.Button(name, parent, font, label, size, color, () =>
            {
                onClick();
                if (EventSystem.current != null)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                }
            });
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }

        private static void Cell(Text text, string key, float x, int row, float width)
        {
            text.text = UiText.Get(key);
            text.rectTransform.sizeDelta = new Vector2(width, RowHeight);
            Place(text.rectTransform, new Vector2(0f, 1f), new Vector2(Pad + x, -Pad - RowHeight * row));
        }

        private static void Place(RectTransform r, Vector2 anchor, Vector2 position)
        {
            r.anchorMin = r.anchorMax = r.pivot = anchor;
            r.anchoredPosition = position;
        }
    }
}
