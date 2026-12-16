using System;
using System.Collections.Generic;
using DBV.Core.Economy;
using DBV.Core.Village;
using UnityEngine;
using UnityEngine.UI;
using CoreResources = DBV.Core.Economy.Resources;

namespace DBV.Unity
{
    /// <summary>
    /// 마을 경제 HUD (docs/specs/_archive/village-economy.md §4.5): 오른쪽 패널에 자원, 미수령과 수령 버튼, 건물 줄(이름, 레벨, 생산, 다음 비용, 버튼).
    /// 규칙은 없다. 무엇을 보일지는 Refresh에 넘긴 VillageModel(Core)이 정한다. 위치는 화면 오른쪽 고정 [임시].
    /// </summary>
    public sealed class VillageHud
    {
        private static readonly BuildingType[] Buildings = { BuildingType.LumberYard, BuildingType.Quarry };

        private readonly RectTransform _panel;
        private readonly Text _resources;
        private readonly Text _pending;
        private readonly Button _collect;
        private readonly Dictionary<BuildingType, Text> _rowText = new Dictionary<BuildingType, Text>();
        private readonly Dictionary<BuildingType, Button> _rowButton = new Dictionary<BuildingType, Button>();

        public VillageHud(Transform canvas, Font font, Action collect, Action<BuildingType> levelUp)
        {
            Vector2 row = UiTheme.VillageBuildingRow;
            float lineHeight = UiTheme.VillageCollectButton.y;
            float height = lineHeight * 2f + UiTheme.VillageRowGap * 3f + (row.y + UiTheme.VillageRowGap) * Buildings.Length;

            _panel = UiKit.Rect("VillageEconomyPanel", canvas);
            _panel.anchorMin = new Vector2(1f, 1f);
            _panel.anchorMax = new Vector2(1f, 1f);
            _panel.pivot = new Vector2(1f, 1f);
            _panel.anchoredPosition = new Vector2(-16f, -UiTheme.VillagePanelTop);
            _panel.sizeDelta = new Vector2(row.x + 16f, height);
            Image background = _panel.gameObject.AddComponent<Image>();
            background.color = UiTheme.Dim;
            UiKit.SkinPanel(background);
            background.raycastTarget = false;

            float y = -UiTheme.VillageRowGap;
            _resources = UiKit.Label("Resources", _panel, font, UiTheme.FontBody, TextAnchor.MiddleLeft);
            PlaceLine(_resources.rectTransform, y, row.x, lineHeight);
            y -= lineHeight + UiTheme.VillageRowGap;

            _pending = UiKit.Label("Pending", _panel, font, UiTheme.FontSmall, TextAnchor.MiddleLeft);
            PlaceLine(_pending.rectTransform, y, row.x - UiTheme.VillageCollectButton.x - 8f, lineHeight);
            _collect = UiKit.Button("Collect", _panel, font, UiText.Get("village.collect"), UiTheme.VillageCollectButton, UiTheme.Action,
                collect);
            PlaceRight((RectTransform)_collect.transform, y);
            y -= lineHeight + UiTheme.VillageRowGap * 2f;

            foreach (BuildingType type in Buildings)
            {
                BuildingType captured = type;
                RectTransform rowRect = UiKit.Rect("Row " + type, _panel);
                PlaceLine(rowRect, y, row.x, row.y);
                Image rowImage = rowRect.gameObject.AddComponent<Image>();
                rowImage.color = UiTheme.Row;
                rowImage.raycastTarget = false;

                Text text = UiKit.Label("Text", rowRect, font, UiTheme.FontSmall, TextAnchor.MiddleLeft);
                text.rectTransform.anchorMin = new Vector2(0f, 0f);
                text.rectTransform.anchorMax = new Vector2(1f, 1f);
                text.rectTransform.offsetMin = new Vector2(8f, 0f);
                text.rectTransform.offsetMax = new Vector2(-UiTheme.VillageRowButton.x - 12f, 0f);
                _rowText[type] = text;

                Button button = UiKit.Button("LevelUp", rowRect, font, UiText.Get("village.action.build"), UiTheme.VillageRowButton,
                    UiTheme.Action, () => levelUp(captured));
                RectTransform br = (RectTransform)button.transform;
                br.anchorMin = new Vector2(1f, 0.5f);
                br.anchorMax = new Vector2(1f, 0.5f);
                br.pivot = new Vector2(1f, 0.5f);
                br.anchoredPosition = new Vector2(-6f, 0f);
                _rowButton[type] = button;
                y -= row.y + UiTheme.VillageRowGap;
            }
        }

