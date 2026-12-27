using System;
using IronCaravan.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace IronCaravan.Runtime
{
    /// <summary>
    /// The whole HUD, built in code with UI Toolkit. Elements are created once in Init; afterwards only texts,
    /// visibility and widths change, so a click is never lost to a rebuilt button.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DefaultExecutionOrder(200)] // after the camera, so map labels do not lag
    public sealed class HudView : MonoBehaviour
    {
        private static readonly Color Panel = new Color(0.10f, 0.08f, 0.07f, 0.92f);
        private static readonly Color Row = new Color(1f, 1f, 1f, 0.06f);
        private static readonly Color Btn = new Color(0.36f, 0.22f, 0.12f, 1f);
        private static readonly Color BtnHot = new Color(0.72f, 0.42f, 0.14f, 1f);
        private static readonly Color Ink = new Color(0.96f, 0.90f, 0.80f, 1f);
        private static readonly Color Dim = new Color(0.75f, 0.68f, 0.58f, 1f);
        private static readonly Color Gold = new Color(1f, 0.80f, 0.35f, 1f);
        private static readonly Color Red = new Color(0.90f, 0.32f, 0.22f, 1f);
        private static readonly Color Green = new Color(0.50f, 0.78f, 0.38f, 1f);

        private const int MaxQueueRows = 14, MaxWagonRows = 14, LedgerRows = 12;
        private static readonly string[] TabNames = { "1 Peron", "2 Pazar", "3 Rota", "4 Atölye" };
        private static readonly string[] ColumnNames = { "Mal", "Alış", "Satış", "Ağır.", "Nadir", "Bende" };
        private static readonly float[] ColumnWidths = { 112f, 44f, 48f, 44f, 44f, 48f };

        private GameDirector _director;
        private CaravanGame _game;
        private Camera _camera;
        private VisualElement _root;
        private float _nextRefresh;
        private int _tab;

        private LiveText _money, _status, _goal;

        private VisualElement _stationPanel, _journeyPanel;
        private LiveText _stationName, _stationInfo, _departText;
        private readonly Button[] _tabButtons = new Button[4];
        private readonly VisualElement[] _tabPages = new VisualElement[4];
        private Button _depart;

        private LiveText _queueTitle;
        private readonly VisualElement[] _queueRows = new VisualElement[MaxQueueRows];
        private readonly LiveText[] _queueNames = new LiveText[MaxQueueRows];
        private readonly Label[] _queueMoods = new Label[MaxQueueRows];

        private LiveText _cargoSpace;
        private LiveText[] _marketNames;
        private VisualElement[] _marketRows;
        private Label[,] _marketCells;
        private readonly Button[] _columnButtons = new Button[6];

        private Button[] _routeButtons;
        private LiveText _routeInfo, _routeMode;
        private LiveText[] _routeTexts, _tipTexts;
        private Label[] _tipRows;
        private Button _canyonButton;

        private Label _workshopInfo;
        private Button[] _partButtons;
        private LiveText[] _partTexts;
        private VisualElement _workshopTools;
        private readonly VisualElement[] _wagonRows = new VisualElement[MaxWagonRows];
        private readonly LiveText[] _wagonTexts = new LiveText[MaxWagonRows];
        private readonly Button[] _wagonSell = new Button[MaxWagonRows];
        private Button _undo, _redo;

        private LiveText _journeyTarget, _journeyAlert, _attackText;
        private Label _distance, _speed, _boostText;
        private string[] _coolingTexts;
        private VisualElement _progressFill, _leverFill, _boostFill, _compassFill, _attackBox, _hitsFill, _timerFill;

        private Button[] _mapLabels;
        private VisualElement _crosshair;

        private VisualElement _shade, _pause, _help, _ledger, _editor, _victory;
        private LiveText _ledgerTitle, _editorInfo, _victoryText;
        private readonly LiveText[] _ledgerTexts = new LiveText[LedgerRows];
        private readonly Label[] _ledgerRowLabels = new Label[LedgerRows];
        private Button[] _cells;
        private Button _commit;

        // ------------------------------------------------------------------ setup

        public void Init(GameDirector director)
        {
            _director = director;
            _game = director.Game;
            _camera = Camera.main;
            _root = GetComponent<UIDocument>().rootVisualElement;
            _root.Clear();
            NumberText.Warm(1500);
            _root.pickingMode = PickingMode.Ignore;
            _root.style.position = Position.Absolute;
            _root.style.left = _root.style.right = _root.style.top = _root.style.bottom = 0f;
            _root.style.color = Ink;
            _root.style.fontSize = 16f;

            BuildMapLabels();
            BuildTopBar();
            BuildTelegraph();
            BuildStationPanel();
            BuildJourneyPanel();
            BuildCrosshair();
            BuildScreens();
            SelectTab(0);
            Refresh();
        }

        private void LateUpdate()
        {
            if (_game == null) return;
            if (_game.Phase == GamePhase.Station && _director.Input.TabPressed > 0) SelectTab(_director.Input.TabPressed - 1);

            RefreshScreens();
            if (_game.Phase == GamePhase.Journey) RefreshJourney(); // bars move every frame
            PlaceMapLabels();
            PlaceCrosshair();
            if (Time.unscaledTime >= _nextRefresh) Refresh();
        }

        private void Refresh()
        {
            _nextRefresh = Time.unscaledTime + 0.15f;
            RefreshTop();
            bool station = _game.Phase == GamePhase.Station;
            Show(_stationPanel, station);
            Show(_journeyPanel, _game.Phase == GamePhase.Journey);
            if (station) RefreshStation();
            if (IsTop(ScreenId.Ledger)) RefreshLedger();
            if (IsTop(ScreenId.TrackEditor)) RefreshEditor();
        }

        // ------------------------------------------------------------------ element helpers

        private static VisualElement Box(VisualElement parent, bool row = false)
        {
            var e = new VisualElement();
            e.style.flexDirection = row ? FlexDirection.Row : FlexDirection.Column;
            if (row) e.style.alignItems = Align.Center;
            parent.Add(e);
            return e;
        }

        private static void Pad(VisualElement e, float p)
        {
            e.style.paddingLeft = e.style.paddingRight = e.style.paddingTop = e.style.paddingBottom = p;
        }

        private static void Round(VisualElement e, float r)
        {
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
        }

        private static Label Text(VisualElement parent, string text = "", float size = 16f, Color? color = null, bool wrap = false)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            Pad(l, 0f);
            l.style.fontSize = size;
            l.style.color = color ?? Ink;
            l.style.whiteSpace = wrap ? WhiteSpace.Normal : WhiteSpace.NoWrap;
            parent.Add(l);
            return l;
        }

        private Button Click(VisualElement parent, string text, Action action, float width = 0f)
        {
            // Not focusable: SPACE and ENTER belong to the game, not to the last clicked button.
            var b = new Button(() => { action(); Refresh(); }) { text = text, focusable = false };
            b.style.backgroundColor = Btn;
            b.style.color = Ink;
            b.style.fontSize = 15f;
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 0f;
            b.style.marginLeft = b.style.marginRight = b.style.marginTop = b.style.marginBottom = 2f;
            b.style.paddingTop = b.style.paddingBottom = 5f;
            b.style.paddingLeft = b.style.paddingRight = 7f;
            Round(b, 5f);
            if (width > 0f) b.style.width = width;
            parent.Add(b);
            return b;
        }

        private static VisualElement Bar(VisualElement parent, Color color, float height = 14f)
        {
            var back = Box(parent);
            back.style.height = height;
            back.style.backgroundColor = new Color(0f, 0f, 0f, 0.5f);
            back.style.marginTop = 3f;
            back.style.marginBottom = 8f;
            Round(back, 4f);
            var fill = Box(back);
            fill.style.height = Length.Percent(100f);
            fill.style.backgroundColor = color;
            Round(fill, 4f);
            return fill;
        }

        private static void Fill(VisualElement e, float t) => e.style.width = Length.Percent(Mathf.Clamp01(t) * 100f);
        private static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        private static VisualElement LeftPanel(VisualElement parent)
        {
            var p = Box(parent);
            p.style.position = Position.Absolute;
            p.style.left = 14f;
            p.style.top = 78f;
            p.style.width = 470f;
            p.style.backgroundColor = Panel;
            Pad(p, 14f);
            Round(p, 10f);
            return p;
        }

        private string StationName(int i) => _game.Stations[i].Spec.Name;

        // ------------------------------------------------------------------ top bar and telegraph

        private void BuildTopBar()
        {
            var bar = Box(_root, true);
            bar.style.position = Position.Absolute;
            bar.style.left = bar.style.right = 14f;
            bar.style.top = 12f;
            bar.style.height = 54f;
            bar.style.paddingLeft = bar.style.paddingRight = 16f;
            bar.style.backgroundColor = Panel;
            Round(bar, 10f);
            var money = Text(bar, "", 24f, Gold);
            money.style.width = 150f;
            var status = Text(bar);
            status.style.flexGrow = 1f;
            var goal = Text(bar, "", 15f, Dim);
            goal.style.marginRight = 14f;
            _money = new LiveText(money);
            _status = new LiveText(status);
            _goal = new LiveText(goal);
            Click(bar, "Harita (M)", _director.Rig.ToggleOverview);
            Click(bar, "Defter (L)", _director.OpenLedger);
            Click(bar, "Yardım (F1)", () => _director.Screens.Push(ScreenId.Help));
            Click(bar, "Menü (Esc)", () => _director.Screens.Push(ScreenId.Pause));
        }

        private void RefreshTop()
        {
            if (_money.Changed(_game.Wallet.Money)) { _money.Begin().Append(_game.Wallet.Money).Append(" ₺"); _money.End(); }
            if (_status.Changed(_game.ChapterIndex * 100000000L + _game.Score))
            {
                _status.Begin().Append(_game.Chapter.Title).Append("   ·   Puan ").Append(_game.Score);
                _status.End();
            }
            if (_goal.Changed(_game.VisitedCount * 2 + (_game.CanyonRepaired ? 1 : 0)))
            {
                _goal.Begin().Append("Şehir ").Append(_game.VisitedCount).Append('/').Append(_game.Stations.Length)
                    .Append(_game.CanyonRepaired ? "  ·  Kanyon açık" : "  ·  Kanyon kapalı");
                _goal.End();
            }
        }

        private void BuildTelegraph()
        {
            var box = Box(_root);
            box.pickingMode = PickingMode.Ignore;
            box.style.position = Position.Absolute;
            box.style.left = 510f;
            box.style.right = 40f;
            box.style.bottom = 24f;
            box.style.backgroundColor = new Color(0.93f, 0.86f, 0.70f, 0.95f);
            Pad(box, 14f);
            Round(box, 6f);
            _director.Telegraph.Bind(box, Text(box, "", 18f, new Color(0.20f, 0.13f, 0.08f), true));
        }

        // ------------------------------------------------------------------ station panel

        private void BuildStationPanel()
        {
            _stationPanel = LeftPanel(_root);
            _stationName = new LiveText(Text(_stationPanel, "", 26f, Gold));
            var info = Text(_stationPanel, "", 14f, Dim, true);
            _stationInfo = new LiveText(info);
            info.style.marginBottom = 8f;

            var tabs = Box(_stationPanel, true);
            for (int i = 0; i < 4; i++)
            {
                int t = i;
                _tabButtons[i] = Click(tabs, TabNames[i], () => SelectTab(t), 106f);
            }
            for (int i = 0; i < 4; i++)
            {
                _tabPages[i] = Box(_stationPanel);
                _tabPages[i].style.minHeight = 430f;
                _tabPages[i].style.marginTop = 8f;
            }
            BuildPlatform(_tabPages[0]);
            BuildMarket(_tabPages[1]);
            BuildRoute(_tabPages[2]);
            BuildWorkshop(_tabPages[3]);

            _depart = Click(_stationPanel, "", _director.Depart);
            _departText = new LiveText(_depart);
            _depart.style.fontSize = 19f;
            _depart.style.marginTop = 8f;
        }

        private void SelectTab(int tab)
        {
            _tab = Mathf.Clamp(tab, 0, 3);
            for (int i = 0; i < 4; i++)
            {
                Show(_tabPages[i], i == _tab);
                _tabButtons[i].style.backgroundColor = i == _tab ? BtnHot : Btn;
            }
            _nextRefresh = 0f;
        }

        private void RefreshStation()
        {
            var spec = _game.Current.Spec;
            if (_stationName.Changed(_game.CurrentStation)) _stationName.Set(spec.Name);
            if (_stationInfo.Changed(_game.CurrentStation)) _stationInfo.Set(spec.Description);
            bool ready = _game.PlannedRoute.Count >= 2;
            if (_departText.Changed(ready ? _game.Destination : -1))
            {
                if (ready) _departText.Begin().Append("Yola çık: ").Append(StationName(_game.Destination)).Append(" (Enter)");
                else _departText.Begin().Append("Önce bir rota seç");
                _departText.End();
            }
            _depart.style.backgroundColor = ready ? BtnHot : Btn;
            _depart.SetEnabled(ready);

            switch (_tab)
            {
                case 0: RefreshPlatform(); break;
                case 1: RefreshMarket(); break;
                case 2: RefreshRoute(); break;
                default: RefreshWorkshop(); break;
            }
        }

        private void BuildPlatform(VisualElement page)
        {
            _queueTitle = new LiveText(Text(page));
            Click(page, "Yolcuları bindir (B)", () => _game.BoardPassengers());
            for (int i = 0; i < MaxQueueRows; i++)
            {
                var row = _queueRows[i] = Box(page, true);
                row.style.marginTop = 4f;
                var name = Text(row, "", 14f);
                name.style.flexGrow = 1f;
                _queueNames[i] = new LiveText(name);
                Text(row, "sabır ", 14f, Dim);
                _queueMoods[i] = Text(row, "", 14f);
                _queueMoods[i].style.width = 48f;
            }
        }

        private void RefreshPlatform()
        {
            var p = _game.Current.Platform;
            if (_queueTitle.Changed(p.WaitingCount * 1000000L + _game.FreeSeats() * 1000 + _game.SeatCount()))
            {
                _queueTitle.Begin().Append("Bekleyen ").Append(p.WaitingCount).Append("   ·   Boş koltuk ").Append(_game.FreeSeats()).Append('/').Append(_game.SeatCount());
                _queueTitle.End();
            }
            int row = 0;
            for (int i = 0; i < p.VipCount && row < MaxQueueRows; i++) SetPassenger(row++, p.VipAt(i));
            for (int i = 0; i < p.LineCount && row < MaxQueueRows; i++)
                if (!p.LineAt(i).Cancelled) SetPassenger(row++, p.LineAt(i));
            for (; row < MaxQueueRows; row++) Show(_queueRows[row], false);
        }

        private void SetPassenger(int row, Passenger p)
        {
            Show(_queueRows[row], true);
            if (_queueNames[row].Changed(p.Id))
            {
                _queueNames[row].Begin().Append(p.IsVip ? "VIP  " : "").Append(p.Name).Append("  →  ").Append(StationName(p.Destination)).Append("   ").Append(p.Fare).Append(" ₺");
                _queueNames[row].End();
            }
            float mood = p.MaxPatience > 0f ? p.Patience / p.MaxPatience : 1f;
            _queueMoods[row].text = NumberText.Percent(mood);
            _queueMoods[row].style.color = p.IsVip ? Gold : mood < 0.3f ? Red : Ink;
        }

        private void BuildMarket(VisualElement page)
        {
            _cargoSpace = new LiveText(Text(page));
            var tools = Box(page, true);
            Click(tools, "Otomatik yükle", () => _game.AutoLoad());
            Click(tools, "Tümünü sat", () => _game.SellAllCargo());

            var head = Box(page, true);
            for (int c = 0; c < 6; c++)
            {
                var column = (MarketColumn)c;
                var b = Click(head, ColumnNames[c], () => _game.Market.SortBy(column), ColumnWidths[c]);
                b.style.marginLeft = b.style.marginRight = 0f;
                b.style.paddingLeft = b.style.paddingRight = 1f;
                b.style.fontSize = 12f;
                _columnButtons[c] = b;
            }

            int n = _game.Cargo.Length;
            _marketRows = new VisualElement[n];
            _marketCells = new Label[n, 6];
            _marketNames = new LiveText[n];
            for (int i = 0; i < n; i++)
            {
                int row = i;
                var r = _marketRows[i] = Box(page, true);
                r.style.backgroundColor = Row;
                r.style.marginTop = 4f;
                r.style.height = 36f;
                Round(r, 4f);
                for (int c = 0; c < 6; c++)
                {
                    var cell = _marketCells[i, c] = Text(r, "", 14f);
                    cell.style.width = ColumnWidths[c];
                    if (c == 0) cell.style.paddingLeft = 5f; else cell.style.unityTextAlign = TextAnchor.MiddleCenter;
                }
                _marketNames[i] = new LiveText(_marketCells[i, 0]);
                Click(r, "Al", () => _game.BuyCargo(_game.Market[row].CargoIndex, Amount()), 42f);
                Click(r, "Sat", () => _game.SellCargo(_game.Market[row].CargoIndex, Amount()), 42f);
            }
            var hint = Text(page, "Bir tık 1 birim, Shift ile 10 birim. Yeşil satış fiyatı: bu şehir o malı arıyor.", 13f, Dim, true);
            hint.style.marginTop = 8f;
        }

        private int Amount() => _director.Input.BoostHeld ? 10 : 1;

        private void RefreshMarket()
        {
            float capacity = _game.CargoCapacity(), used = capacity - _game.FreeCargoWeight();
            if (_cargoSpace.Changed((long)(used * 10f + 0.5f) * 100000L + (long)capacity))
            {
                _cargoSpace.Begin().Append("Yük: ").Append(used.ToString("0.#")).Append('/').Append(capacity.ToString("0.#")).Append(" ton");
                _cargoSpace.End();
            }
            for (int c = 0; c < 6; c++) _columnButtons[c].style.backgroundColor = (int)_game.Market.SortColumn == c ? BtnHot : Btn;
            for (int i = 0; i < _marketRows.Length; i++)
            {
                var m = _game.Market[i];
                if (_marketNames[i].Changed(m.CargoIndex * 100000L + m.Stock))
                {
                    _marketNames[i].Begin().Append(m.Name).Append(" (").Append(m.Stock).Append(')');
                    _marketNames[i].End();
                    _marketCells[i, 3].text = m.Weight.ToString("0.#");
                    _marketCells[i, 4].text = NumberText.Get(m.Rarity);
                }
                _marketCells[i, 1].text = NumberText.Get(m.BuyPrice);
                _marketCells[i, 2].text = NumberText.Get(m.SellPrice);
                _marketCells[i, 5].text = NumberText.Get(m.Held);
                _marketCells[i, 0].style.color = m.Stock > 0 ? Ink : Dim;
                _marketCells[i, 2].style.color = _game.Current.Demands(m.CargoIndex) ? Green : Ink;
                _marketCells[i, 5].style.color = m.Held > 0 ? Gold : Dim;
            }
        }

        private void BuildRoute(VisualElement page)
        {
            var info = Text(page, "", 14f, null, true);
            info.style.marginBottom = 6f;
            _routeInfo = new LiveText(info);
            _routeMode = new LiveText(Click(page, "", _game.ToggleRouteMode));
            _routeButtons = new Button[_game.Stations.Length];
            _routeTexts = new LiveText[_routeButtons.Length];
            for (int i = 0; i < _routeButtons.Length; i++)
            {
                int s = i;
                _routeButtons[i] = Click(page, "", () => PickDestination(s));
                _routeButtons[i].style.unityTextAlign = TextAnchor.MiddleLeft;
                _routeTexts[i] = new LiveText(_routeButtons[i]);
            }
            _canyonButton = Click(page, "Kanyon hattını onar", () => _director.Screens.Push(ScreenId.TrackEditor));
            var t = Text(page, "En kârlı seferler (birim başına)", 14f, Gold);
            t.style.marginTop = 8f;
            _tipRows = new Label[5];
            _tipTexts = new LiveText[5];
            for (int i = 0; i < 5; i++) _tipTexts[i] = new LiveText(_tipRows[i] = Text(page, "", 13f, Dim));
        }

        private void PickDestination(int station)
        {
            if (_game.Phase != GamePhase.Station || station == _game.CurrentStation) return;
            if (!_game.PlanRoute(station)) _game.Telegraph.Post(StationName(station) + " şu an ulaşılamaz: hat kapalı.");
            SelectTab(2);
        }

        private void RefreshRoute()
        {
            var route = _game.PlannedRoute;
            long key = route.Count >= 2 ? (long)_game.PlannedCost * 1000L + _game.Destination * 100 + route.Count * 10 + _game.CurrentStation : -1L;
            if (_routeInfo.Changed(key))
            {
                var text = _routeInfo.Begin();
                if (route.Count >= 2)
                {
                    text.Append("Rota: ").Append(StationName(route[0]));
                    for (int i = 1; i < route.Count; i++) text.Append(" → ").Append(StationName(route[i]));
                    text.Append("   (maliyet ").Append(Mathf.RoundToInt(_game.PlannedCost)).Append(')');
                }
                else text.Append("Bir şehir seç. Fırtınasız en uygun hat otomatik bulunur.");
                _routeInfo.End();
            }
            if (_routeMode.Changed(_game.PreferFewestStops ? 1 : 0))
                _routeMode.Set(_game.PreferFewestStops ? "Rota türü: en az durak  (değiştir)" : "Rota türü: en hızlı  (değiştir)");

            for (int i = 0; i < _routeButtons.Length; i++)
            {
                var st = _game.Stations[i];
                Show(_routeButtons[i], i != _game.CurrentStation);
                if (_routeTexts[i].Changed(st.Visited ? 1 : 0))
                {
                    _routeTexts[i].Begin().Append(st.Spec.Name).Append(st.Visited ? "" : "  · yeni").Append("   · eşkıya riski %").Append(Mathf.RoundToInt(st.Spec.BanditRisk * 100f));
                    _routeTexts[i].End();
                }
                _routeButtons[i].style.backgroundColor = i == _game.Destination ? BtnHot : Btn;
            }
            Show(_canyonButton, _game.AtCanyon);
            for (int i = 0; i < 5; i++)
            {
                bool has = i < _game.Tips.Count;
                Show(_tipRows[i], has);
                if (!has) continue;
                var tip = _game.Tips[i];
                if (!_tipTexts[i].Changed(((tip.From * 100L + tip.To) * 100L + tip.Cargo) * 100000L + tip.ProfitPerUnit)) continue;
                _tipTexts[i].Begin().Append(_game.Cargo[tip.Cargo].Name).Append(": ").Append(StationName(tip.From)).Append(" → ").Append(StationName(tip.To)).Append("  +").Append(tip.ProfitPerUnit).Append(" ₺");
                _tipTexts[i].End();
            }
        }

        private void BuildWorkshop(VisualElement page)
        {
            _workshopInfo = Text(page, "", 14f, null, true);
            _workshopTools = Box(page);
            var wagons = _game.Content.Wagons;
            for (int i = 0; i < wagons.Length; i++)
            {
                var spec = wagons[i];
                Click(_workshopTools, spec.Name + " al   " + spec.Price + " ₺", () =>
                {
                    if (_game.Train.WagonCount >= MaxWagonRows) _game.Telegraph.Post("Tren daha uzun olamaz.");
                    else if (!_game.BuyWagon(spec, _game.Train.WagonCount)) _game.Telegraph.Post("Bu vagon için yeterli paran yok.");
                });
            }
            var shelf = Box(_workshopTools, true);
            _partButtons = new Button[_game.Content.Parts.Length];
            _partTexts = new LiveText[_partButtons.Length];
            for (int i = 0; i < _partButtons.Length; i++)
            {
                int part = i;
                _partButtons[i] = Click(shelf, "", () => { if (!_game.BuyPart(part)) _game.Telegraph.Post("Bu parça için yeterli paran yok."); }, 142f);
                _partTexts[i] = new LiveText(_partButtons[i]);
            }
            var row = Box(_workshopTools, true);
            Click(row, "Diz", () => _game.AutoArrangeWagons());
            Click(row, "Ters çevir", () => _game.TurnAroundWagons());
            _undo = Click(row, "Geri al", () => { _game.Workshop.Undo(); _game.RefreshStationViews(); });
            _redo = Click(row, "Yinele", () => { _game.Workshop.Redo(); _game.RefreshStationViews(); });

            for (int i = 0; i < MaxWagonRows; i++)
            {
                int index = i;
                var r = _wagonRows[i] = Box(page, true);
                var label = Text(r, "", 14f);
                label.style.flexGrow = 1f;
                _wagonTexts[i] = new LiveText(label);
                _wagonSell[i] = Click(r, "Sat", () => { if (index < _game.Train.WagonCount) _game.SellWagon(_game.Train.WagonAt(index)); }, 50f);
            }
        }

        private void RefreshWorkshop()
        {
            bool open = _game.CanUseWorkshop;
            _workshopInfo.text = open ? "Vagon al, sat, sırala. Parçalar lokomotifi güçlendirir." : "Bu şehirde atölye yok. Treninin durumu:";
            Show(_workshopTools, open);
            _undo.SetEnabled(_game.Workshop.CanUndo);
            _redo.SetEnabled(_game.Workshop.CanRedo);
            for (int i = 0; i < _partButtons.Length; i++)
            {
                var part = _game.Content.Parts[i];
                int level = _game.PartLevel(i);
                _partButtons[i].SetEnabled(level < part.MaxLevel);
                if (!_partTexts[i].Changed(level)) continue;
                var text = _partTexts[i].Begin().Append(part.Name).Append("  ").Append(level).Append('/').Append(part.MaxLevel);
                if (level < part.MaxLevel) text.Append('\n').Append(_game.PartCost(i)).Append(" ₺"); else text.Append("\ntamam");
                _partTexts[i].End();
            }
            for (int i = 0; i < MaxWagonRows; i++)
            {
                bool has = i < _game.Train.WagonCount;
                Show(_wagonRows[i], has);
                if (!has) continue;
                var w = _game.Train.WagonAt(i);
                Show(_wagonSell[i], open);
                int load = w.Kind == WagonKind.Passenger ? w.Passengers.Count : w.CargoUnits;
                if (!_wagonTexts[i].Changed((w.Id * 1000L + load) * 100L + w.CargoIndex + 1)) continue;
                var line = _wagonTexts[i].Begin().Append(i + 1).Append(". ").Append(w.Spec.Name).Append("   ");
                if (w.Kind == WagonKind.Passenger) line.Append(load).Append('/').Append(w.Spec.Capacity).Append(" yolcu");
                else if (w.Kind == WagonKind.Armored) line.Append("savunma ").Append(w.Spec.Defense);
                else if (load > 0) line.Append(load).Append(' ').Append(_game.Cargo[w.CargoIndex].Name);
                else line.Append("boş");
                _wagonTexts[i].End();
            }
        }

        // ------------------------------------------------------------------ journey panel

        private void BuildJourneyPanel()
        {
            _journeyPanel = LeftPanel(_root);
            _journeyTarget = new LiveText(Text(_journeyPanel, "", 19f, Gold));
            var line = Box(_journeyPanel, true);
            _distance = Text(line, "", 19f);
            Text(line, " m    ", 15f, Dim);
            _speed = Text(line, "", 19f);
            Text(line, " km/sa", 15f, Dim);
            _journeyAlert = new LiveText(Text(_journeyPanel, "", 16f, Red, true));
            _coolingTexts = new string[Mathf.CeilToInt(_game.Rules.BoostCooldown) + 1];
            for (int i = 0; i < _coolingTexts.Length; i++) _coolingTexts[i] = "Kazan toparlanıyor   " + i + " sn";
            Text(_journeyPanel, "Yol", 14f, Dim);
            _progressFill = Bar(_journeyPanel, Gold);
            Text(_journeyPanel, "Gaz kolu   (W / S, X sıfırlar)", 14f, Dim);
            _leverFill = Bar(_journeyPanel, Green);
            _boostText = Text(_journeyPanel, "", 14f, Dim);
            _boostFill = Bar(_journeyPanel, BtnHot);
            Text(_journeyPanel, "Zaman Pusulası   (R basılı tut: geri sar)", 14f, Dim);
            _compassFill = Bar(_journeyPanel, new Color(0.35f, 0.65f, 0.90f));
            _attackBox = Box(_journeyPanel);
            _attackBox.style.backgroundColor = new Color(0.45f, 0.10f, 0.06f, 0.9f);
            Pad(_attackBox, 10f);
            Round(_attackBox, 6f);
            _attackText = new LiveText(Text(_attackBox, "", 18f, null, true));
            _hitsFill = Bar(_attackBox, Gold, 18f);
            _timerFill = Bar(_attackBox, Red, 10f);
        }

        private void RefreshJourney()
        {
            float length = Mathf.Max(1f, _game.Path.Length);
            if (_journeyTarget.Changed(_game.Destination)) { _journeyTarget.Begin().Append("→ ").Append(StationName(_game.Destination)); _journeyTarget.End(); }
            _distance.text = NumberText.Get(Mathf.Max(0, Mathf.RoundToInt(length - _game.LocoDistance)));
            _speed.text = NumberText.Get(Mathf.Abs(Mathf.RoundToInt(_game.Speed * 5f)));
            if (_journeyAlert.Changed(_game.Detached.Count * 2 + (_game.IsRewinding ? 1 : 0)))
            {
                var alert = _journeyAlert.Begin();
                if (_game.IsRewinding) alert.Append("ZAMAN GERİ SARILIYOR ");
                if (_game.Detached.Count > 0) alert.Append(_game.Detached.Count).Append(" vagon koptu: geri gel (S) ya da geri sar (R)");
                _journeyAlert.End();
            }
            Fill(_progressFill, _game.LocoDistance / length);
            float lever = _director.Input.Lever;
            Fill(_leverFill, Mathf.Abs(lever));
            _leverFill.style.backgroundColor = lever >= 0f ? Green : Red;
            bool burning = _game.Boosting, ready = _game.BoostReady;
            _boostText.text = burning ? "Kazan harlandı! Kömür basılıyor" : ready ? "Kazan hazır   (SPACE / Shift: kömür bas)" : _coolingTexts[Mathf.Clamp(Mathf.CeilToInt(_game.BoostCooldownLeft), 0, _coolingTexts.Length - 1)];
            _boostText.style.color = burning || ready ? Gold : Dim;
            Fill(_boostFill, burning ? _game.BoostLeft / _game.Rules.BoostSeconds : 1f - _game.BoostCooldownLeft / _game.BoostCooldown);
            _boostFill.style.backgroundColor = burning ? new Color(1f, 0.45f, 0.10f) : ready ? BtnHot : Btn;
            Fill(_compassFill, _game.CompassCharge / _game.Rules.CompassSeconds);
            var a = _game.Attack;
            Show(_attackBox, a.Active);
            if (!a.Active) return;
            if (_attackText.Changed(a.RiderId(0) * 100L + a.Defeated))
            {
                _attackText.Begin().Append(a.WaveName).Append("!   Nişan al, sol tıkla   (").Append(a.Defeated + 1).Append('/').Append(a.Total).Append(')');
                _attackText.End();
            }
            Fill(_hitsFill, a.CurrentMaxHits > 0 ? (float)a.CurrentHits / a.CurrentMaxHits : 0f);
            Fill(_timerFill, a.TimePerBandit > 0f ? a.Timer / a.TimePerBandit : 0f);
        }

        // ------------------------------------------------------------------ station names in the world

        private void BuildMapLabels()
        {
            _mapLabels = new Button[_game.Stations.Length];
            for (int i = 0; i < _mapLabels.Length; i++)
            {
                int s = i;
                var b = _mapLabels[i] = Click(_root, StationName(i), () => PickDestination(s));
                b.style.position = Position.Absolute;
                b.style.fontSize = 14f;
                b.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-50f));
            }
        }

        // ------------------------------------------------------------------ aiming

        private void BuildCrosshair()
        {
            _crosshair = Box(_root);
            _crosshair.pickingMode = PickingMode.Ignore;
            var s = _crosshair.style;
            s.position = Position.Absolute;
            s.width = s.height = 40f;
            s.translate = new Translate(Length.Percent(-50f), Length.Percent(-50f));
            s.alignItems = Align.Center;
            s.justifyContent = Justify.Center;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 3f;
            Round(_crosshair, 20f);
            var dot = Box(_crosshair);
            dot.pickingMode = PickingMode.Ignore;
            dot.style.width = dot.style.height = 6f;
            dot.style.backgroundColor = Red;
            Round(dot, 3f);
            Show(_crosshair, false);
        }

        private static Vector2 ToPanel(IPanel panel, Vector2 screen)
            => RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, UnityEngine.Screen.height - screen.y));

        /// <summary>True when the pointer is over a panel or button, so a click there is not a shot.</summary>
        public bool PointerOverUi(Vector2 screen)
        {
            if (_root == null || _root.panel == null) return false;
            var hit = _root.panel.Pick(ToPanel(_root.panel, screen));
            return hit != null && hit != _root && _root.Contains(hit);
        }

        private void PlaceCrosshair()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            bool aim = mouse != null && _game.Phase == GamePhase.Journey && _director.Screens.IsEmpty && _root.panel != null;
            Vector2 screen = aim ? mouse.position.ReadValue() : Vector2.zero;
            aim = aim && !PointerOverUi(screen);
            Show(_crosshair, aim);
            UnityEngine.Cursor.visible = !aim;
            if (!aim) return;
            Vector2 p = ToPanel(_root.panel, screen);
            _crosshair.style.left = p.x;
            _crosshair.style.top = p.y;
            bool onTarget = _director.Bandits != null && _director.Bandits.SlotAt(_camera, screen) >= 0;
            var c = onTarget ? Red : Ink;
            _crosshair.style.borderTopColor = _crosshair.style.borderBottomColor = _crosshair.style.borderLeftColor = _crosshair.style.borderRightColor = c;
        }

        private void OnDisable() => UnityEngine.Cursor.visible = true;

        private void PlaceMapLabels()
        {
            var panel = _root.panel;
            if (panel == null || _camera == null) return;
            for (int i = 0; i < _mapLabels.Length; i++)
            {
                Vector3 world = _director.World.StationSpot(i) + Vector3.up * 7.5f;
                Vector3 view = _camera.WorldToViewportPoint(world);
                bool visible = view.z > 0f && view.x > 0f && view.x < 1f && view.y > 0f && view.y < 1f;
                Show(_mapLabels[i], visible);
                _mapLabels[i].pickingMode = _game.Phase == GamePhase.Station ? PickingMode.Position : PickingMode.Ignore;
                if (!visible) continue;
                Vector2 pos = RuntimePanelUtils.CameraTransformWorldToPanel(panel, world, _camera);
                _mapLabels[i].style.left = pos.x;
                _mapLabels[i].style.top = pos.y;
                _mapLabels[i].style.backgroundColor = i == _game.Destination ? BtnHot : i == _game.CurrentStation ? new Color(0.25f, 0.45f, 0.22f) : Btn;
            }
        }

        // ------------------------------------------------------------------ overlay screens

        private VisualElement Screen(string title, float width)
        {
            var s = Box(_shade);
            s.style.width = width;
            s.style.backgroundColor = new Color(Panel.r, Panel.g, Panel.b, 0.98f);
            Pad(s, 24f);
            Round(s, 12f);
            var t = Text(s, title, 28f, Gold);
            t.style.marginBottom = 12f;
            return s;
        }

        private void BuildScreens()
        {
            _shade = Box(_root);
            _shade.style.position = Position.Absolute;
            _shade.style.left = _shade.style.right = _shade.style.top = _shade.style.bottom = 0f;
            _shade.style.backgroundColor = new Color(0f, 0f, 0f, 0.55f);
            _shade.style.alignItems = Align.Center;
            _shade.style.justifyContent = Justify.Center;

            _pause = Screen("Mola", 420f);
            Click(_pause, "Devam et (Esc)", () => _director.Screens.Back());
            Click(_pause, "Nasıl oynanır?", () => _director.Screens.Push(ScreenId.Help));
            Click(_pause, "Sesi aç / kapat", () => AudioListener.volume = AudioListener.volume > 0f ? 0f : 1f);
            Click(_pause, "Yeniden başla", _director.Restart);
            Click(_pause, "Oyundan çık", Application.Quit);

            _help = Screen("Nasıl oynanır?", 760f);
            Text(_help,
                "1. Peron: yolcuları bindir. Gittikleri şehre varınca bilet parasını alırsın.\n" +
                "2. Pazar: ucuza al, malı arayan şehirde sat.\n" +
                "3. Rota: listeden ya da haritadaki isimden bir şehir seç, Enter ile yola çık.\n" +
                "4. Atölye: vagon ve lokomotif parçası al. Zırhlı vagon eşkıyalara kendiliğinden ateş eder.\n\n" +
                "Yolda: W gaz, S fren ve geri, X kolu sıfırlar, R zamanı geri sarar.\n" +
                "SPACE ya da Shift: ocağa bol kömür at, birkaç saniye hızlan. Eşkıyalar geride kalır, sonra kazan dinlenir.\n" +
                "Eşkıya gelince fareyle nişan al, sol tıkla ateş et. En yakındaki kuplörü keser, önce onu vur.\n" +
                "Eşkıya vagon koparırsa geri gelip ona yanaş ya da zamanı geri sar.\n\n" +
                "Amaç: Kanyonağzı'na var, kopan hattı onar ve Altınova'da " + _game.Content.SiblingName + "'i bul.\n\n" +
                "M harita, L defter, 1-4 sekmeler, Ctrl+Z geri al, Ctrl+Y yinele, Esc geri.", 17f, null, true);
            Click(_help, "Anladım (Esc)", () => _director.Screens.Back()).style.marginTop = 16f;

            _ledger = Screen("Büyük Defter", 560f);
            _ledgerTitle = new LiveText(Text(_ledger, "", 16f, Dim));
            for (int i = 0; i < LedgerRows; i++)
            {
                _ledgerRowLabels[i] = Text(_ledger);
                _ledgerRowLabels[i].style.marginTop = 5f;
                _ledgerTexts[i] = new LiveText(_ledgerRowLabels[i]);
            }
            Click(_ledger, "Kapat (Esc)", () => _director.Screens.Back()).style.marginTop = 16f;

            BuildEditor();

            _victory = Screen("Altınova", 640f);
            _victoryText = new LiveText(Text(_victory, "", 18f, null, true));
            Click(_victory, "Yeni sefer", _director.Restart).style.marginTop = 16f;
        }

        private void BuildEditor()
        {
            var grid = _game.Canyon;
            _editor = Screen("Kanyon Geçidi", grid.Width * 56f + 48f);
            var info = Text(_editor, "", 16f, null, true);
            _editorInfo = new LiveText(info);
            info.style.marginBottom = 10f;
            _cells = new Button[grid.Width * grid.Height];
            for (int y = 0; y < grid.Height; y++)
            {
                var row = Box(_editor, true);
                for (int x = 0; x < grid.Width; x++)
                {
                    int cx = x, cy = y;
                    var b = Click(row, "", () =>
                    {
                        if (grid.Get(cx, cy) == TileType.Track) _game.RemoveTrack(cx, cy); else _game.PlaceTrack(cx, cy);
                    }, 52f);
                    b.style.height = 52f;
                    b.style.marginTop = b.style.marginBottom = 2f;
                    _cells[y * grid.Width + x] = b;
                }
            }
            var tools = Box(_editor, true);
            tools.style.marginTop = 12f;
            Click(tools, "Geri al", () => _game.TrackHistory.Undo());
            Click(tools, "Yinele", () => _game.TrackHistory.Redo());
            _commit = Click(tools, "Hattı aç", () => { if (_game.CommitCanyon()) _director.Screens.Back(); });
            Click(tools, "Kapat (Esc)", () => _director.Screens.Back());
        }

        private bool IsTop(ScreenId id) => !_director.Screens.IsEmpty && _director.Screens.Top == id;

        private void RefreshScreens()
        {
            // The editor only makes sense at the canyon: leave it if the train is elsewhere.
            if (IsTop(ScreenId.TrackEditor) && !_game.AtCanyon) _director.Screens.Back();
            bool menu = !_director.Screens.IsEmpty;
            bool won = _game.Phase == GamePhase.Victory && !menu;
            Show(_shade, menu || won);
            Show(_pause, IsTop(ScreenId.Pause));
            Show(_help, IsTop(ScreenId.Help));
            Show(_ledger, IsTop(ScreenId.Ledger));
            Show(_editor, IsTop(ScreenId.TrackEditor));
            Show(_victory, won);
            if (won && _victoryText.Changed(_game.Score))
            {
                _victoryText.Begin().Append("Altınova peronunda tanıdık bir siluet: ").Append(_game.Content.SiblingName)
                    .Append("!\nDemiryolu kardeşleri yeniden buluşturdu.\n\nPuan: ").Append(_game.Score)
                    .Append("\nTaşınan yolcu: ").Append(_game.PassengersDelivered).Append("\nKazanılan para: ").Append(_game.Wallet.TotalEarned)
                    .Append(" ₺\nKaybedilen vagon: ").Append(_game.WagonsLost);
                _victoryText.End();
            }
        }

        private void RefreshLedger()
        {
            var board = _game.Leaderboard;
            if (_ledgerTitle.Changed(board.PlayerRank)) { _ledgerTitle.Begin().Append("Sıran: ").Append(board.PlayerRank).Append(" / ").Append(board.Count); _ledgerTitle.End(); }
            int start = Mathf.Clamp(board.PlayerRank - 1 - LedgerRows / 2, 0, Mathf.Max(0, board.Count - LedgerRows));
            for (int i = 0; i < LedgerRows; i++)
            {
                var e = board[start + i];
                if (!_ledgerTexts[i].Changed((start + i) * 10000000000L + e.Score * 1000L + e.Name.Length)) continue;
                _ledgerTexts[i].Begin().Append(start + i + 1).Append(".   ").Append(e.Name).Append("   ").Append(e.Score);
                _ledgerTexts[i].End();
                _ledgerRowLabels[i].style.color = e.IsPlayer ? Gold : Ink;
            }
        }

        private void RefreshEditor()
        {
            var grid = _game.Canyon;
            bool connected = _game.CanyonConnected();
            if (_editorInfo.Changed(connected ? -1 : _game.Wallet.Money))
            {
                if (connected) _editorInfo.Begin().Append("Hat bağlandı! \"Hattı aç\" ile geçidi kullanıma sok.");
                else _editorInfo.Begin().Append("Yeşilden sarıya kesintisiz ray döşe. Kayalardan geçilmez. Her ray ").Append(_game.Rules.TrackTileCost)
                    .Append(" ₺, sökünce geri alırsın. Paran: ").Append(_game.Wallet.Money).Append(" ₺");
                _editorInfo.End();
            }
            _commit.SetEnabled(connected);
            for (int i = 0; i < _cells.Length; i++)
            {
                Color c;
                switch (grid.Get(i % grid.Width, i / grid.Width))
                {
                    case TileType.Rock: c = new Color(0.27f, 0.20f, 0.18f); break;
                    case TileType.Track: c = connected && _game.CanyonPath[i] ? Green : new Color(0.62f, 0.60f, 0.58f); break;
                    case TileType.Start: c = Green; break;
                    case TileType.End: c = Gold; break;
                    default: c = new Color(0.72f, 0.48f, 0.30f); break;
                }
                _cells[i].style.backgroundColor = c;
            }
        }
    }
}
