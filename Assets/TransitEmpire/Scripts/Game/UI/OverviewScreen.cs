using System;
using System.Collections.Generic;
using TMPro;
using TransitEmpire.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>
    /// The company at a glance, full screen: totals across the top; every station in a sortable,
    /// filterable list (best, weakest, ready to upgrade, near a star, crowded) with its income, stars
    /// and the upgrade it should get next, buyable from the row; and on the right the best buys of
    /// the whole railway, ranked by how quickly they pay for themselves, with one-tap smart spending.
    /// </summary>
    public sealed class OverviewScreen : MonoBehaviour, IModal
    {
        private enum Filter { All, Best, Weakest, ToUpgrade, NearStar, Crowded }

        private static readonly string[] FilterNames = { "All", "Best", "Weakest", "Ready to upgrade", "Near a star", "Crowded" };
        private const int RowCap = 60;
        private const float RowHeight = 118f, BuyRowHeight = 104f;

        private RectTransform _root, _list, _buys, _tabsRow;
        private CanvasGroup _group;
        private ScrollRect _listScroll;
        private TextMeshProUGUI _subtitle, _emptyHint;
        private readonly TextMeshProUGUI[] _tileValue = new TextMeshProUGUI[6];
        private readonly TextMeshProUGUI[] _tileCaption = new TextMeshProUGUI[6];
        private readonly List<UiButton> _tabs = new List<UiButton>();
        private readonly List<Row> _rows = new List<Row>();
        private readonly List<(UiButton button, UpgradeOption option)> _buyButtons = new List<(UiButton, UpgradeOption)>();
        private UiButton _showAll;
        private Filter _filter = Filter.All;
        private bool _showEverything;
        private List<StationReport> _reports = new List<StationReport>();
        private float _refresh, _buysRefresh;
        public bool IsOpen { get; private set; }

        private sealed class Row
        {
            public int StationId;
            public RectTransform Rect;
            public TextMeshProUGUI Name, Info, Income, Share, StarHint, AdviceTitle, AdviceReason;
            public Image Bar;
            public Image[] Stars;
            public UiButton Buy;
            public UpgradeOption Advice;
        }

        public static OverviewScreen Create(Transform host)
        {
            OverviewScreen s = host.gameObject.AddComponent<OverviewScreen>();
            s.Build();
            return s;
        }

        // ------------------------------------------------------------------ construction

        private void Build()
        {
            _root = UiFactory.Rect("Overview", Game.Ui.OverlayRoot).Stretch();
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            Image back = UiFactory.Image("Backdrop", _root, null, new Color(UiTheme.Panel.r * 0.8f, UiTheme.Panel.g * 0.8f, UiTheme.Panel.b * 0.8f, 0.985f), true);
            back.rectTransform.Stretch();

            // Keep clear of the notch in landscape.
            float inset = 0f;
            if (Screen.width > 0)
                inset = Mathf.Max(Screen.safeArea.xMin, Screen.width - Screen.safeArea.xMax) / Screen.width * UiRoot.ReferenceWidth * 0.8f;
            RectTransform frame = UiFactory.Rect("Frame", _root).Stretch(36f + inset, 36f + inset, 24f, 20f);

            Image icon = UiFactory.Icon("Icon", frame, "list", 48f, UiTheme.Accent);
            icon.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(4f, -14f), new Vector2(48f, 48f));
            TextMeshProUGUI title = UiFactory.Text("Title", frame, "Your railway", 46f, FontWeight.Bold);
            title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(68f, -2f), new Vector2(900f, 60f));
            _subtitle = UiFactory.Caption("Subtitle", frame, "", 20f);
            _subtitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(70f, -60f), new Vector2(1200f, 30f));
            UiButton close = UiFactory.Button("Close", frame, null, "close", ButtonStyle.Icon, Close);
            ((RectTransform)close.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(84f, 84f));
            close.Sound = "close";

            // Summary tiles.
            RectTransform tiles = UiFactory.Rect("Tiles", frame);
            tiles.anchorMin = new Vector2(0f, 1f);
            tiles.anchorMax = new Vector2(1f, 1f);
            tiles.pivot = new Vector2(0.5f, 1f);
            tiles.sizeDelta = new Vector2(0f, 106f);
            tiles.anchoredPosition = new Vector2(0f, -104f);
            string[] captions = { "STATIONS", "INCOME / MIN", "BEST STATION", "STARS", "READY TO BUY", "CROWDED" };
            for (int i = 0; i < 6; i++)
            {
                Image tile = UiFactory.Panel("Tile", tiles, UiTheme.PanelRaised, false);
                RectTransform rt = (RectTransform)tile.transform.parent;
                rt.anchorMin = new Vector2(i / 6f, 0f);
                rt.anchorMax = new Vector2((i + 1) / 6f, 1f);
                rt.offsetMin = new Vector2(i == 0 ? 0f : 7f, 0f);
                rt.offsetMax = new Vector2(i == 5 ? 0f : -7f, 0f);
                _tileCaption[i] = UiFactory.Caption("Caption", rt, captions[i], 16f, UiTheme.TextMuted);
                _tileCaption[i].rectTransform.Stretch(18f, 12f, 12f, 66f);
                _tileValue[i] = UiFactory.Text("Value", rt, "", 32f, FontWeight.Bold, UiTheme.Text);
                _tileValue[i].rectTransform.Stretch(18f, 12f, 40f, 12f);
                _tileValue[i].textWrappingMode = TextWrappingModes.NoWrap;
                _tileValue[i].overflowMode = TextOverflowModes.Ellipsis;
                TextScale.AutoSize(_tileValue[i], 18f, 32f);
            }

            // Left: the stations. Right: best buys.
            RectTransform left = UiFactory.Rect("Stations", frame);
            left.anchorMin = new Vector2(0f, 0f);
            left.anchorMax = new Vector2(0.64f, 1f);
            left.offsetMin = new Vector2(0f, 0f);
            left.offsetMax = new Vector2(-10f, -228f);
            RectTransform right = UiFactory.Rect("Best Buys", frame);
            right.anchorMin = new Vector2(0.64f, 0f);
            right.anchorMax = new Vector2(1f, 1f);
            right.offsetMin = new Vector2(10f, 0f);
            right.offsetMax = new Vector2(0f, -228f);

            _tabsRow = UiFactory.Rect("Tabs", left);
            _tabsRow.anchorMin = new Vector2(0f, 1f);
            _tabsRow.anchorMax = new Vector2(1f, 1f);
            _tabsRow.pivot = new Vector2(0.5f, 1f);
            _tabsRow.sizeDelta = new Vector2(0f, 62f);
            var h = _tabsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8f;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            for (int i = 0; i < FilterNames.Length; i++)
            {
                var f = (Filter)i;
                UiButton tab = UiFactory.Button("Tab", _tabsRow, FilterNames[i], null, ButtonStyle.Secondary, () => SetFilter(f));
                TextScale.Size(tab.Label, 19f);
                tab.Label.rectTransform.Stretch(8f, 8f, 0f, 0f);
                tab.Label.textWrappingMode = TextWrappingModes.NoWrap;
                TextScale.AutoSize(tab.Label, 13f, 19f);
                _tabs.Add(tab);
            }

            _list = ScrollColumn(left, 74f, out _listScroll);
            _emptyHint = UiFactory.Text("Empty", left, "", 22f, FontWeight.Regular, UiTheme.TextMuted, TextAlignmentOptions.Center);
            _emptyHint.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 120f));
            _emptyHint.textWrappingMode = TextWrappingModes.Normal;

            Image buysPanel = UiFactory.Panel("Panel", right, UiTheme.Panel, false);
            ((RectTransform)buysPanel.transform.parent).Stretch();
            TextMeshProUGUI buysTitle = UiFactory.Text("Title", right, "Best buys", 30f, FontWeight.SemiBold);
            buysTitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -14f), new Vector2(400f, 40f));
            TextMeshProUGUI buysHint = UiFactory.Caption("Hint", right, "WHAT PAYS FOR ITSELF SOONEST (ESTIMATED)", 15f, UiTheme.TextMuted);
            buysHint.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -54f), new Vector2(560f, 24f));
            TextScale.AutoSize(buysHint, 11f, 15f);

            RectTransform spend = UiFactory.Rect("Spend", right);
            spend.anchorMin = new Vector2(0f, 0f);
            spend.anchorMax = new Vector2(1f, 0f);
            spend.pivot = new Vector2(0.5f, 0f);
            spend.sizeDelta = new Vector2(-28f, 132f);
            spend.anchoredPosition = new Vector2(0f, 14f);
            TextMeshProUGUI spendTitle = UiFactory.Caption("Caption", spend, "SMART UPGRADE: BEST PAYBACK FIRST, EVERY STATION AND THE FLEET", 14f, UiTheme.TextMuted);
            spendTitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(4f, 0f), new Vector2(600f, 24f));
            TextScale.AutoSize(spendTitle, 10f, 14f);
            float[] shares = { 0.25f, 0.5f, 1f };
            string[] labels = { "Spend 25%", "Spend 50%", "Spend all" };
            for (int i = 0; i < 3; i++)
            {
                float share = shares[i];
                UiButton b = UiFactory.Button("Spend", spend, labels[i], i == 2 ? "upgrade" : null, i == 1 ? ButtonStyle.Primary : ButtonStyle.Secondary, () => SmartUpgrade(share));
                RectTransform rt = (RectTransform)b.transform;
                rt.anchorMin = new Vector2(i / 3f, 0f);
                rt.anchorMax = new Vector2((i + 1) / 3f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.offsetMin = new Vector2(i == 0 ? 0f : 5f, 0f);
                rt.offsetMax = new Vector2(i == 2 ? 0f : -5f, 0f);
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, 84f);
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, 6f);
                TextScale.Size(b.Label, 22f);
                if (b.IconImage != null) b.IconImage.rectTransform.sizeDelta = new Vector2(30f, 30f);
                b.Sound = "purchase";
            }

            RectTransform buysArea = UiFactory.Rect("Area", right).Stretch(12f, 12f, 88f, 156f);
            _buys = ScrollColumn(buysArea, 0f, out _);

            _root.gameObject.SetActive(false);
        }

        private static RectTransform ScrollColumn(RectTransform parent, float top, out ScrollRect scroll)
        {
            RectTransform viewport = UiFactory.Rect("Viewport", parent).Stretch(0f, 0f, top, 0f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            RectTransform content = UiFactory.Rect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10f;
            layout.padding = new RectOffset(2, 2, 2, 24);
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30f;
            scroll.decelerationRate = 0.12f;
            return content;
        }

        private static void Fix(Component c, float height)
        {
            LayoutElement le = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = height;
        }

        private static void Span(RectTransform rt, float x0, float x1, float y0, float y1, float padL = 0f, float padR = 0f)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(padL, 0f);
            rt.offsetMax = new Vector2(-padR, 0f);
        }

        // ------------------------------------------------------------------ open / close

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            Game.Ui.PushModal(this);
            Game.Audio?.Play("open");
            _showEverything = false;
            Rebuild(true);
            RebuildBuys();
            Tweens.To(0f, 1f, 0.35f, t =>
            {
                if (_group == null) return;
                _group.alpha = t;
                float s = Mathf.Lerp(0.97f, 1f, t);
                _root.localScale = new Vector3(s, s, 1f);
            }, Ease.OutCubic, owner: this);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Game.Ui.PopModal(this);
            Tweens.To(1f, 0f, 0.2f, t => { if (_group != null) _group.alpha = t; }, Ease.InCubic,
                () => { if (!IsOpen && _root != null) _root.gameObject.SetActive(false); }, owner: this);
        }

        private void SetFilter(Filter f)
        {
            _filter = f;
            _showEverything = false;
            Rebuild(true);
            _listScroll.verticalNormalizedPosition = 1f;
        }

        // ------------------------------------------------------------------ station list

        private List<StationReport> Filtered()
        {
            var list = new List<StationReport>();
            foreach (StationReport r in _reports)
            {
                switch (_filter)
                {
                    case Filter.ToUpgrade: if (r.AffordableUpgrades == 0) continue; break;
                    case Filter.NearStar: if (!r.NearStar) continue; break;
                    case Filter.Crowded: if (!r.Crowded) continue; break;
                }
                list.Add(r);
            }
            switch (_filter)
            {
                case Filter.Weakest: list.Sort((a, b) => a.IncomePerMinute.CompareTo(b.IncomePerMinute)); break;
                case Filter.ToUpgrade: list.Sort((a, b) => a.Advice.PaybackSeconds.CompareTo(b.Advice.PaybackSeconds)); break;
                case Filter.NearStar: list.Sort((a, b) => a.LevelsToStar != b.LevelsToStar ? a.LevelsToStar.CompareTo(b.LevelsToStar) : b.IncomePerMinute.CompareTo(a.IncomePerMinute)); break;
                case Filter.Crowded: list.Sort((a, b) => b.Crowding.CompareTo(a.Crowding)); break;
                default: list.Sort((a, b) => b.IncomePerMinute.CompareTo(a.IncomePerMinute)); break;
            }
            if (_filter == Filter.Best && list.Count > 10) list.RemoveRange(10, list.Count - 10);
            if (_filter == Filter.Weakest && list.Count > 10) list.RemoveRange(10, list.Count - 10);
            return list;
        }

        /// <summary>Recomputes every report; with <paramref name="layout"/> also rebuilds and re-sorts the rows.</summary>
        private void Rebuild(bool layout)
        {
            GameSimulation sim = Game.Sim;
            _reports = StationAdvisor.Build(sim, 12, BuyLimit(sim), out _best);
            UpdateHeader(sim);
            if (!layout)
            {
                foreach (Row row in _rows) Fill(row, sim);
                return;
            }
            for (int i = _list.childCount - 1; i >= 0; i--) Destroy(_list.GetChild(i).gameObject);
            _rows.Clear();
            _showAll = null;
            List<StationReport> shown = Filtered();
            int count = _showEverything ? shown.Count : Mathf.Min(shown.Count, RowCap);
            for (int i = 0; i < count; i++) _rows.Add(CreateRow(shown[i].Station.Id, i + 1));
            foreach (Row row in _rows) Fill(row, sim);
            if (count < shown.Count)
            {
                _showAll = UiFactory.Button("Show All", _list, $"Show all {shown.Count} stations", null, ButtonStyle.Ghost, () => { _showEverything = true; Rebuild(true); });
                Fix(_showAll, 70f);
                TextScale.Size(_showAll.Label, 21f);
            }
            _emptyHint.text = count > 0 ? "" : _filter == Filter.Crowded ? "No station is turning travellers away."
                : _filter == Filter.NearStar ? "No station is within a few upgrades of its next star."
                : _filter == Filter.ToUpgrade ? "Nothing is affordable right now. Best buys on the right show what is coming." : "";

            // Tab labels carry their counts.
            int crowded = 0, near = 0, ready = 0;
            foreach (StationReport r in _reports)
            {
                if (r.Crowded) crowded++;
                if (r.NearStar) near++;
                if (r.AffordableUpgrades > 0) ready++;
            }
            for (int i = 0; i < _tabs.Count; i++)
            {
                string label = FilterNames[i];
                if ((Filter)i == Filter.ToUpgrade) label += $" ({ready})";
                if ((Filter)i == Filter.NearStar) label += $" ({near})";
                if ((Filter)i == Filter.Crowded) label += $" ({crowded})";
                _tabs[i].SetLabel(label);
                bool on = (Filter)i == _filter;
                _tabs[i].BaseColor = on ? UiTheme.Accent.WithAlpha(0.28f) : UiTheme.PanelRaised;
                _tabs[i].Background.color = _tabs[i].BaseColor;
                _tabs[i].Label.color = on ? UiTheme.Accent : UiTheme.TextSecondary;
            }
        }

        private Row CreateRow(int stationId, int rank)
        {
            GameSimulation sim = Game.Sim;
            Station s = sim.Network.Stations[stationId];
            ThemeDefinition theme = sim.Data.Themes[s.ThemeIndex];
            Image panel = UiFactory.Panel("Row", _list, UiTheme.PanelRaised, false);
            RectTransform rt = (RectTransform)panel.transform.parent;
            Fix(rt, RowHeight);
            var row = new Row { StationId = stationId, Rect = rt };

            // Tapping the row opens the station's full sheet (every upgrade, landmarks, lines).
            var tap = rt.gameObject.AddComponent<UiButton>();
            tap.Background = panel;
            tap.BaseColor = panel.color;
            tap.Squash = false;
            tap.Clicked += () => Game.Ui.Hud.StationPanel.Open(stationId);

            Image stripe = UiFactory.Image("Stripe", rt, Game.Sprites.Pill, Conversions.Hex(theme.color));
            stripe.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(6f, RowHeight - 34f));

            RectTransform nameBlock = UiFactory.Rect("Name", rt);
            Span(nameBlock, 0f, 0.36f, 0f, 1f, 30f, 6f);
            row.Name = UiFactory.Text("Name", nameBlock, $"<color=#5E6C76>{rank}</color>  {s.Name}", 27f, FontWeight.SemiBold);
            row.Name.rectTransform.Stretch(0f, 0f, 16f, 56f);
            row.Name.textWrappingMode = TextWrappingModes.NoWrap;
            row.Name.overflowMode = TextOverflowModes.Ellipsis;
            row.Info = UiFactory.Text("Info", nameBlock, "", 17f, FontWeight.Regular, UiTheme.TextMuted);
            row.Info.rectTransform.Stretch(0f, 0f, 56f, 8f);
            row.Info.textWrappingMode = TextWrappingModes.Normal;
            row.Info.overflowMode = TextOverflowModes.Ellipsis;

            RectTransform starBlock = UiFactory.Rect("Stars", rt);
            Span(starBlock, 0.36f, 0.5f, 0f, 1f, 4f, 4f);
            row.Stars = new Image[sim.Stars.MaxStars];
            for (int i = 0; i < row.Stars.Length; i++)
            {
                Image star = UiFactory.Icon("Star", starBlock, "star", 22f, UiTheme.TextMuted);
                star.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(i * 24f, -26f), new Vector2(22f, 22f));
                row.Stars[i] = star;
            }
            row.StarHint = UiFactory.Caption("Hint", starBlock, "", 15f, UiTheme.TextMuted);
            row.StarHint.rectTransform.Stretch(0f, 0f, 58f, 16f);

            RectTransform incomeBlock = UiFactory.Rect("Income", rt);
            Span(incomeBlock, 0.5f, 0.66f, 0f, 1f, 6f, 10f);
            row.Income = UiFactory.Text("Income", incomeBlock, "", 25f, FontWeight.Bold, UiTheme.Text);
            row.Income.rectTransform.Stretch(0f, 0f, 16f, 60f);
            row.Income.textWrappingMode = TextWrappingModes.NoWrap;
            row.Bar = UiFactory.ProgressBar("Bar", incomeBlock, UiTheme.Positive, out Image track);
            RectTransform barRt = (RectTransform)row.Bar.transform.parent;
            barRt.anchorMin = new Vector2(0f, 0f);
            barRt.anchorMax = new Vector2(1f, 0f);
            barRt.pivot = new Vector2(0.5f, 0f);
            barRt.sizeDelta = new Vector2(0f, 8f);
            barRt.anchoredPosition = new Vector2(0f, 46f);
            track.color = new Color(1f, 1f, 1f, 0.06f);
            row.Share = UiFactory.Caption("Share", incomeBlock, "", 15f, UiTheme.TextMuted);
            row.Share.rectTransform.Stretch(0f, 0f, 76f, 12f);

            RectTransform adviceBlock = UiFactory.Rect("Advice", rt);
            Span(adviceBlock, 0.66f, 1f, 0f, 1f, 6f, 16f);
            row.AdviceTitle = UiFactory.Text("Title", adviceBlock, "", 20f, FontWeight.SemiBold, UiTheme.Text);
            row.AdviceTitle.rectTransform.Stretch(0f, 150f, 18f, 58f);
            row.AdviceTitle.textWrappingMode = TextWrappingModes.NoWrap;
            row.AdviceTitle.overflowMode = TextOverflowModes.Ellipsis;
            row.AdviceReason = UiFactory.Text("Reason", adviceBlock, "", 16f, FontWeight.Regular, UiTheme.TextMuted);
            row.AdviceReason.rectTransform.Stretch(0f, 150f, 56f, 10f);
            row.AdviceReason.textWrappingMode = TextWrappingModes.Normal;
            row.AdviceReason.overflowMode = TextOverflowModes.Ellipsis;
            row.Buy = UiFactory.Button("Buy", adviceBlock, "", null, ButtonStyle.Primary, () => BuyAdvice(row));
            ((RectTransform)row.Buy.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(140f, 70f));
            TextScale.Size(row.Buy.Label, 20f);
            row.Buy.Label.rectTransform.Stretch(8f, 8f, 0f, 0f);
            TextScale.AutoSize(row.Buy.Label, 13f, 20f);
            row.Buy.Sound = "purchase";
            return row;
        }

        private StationReport ReportOf(int stationId) =>
            stationId >= 0 && stationId < _reports.Count && _reports[stationId].Station.Id == stationId ? _reports[stationId] : null;

        private void Fill(Row row, GameSimulation sim)
        {
            StationReport r = ReportOf(row.StationId);
            if (r == null || row.Rect == null) return;
            Station s = r.Station;
            ThemeDefinition theme = sim.Data.Themes[s.ThemeIndex];
            string info = $"Level {r.CityLevel}  ·  {theme.cityLabel ?? theme.name}  ·  {sim.World.Continents[s.ContinentId].Name}";
            if (r.Find.Rarity != FindRarity.Common)
                info += $"  ·  <color=#{ColorUtility.ToHtmlStringRGB(MomentumHud.RarityColor(r.Find.Rarity))}>{r.Find.Name}</color>";
            if (r.Crowded) info += $"  ·  <color=#D9776B>CROWDED {r.Crowding * 100f:0}%</color>";
            row.Info.text = info;

            for (int i = 0; i < row.Stars.Length; i++) row.Stars[i].color = i < r.Stars ? UiTheme.Accent : new Color(1f, 1f, 1f, 0.12f);
            row.StarHint.text = r.LevelsToStar < 0 ? "ALL STARS" : r.LevelsToStar == 1 ? "1 LEVEL TO NEXT STAR" : $"{r.LevelsToStar} LEVELS TO NEXT STAR";
            row.StarHint.color = r.NearStar ? UiTheme.Accent : UiTheme.TextMuted;

            double best = 1;
            foreach (StationReport x in _reports) best = Math.Max(best, x.IncomePerMinute);
            row.Income.text = NumberFormat.MoneyShort(r.IncomePerMinute) + "<size=70%><color=#8496A2> /min</color></size>";
            row.Bar.fillAmount = Mathf.Clamp01((float)(r.IncomePerMinute / best));
            row.Share.text = $"{r.Share * 100:0.#}% OF ALL STATION INCOME";

            row.Advice = r.Advice;
            if (r.Advice.Valid)
            {
                row.AdviceTitle.text = r.Advice.Definition.name;
                string payback = r.Advice.GainPerMinute > 0
                    ? $"≈ +{NumberFormat.MoneyShort(r.Advice.GainPerMinute)}/min, back in {NumberFormat.Duration((float)Math.Min(r.Advice.PaybackSeconds, 360000))}"
                    : "";
                row.AdviceReason.text = r.Advice.Reason + (payback.Length > 0 ? "  ·  " + payback : "");
                row.AdviceReason.color = r.Advice.EarnsStar || r.Crowded ? UiTheme.Accent : UiTheme.TextMuted;
                row.Buy.gameObject.SetActive(true);
                row.Buy.SetLabel(NumberFormat.MoneyShort(r.Advice.Cost));
                row.Buy.Interactable = sim.CanAfford(r.Advice.Cost);
            }
            else
            {
                row.AdviceTitle.text = "Fully upgraded";
                row.AdviceReason.text = "Every station upgrade here is at its limit for now.";
                row.AdviceReason.color = UiTheme.TextMuted;
                row.Buy.gameObject.SetActive(false);
            }
        }

        private void BuyAdvice(Row row)
        {
            GameSimulation sim = Game.Sim;
            if (!row.Advice.Valid || !sim.TryPurchaseUpgrade(row.Advice.Definition.id, row.StationId))
            {
                row.Buy.Shake();
                return;
            }
            Game.Ui.Floating.SpawnCanvas(row.Rect, new Vector2(row.Rect.rect.width * 0.32f, 10f), "−" + NumberFormat.MoneyShort(row.Advice.Cost), UiTheme.Accent);
            Rebuild(false);
            _buysRefresh = 0.01f;
        }

        // ------------------------------------------------------------------ best buys

        private void RebuildBuys()
        {
            for (int i = _buys.childCount - 1; i >= 0; i--) Destroy(_buys.GetChild(i).gameObject);
            _buyButtons.Clear();
            List<UpgradeOption> best = _best ?? new List<UpgradeOption>();
            if (best.Count == 0)
            {
                TextMeshProUGUI t = UiFactory.Text("Empty", _buys, "Nothing that adds income is within reach yet. Explore, or wait a minute.", 20f, FontWeight.Regular, UiTheme.TextMuted);
                t.textWrappingMode = TextWrappingModes.Normal;
                Fix(t, 90f);
                return;
            }
            for (int i = 0; i < best.Count; i++) CreateBuyRow(best[i], i == 0);
        }

        private void CreateBuyRow(UpgradeOption o, bool top)
        {
            GameSimulation sim = Game.Sim;
            Image panel = UiFactory.Panel("Buy", _buys, top ? new Color(0.24f, 0.22f, 0.17f, 0.9f) : UiTheme.PanelRaised, false);
            RectTransform rt = (RectTransform)panel.transform.parent;
            Fix(rt, BuyRowHeight);
            Image icon = UiFactory.Icon("Icon", rt, o.Definition.icon, 38f, UiTheme.Accent);
            icon.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(38f, 0f), new Vector2(38f, 38f));
            string where = o.Global ? "Whole railway" : sim.Network.Stations[o.StationId].Name;
            TextMeshProUGUI name = UiFactory.Text("Name", rt, $"{o.Definition.name}<size=75%><color=#8496A2>  ·  {where}</color></size>", 21f, FontWeight.SemiBold);
            name.rectTransform.Stretch(72f, 150f, 12f, 52f);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.overflowMode = TextOverflowModes.Ellipsis;
            string star = o.EarnsStar ? "  ·  <color=#E3B66C>earns a star</color>" : "";
            TextMeshProUGUI gain = UiFactory.Text("Gain", rt,
                $"≈ +{NumberFormat.MoneyShort(o.GainPerMinute)}/min  ·  back in {NumberFormat.Duration((float)Math.Min(o.PaybackSeconds, 360000))}{star}", 16f, FontWeight.Medium, UiTheme.Positive);
            gain.rectTransform.Stretch(72f, 150f, 52f, 12f);
            gain.textWrappingMode = TextWrappingModes.NoWrap;
            gain.overflowMode = TextOverflowModes.Ellipsis;
            UiButton buy = UiFactory.Button("Buy", rt, NumberFormat.MoneyShort(o.Cost), null, top ? ButtonStyle.Primary : ButtonStyle.Secondary, null);
            ((RectTransform)buy.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(128f, 64f));
            TextScale.Size(buy.Label, 19f);
            buy.Label.rectTransform.Stretch(8f, 8f, 0f, 0f);
            TextScale.AutoSize(buy.Label, 12f, 19f);
            buy.Sound = "purchase";
            buy.Clicked += () =>
            {
                if (!Game.Sim.TryPurchaseUpgrade(o.Definition.id, o.StationId)) { buy.Shake(); return; }
                Game.Ui.Floating.SpawnCanvas(rt, new Vector2(0f, 10f), "−" + NumberFormat.MoneyShort(o.Cost), UiTheme.Accent);
                Rebuild(false);
                _buysRefresh = 0.35f;
            };
            buy.Interactable = sim.CanAfford(o.Cost);
            _buyButtons.Add((buy, o));
        }

        private void SmartUpgrade(float share)
        {
            GameSimulation sim = Game.Sim;
            var ids = new List<int>(sim.Network.Stations.Count);
            foreach (Station s in sim.Network.Stations) ids.Add(s.Id);
            double before = 0;
            foreach (UpgradeOption o in StationAdvisor.BestBuys(sim, 1, double.MaxValue)) before = o.PaybackSeconds;
            int bought = StationAdvisor.UpgradeMany(sim, ids, true, sim.Money * share, out double spent);
            if (bought == 0)
            {
                Game.Ui.Toasts.Show("info", "Nothing bought", "No upgrade that adds income fits that budget yet.", UiTheme.TextSecondary, 3.5f);
                return;
            }
            Game.Ui.Toasts.Show("upgrade", $"{bought} upgrade{(bought == 1 ? "" : "s")} bought",
                $"Best payback first, for {NumberFormat.Money(spent)}. The trains will show the difference over the next minute.", UiTheme.Accent, 4.5f);
            Game.Ui.Celebrate(Mathf.Clamp(bought * 3, 20, 70));
            Game.Session.SaveNow();
            Rebuild(false);
            RebuildBuys();
        }

        // ------------------------------------------------------------------ header and live values

        private void UpdateHeader(GameSimulation sim)
        {
            int stars = 0, ready = 0, crowded = 0;
            StationReport best = null;
            foreach (StationReport r in _reports)
            {
                stars += r.Stars;
                ready += r.AffordableUpgrades;
                if (r.Crowded) crowded++;
                if (best == null || r.IncomePerMinute > best.IncomePerMinute) best = r;
            }
            _tileValue[0].text = NumberFormat.Count(sim.Network.Stations.Count);
            _tileValue[1].text = NumberFormat.MoneyShort(sim.Income.PerMinute);
            _tileValue[2].text = best != null ? best.Station.Name : "—";
            _tileValue[3].text = $"{stars} <size=60%><color=#8496A2>of {sim.Network.Stations.Count * sim.Stars.MaxStars}</color></size>";
            _tileValue[4].text = NumberFormat.Count(ready);
            _tileValue[5].text = NumberFormat.Count(crowded);
            _tileValue[5].color = crowded > 0 ? UiTheme.Negative : UiTheme.Text;
            int countries = sim.Exploration.UnlockedRegionCount;
            _subtitle.text = $"{NumberFormat.Money(sim.Money)} in the treasury  ·  {sim.Network.Routes.Count} lines  ·  {sim.Trains.Trains.Count} trains  ·  {countries} countr{(countries == 1 ? "y" : "ies")}";
        }

        private List<UpgradeOption> _best;

        /// <summary>Best buys list what can be bought now, plus a little of what is coming within reach.</summary>
        private static double BuyLimit(GameSimulation sim) => Math.Max(sim.Money * 3, sim.Income.PerMinute * 5);

        private void Update()
        {
            if (!IsOpen || Game.Sim == null) return;
            GameSimulation sim = Game.Sim;
            float dt = Time.unscaledDeltaTime;
            // Live numbers every second; the full advice (an estimate per upgrade per station) less often.
            _refresh -= dt;
            if (_refresh <= 0f)
            {
                _refresh = 1f;
                _fullTimer -= 1f;
                if (_fullTimer <= 0f)
                {
                    _fullTimer = 6f;
                    Rebuild(false);
                    RebuildBuys();
                }
                else LiveRefresh(sim);
            }
            // Right after a purchase the best buys follow quickly (the reports were just rebuilt).
            if (_buysRefresh > 0f)
            {
                _buysRefresh -= dt;
                if (_buysRefresh <= 0f) RebuildBuys();
            }
            foreach ((UiButton button, UpgradeOption option) in _buyButtons)
                if (button != null) button.Interactable = sim.CanAfford(option.Cost);
        }

        private float _fullTimer = 6f;

        private void LiveRefresh(GameSimulation sim)
        {
            double total = 0, best = 1;
            foreach (Station s in sim.Network.Stations)
            {
                double v = s.RevenueRate.PerMinute;
                total += v;
                best = Math.Max(best, v);
            }
            foreach (Row row in _rows)
            {
                if (row.Rect == null || row.StationId >= sim.Network.Stations.Count) continue;
                double income = sim.Network.Stations[row.StationId].RevenueRate.PerMinute;
                row.Income.text = NumberFormat.MoneyShort(income) + "<size=70%><color=#8496A2> /min</color></size>";
                row.Bar.fillAmount = Mathf.Clamp01((float)(income / best));
                row.Share.text = $"{(total > 0 ? income / total * 100 : 0):0.#}% OF ALL STATION INCOME";
                if (row.Advice.Valid) row.Buy.Interactable = sim.CanAfford(row.Advice.Cost);
            }
            UpdateHeader(sim);
        }
    }
}