        private void PlaceLine(RectTransform r, float y, float width, float height)
        {
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(8f, y);
            r.sizeDelta = new Vector2(width, height);
        }

        private static void PlaceRight(RectTransform r, float y)
        {
            r.anchorMin = new Vector2(1f, 1f);
            r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(1f, 1f);
            r.anchoredPosition = new Vector2(-8f, y);
        }

        /// <summary>화면 값을 다시 쓴다. 미수령은 호출한 쪽이 계산해서 넘긴다(같은 프레임에 두 번 계산하지 않도록).</summary>
        public void Refresh(VillageModel model, CoreResources balances, CoreResources pending)
        {
            _resources.text = UiText.Format("village.resources", balances.Wood, balances.Stone, balances.Gold);
            _pending.text = UiText.Format("village.pending", pending.Wood, pending.Stone);
            _collect.interactable = !pending.IsZero;
            UiKit.SetButtonText(_collect, UiText.Get("village.collect"));

            foreach (BuildingType type in Buildings)
            {
                int level = model.Level(type);
                string levelText = level > 0 ? UiText.Format("village.level", level) : UiText.Get("village.unbuilt");
                string rateKey = VillageModel.Output(type) == ResourceType.Wood ? "village.rate.wood" : "village.rate.stone";
                string rate = UiText.Format(rateKey, model.CurrentProductionPerHour(type));
                bool max = model.IsMaxLevel(type);
                BuildPhase phase = model.Phase(type);
                string status;
                string action;
                if (phase == BuildPhase.Building)
                {
                    status = UiText.Format("village.build.remaining", TimeText(model.BuildRemaining(type)));
                    action = "village.action.building";
                }
                else if (phase == BuildPhase.Ready)
                {
                    status = UiText.Get("village.build.ready");
                    action = "village.action.complete";
                }
                else
                {
                    status = max ? UiText.Get("village.cost.max") : UiText.Format("village.cost", model.NextLevelCost(type).Wood);
                    action = max ? "village.action.max" : level == 0 ? "village.action.build" : "village.action.upgrade";
                }

                _rowText[type].text = UiText.Format("village.row", BuildingName(type), levelText, rate, status);
                UiKit.SetButtonText(_rowButton[type], UiText.Get(action));
                // 완료 대기는 눌러서 적용하고, 건설 중에는 아무것도 할 수 없다.
                _rowButton[type].interactable = phase == BuildPhase.Ready || (phase == BuildPhase.None && model.CanStartBuild(type));
            }
        }

        /// <summary>남은 건설 시간 "H:MM:SS". 1초 미만은 올려서 보여 준다(0:00:00이 건설 중에 뜨지 않게).</summary>
        public static string TimeText(TimeSpan left)
        {
            long seconds = (left.Ticks + TimeSpan.TicksPerSecond - 1) / TimeSpan.TicksPerSecond;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}",
                seconds / 3600, seconds / 60 % 60, seconds % 60);
        }

        public static string BuildingName(BuildingType type)
        {
            return UiText.Get(type == BuildingType.LumberYard ? "village.building.lumber_yard" : "village.building.quarry");
        }

        // ---- 시험 훅 (PlayTests는 UnityEngine.UI를 참조하지 않는다) ----

        public string ResourceText
        {
            get { return _resources.text; }
        }

        public string PendingText
        {
            get { return _pending.text; }
        }

        public bool CollectInteractable
        {
            get { return _collect.interactable; }
        }

        public bool LevelUpInteractable(BuildingType type)
        {
            return _rowButton[type].interactable;
        }

        public string RowText(BuildingType type)
        {
            return _rowText[type].text;
        }

        public string LevelUpButtonText(BuildingType type)
        {
            Text label = _rowButton[type].GetComponentInChildren<Text>(true);
            return label != null ? label.text : null;
        }

        public void InvokeCollect()
        {
            _collect.onClick.Invoke();
        }

        public void InvokeLevelUp(BuildingType type)
        {
            _rowButton[type].onClick.Invoke();
        }
    }
}
