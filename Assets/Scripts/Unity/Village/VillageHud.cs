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
    /// 마을 경제 HUD (docs/specs/m6-8-ui-skin.md §4.6): 오른쪽 위 자원 알약 3개와, 건물을 눌렀을 때 그 건물 주위에 뜨는 메뉴(이름표, 주 버튼, 닫기).
    /// 규칙은 없다. 무엇을 보일지는 Refresh에 넘긴 VillageModel(Core)이 정한다. 건물 상태 문구는 메뉴가 닫혀 있어도 갱신해 둔다.
    /// </summary>
    public sealed class VillageHud
    {
        private sealed class BuildingState
        {
            public string Text = string.Empty;
            public string Action = "village.action.build";
            public bool Interactable;
        }

        private static readonly BuildingType[] Buildings = { BuildingType.LumberYard, BuildingType.Quarry };

        private readonly Action _collect;
        private readonly RectTransform _canvas;
        private readonly Text _wood;
        private readonly Text _stone;
        private readonly Text _gold;
        private readonly RectTransform _menu;
        private readonly RectTransform _tag;
        private readonly Text _tagText;
        private readonly Button _action;
        private readonly Button _close;
        private readonly Action<BuildingType> _levelUp;
        private readonly Dictionary<BuildingType, BuildingState> _states = new Dictionary<BuildingType, BuildingState>();
        private string _resourceText = string.Empty;
        private string _pendingText = string.Empty;
        private BuildingType? _menuType;

        public VillageHud(Transform canvas, Font font, Action collect, Action<BuildingType> levelUp)
        {
            _collect = collect;
            _levelUp = levelUp;
            _canvas = (RectTransform)canvas;
            foreach (BuildingType type in Buildings)
            {
                _states[type] = new BuildingState();
            }

            _gold = Pill(canvas, font, "Gold", ArtManifest.UiSkinIconGold, 0);
            _stone = Pill(canvas, font, "Stone", ArtManifest.UiSkinIconStone, 1);
            _wood = Pill(canvas, font, "Wood", ArtManifest.UiSkinIconWood, 2);

            _menu = UiKit.Rect("BuildingMenu", canvas);
            _menu.anchorMin = _menu.anchorMax = new Vector2(0.5f, 0.5f);

            _tag = UiKit.Rect("Tag", _menu);
            _tag.sizeDelta = UiTheme.VillageMenuTag;
            Image tagImage = _tag.gameObject.AddComponent<Image>();
            UiKit.Skin(tagImage, ArtManifest.UiSkinPanel, 1f);
            _tagText = UiKit.Label("Text", _tag, font, UiTheme.FontMenuSmall, TextAnchor.MiddleCenter);
            _tagText.color = UiTheme.TextDark;
            UiKit.Stretch(_tagText.rectTransform);

            _action = UiKit.SkinButton("Action", _menu, font, UiText.Get("village.action.build"), UiTheme.VillageMenuAction,
                ArtManifest.UiSkinButtonPrimary, InvokeMenuAction);
            _close = UiKit.SkinButton("Close", _menu, font, string.Empty, UiTheme.VillageMenuClose,
                ArtManifest.UiSkinBubble, CloseMenu);
            UiKit.Icon("Cross", _close.transform, ArtManifest.UiIconCross, UiTheme.VillageMenuClose * 0.45f).color = UiTheme.Danger;
            _menu.gameObject.SetActive(false);
        }

        private static Text Pill(Transform canvas, Font font, string name, string iconId, int fromRight)
        {
            Vector2 size = UiTheme.VillagePill;
            RectTransform pill = UiKit.Rect("Pill " + name, canvas);
            pill.anchorMin = pill.anchorMax = pill.pivot = new Vector2(1f, 1f);
            pill.anchoredPosition = new Vector2(-16f - fromRight * (size.x + UiTheme.VillagePillGap), -16f);
            pill.sizeDelta = size;
            Image background = pill.gameObject.AddComponent<Image>();
            background.raycastTarget = false;
            UiKit.Skin(background, ArtManifest.UiSkinPill, 1f);

            Text value = UiKit.Label("Value", pill, font, UiTheme.FontMenu, TextAnchor.MiddleRight);
            UiKit.Stretch(value.rectTransform);
            value.rectTransform.offsetMax = new Vector2(-16f, 0f);

            RectTransform icon = UiKit.Icon("Icon", pill, iconId, UiTheme.VillagePillIcon).rectTransform;
            icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
            icon.anchoredPosition = new Vector2(4f, 0f);
            return value;
        }

        /// <summary>화면 값을 다시 쓴다. 미수령은 호출한 쪽이 계산해서 넘긴다(같은 프레임에 두 번 계산하지 않도록).</summary>
        public void Refresh(VillageModel model, CoreResources balances, CoreResources pending)
        {
            _resourceText = UiText.Format("village.resources", balances.Wood, balances.Stone, balances.Gold);
            _pendingText = UiText.Format("village.pending", pending.Wood, pending.Stone);
            CollectInteractable = !pending.IsZero;
            _wood.text = balances.Wood.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            _stone.text = balances.Stone.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            _gold.text = balances.Gold.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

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

                BuildingState state = _states[type];
                state.Text = UiText.Format("village.row", BuildingName(type), levelText, rate, status);
                state.Action = action;
                // 완료 대기는 눌러서 적용하고, 건설 중에는 아무것도 할 수 없다.
                state.Interactable = phase == BuildPhase.Ready || (phase == BuildPhase.None && model.CanStartBuild(type));
            }

            ApplyMenu();
        }

        // ---- 건물 메뉴 ----

        /// <summary>메뉴가 열려 있는 건물. 닫혀 있으면 null.</summary>
        public BuildingType? MenuType
        {
            get { return _menuType; }
        }

        public void OpenMenu(BuildingType type)
        {
            _menuType = type;
            _menu.gameObject.SetActive(true);
            ApplyMenu();
        }

        public void CloseMenu()
        {
            _menuType = null;
            _menu.gameObject.SetActive(false);
        }

        /// <summary>메뉴를 건물의 화면 위치에 맞춘다. 이름표는 꼭대기 위, 주 버튼은 바닥 아래. 매 프레임 불러도 된다(할당 없음).</summary>
        public void PlaceMenu(Vector2 topScreen, Vector2 bottomScreen)
        {
            Vector2 top;
            Vector2 bottom;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, topScreen, null, out top)
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, bottomScreen, null, out bottom))
            {
                return;
            }

            _tag.anchoredPosition = new Vector2(top.x, top.y + UiTheme.VillageMenuTag.y);
            ((RectTransform)_close.transform).anchoredPosition =
                new Vector2(top.x + UiTheme.VillageMenuTag.x * 0.5f, top.y + UiTheme.VillageMenuTag.y * 1.5f);
            ((RectTransform)_action.transform).anchoredPosition = new Vector2(bottom.x, bottom.y - UiTheme.VillageMenuAction.y);
        }

        /// <summary>메뉴의 주 버튼(건설, 업그레이드, 완료)을 누른다. 닫혀 있으면 아무 일도 없다.</summary>
        public void InvokeMenuAction()
        {
            if (_menuType.HasValue)
            {
                _levelUp(_menuType.Value);
            }
        }

        private void ApplyMenu()
        {
            if (!_menuType.HasValue)
            {
                return;
            }

            BuildingState state = _states[_menuType.Value];
            _tagText.text = state.Text;
            UiKit.SetButtonText(_action, UiText.Get(state.Action));
            _action.interactable = state.Interactable;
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
            get { return _resourceText; }
        }

        public string PendingText
        {
            get { return _pendingText; }
        }

        public bool CollectInteractable { get; private set; }

        public bool LevelUpInteractable(BuildingType type)
        {
            return _states[type].Interactable;
        }

        public string RowText(BuildingType type)
        {
            return _states[type].Text;
        }

        public string LevelUpButtonText(BuildingType type)
        {
            return UiText.Get(_states[type].Action);
        }

        /// <summary>전체 수령(건물 위 미수령 아이콘이나 지어진 건물을 누르는 것과 같은 동작).</summary>
        public void InvokeCollect()
        {
            _collect();
        }

        public void InvokeLevelUp(BuildingType type)
        {
            _levelUp(type);
        }

        /// <summary>알약에 실제로 보이는 글자.</summary>
        public string PillText(ResourceType type)
        {
            return (type == ResourceType.Wood ? _wood : type == ResourceType.Stone ? _stone : _gold).text;
        }

        /// <summary>메뉴의 주 버튼에 실제로 보이는 글자.</summary>
        public string MenuActionText
        {
            get { return _action.GetComponentInChildren<Text>(true).text; }
        }

        public bool MenuActionInteractable
        {
            get { return _action.interactable; }
        }

        /// <summary>메뉴의 주 버튼을 버튼의 onClick으로 누른다. 비활성이면 아무 일도 없다.</summary>
        public void ClickMenuAction()
        {
            if (_menuType.HasValue && _action.interactable)
            {
                _action.onClick.Invoke();
            }
        }

        public void ClickMenuClose()
        {
            _close.onClick.Invoke();
        }

        public string MenuText
        {
            get { return _menuType.HasValue ? _tagText.text : string.Empty; }
        }
    }
}
