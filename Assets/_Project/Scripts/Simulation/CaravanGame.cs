using System;
using IronCaravan.Collections;

namespace IronCaravan.Simulation
{
    public enum GamePhase { Station, Journey, Victory }

    public struct JourneyInput
    {
        public float Throttle;   // -1..1
        public int FirePresses;  // hits on the closest bandit
        public int TargetHit;    // aimed hit: 1 = closest bandit, 2 = the next one..., 0 = none
        public bool Rewind;      // Time Compass held
        public bool Boost;       // shovel extra coal (one press)
    }

    /// <summary>
    /// The whole game rules in pure C#. MonoBehaviours only feed input and draw this state.
    /// Ticked at a fixed 50 Hz from FixedUpdate.
    /// </summary>
    public sealed class CaravanGame
    {
        private readonly GameRandom _rng;
        private readonly int[] _partLevels;
        private readonly int[] _autoLoadOrder;
        private readonly int[] _autoLoadBuffer;
        private readonly float[] _autoLoadScore;
        private int _nextWagonId = 1;
        private int _nextPassengerId = 1;
        private float _passengerTimer;
        private int _journeyToken;
        private readonly Func<int, int> _heldUnits;
        private readonly DynamicArray<int> _pathStations = new DynamicArray<int>(16);
        private int _arrivedFrom = -1;
        private static readonly string[] FirstNames = { "Ayşe", "Mehmet", "Zeynep", "Hasan", "Elif", "Kemal", "Fatma", "Ali", "Leyla", "Osman", "Selma", "Rıza", "Nuri", "Hatice", "Cemil", "Gülsüm" };

        public CaravanGame(GameContent content, int seed = 1887)
        {
            Content = content ?? throw new ArgumentNullException(nameof(content));
            _rng = new GameRandom(seed);
            _heldUnits = HeldUnits;

            Network = RailNetwork.FromContent(content);
            Weather = new Weather(Network);
            Planner = new RoutePlanner(Network);
            Stations = new StationState[content.Stations.Length];
            for (int i = 0; i < Stations.Length; i++)
                Stations[i] = new StationState(content.Stations[i], content.Cargo.Length, Rules.MaxPlatform + 4);

            Wallet = new Wallet(Rules.StartMoney);
            Train = new TrainChain(Rules.WagonSpacing);
            Detached = new DoublyLinkedList<Wagon>();
            Telegraph = new TelegraphFeed();
            Scheduler = new EventScheduler();
            Compass = new TimeCompass(Rules.FixedHz, Rules.CompassSeconds);
            Workshop = new WorkshopHistory();
            TrackHistory = new TrackEditHistory();
            Canyon = new TrackGrid(content.CanyonLayout);
            CanyonPath = new bool[Canyon.Width * Canyon.Height];
            Market = new MarketBoard(content.Cargo.Length);
            Manifest = new CargoManifest();
            Leaderboard = new Leaderboard(10000, _rng);
            Tips = new RouteTips(Stations.Length, content.Cargo.Length, 5);
            Attack = new BanditAttack();
            PlannedRoute = new DynamicArray<int>(Stations.Length);
            Path = new TrackPath();
            _partLevels = new int[content.Parts.Length];
            _autoLoadOrder = new int[content.Cargo.Length];
            _autoLoadBuffer = new int[content.Cargo.Length];
            _autoLoadScore = new float[content.Cargo.Length];

            for (int i = 0; i < content.Lines.Length; i++)
                if (content.Lines[i].StartsBroken) { CanyonLine = i; break; }

            NewGame();
        }

        // ------------------------------------------------------------------ state

        public GameContent Content { get; }
        public GameRules Rules => Content.Rules;
        public CargoSpec[] Cargo => Content.Cargo;
        public RailNetwork Network { get; }
        public Weather Weather { get; }
        public RoutePlanner Planner { get; }
        public StationState[] Stations { get; }
        public Wallet Wallet { get; }
        public TrainChain Train { get; }
        public DoublyLinkedList<Wagon> Detached { get; private set; }
        public float DetachedDistance { get; private set; }
        public float DetachedSpeed { get; private set; }
        public TelegraphFeed Telegraph { get; }
        public EventScheduler Scheduler { get; }
        public TimeCompass Compass { get; }
        public float CompassCharge { get; private set; }
        public WorkshopHistory Workshop { get; }
        public TrackEditHistory TrackHistory { get; }
        public TrackGrid Canyon { get; }
        public bool[] CanyonPath { get; }
        public int CanyonLine { get; } = -1;
        public MarketBoard Market { get; }
        public CargoManifest Manifest { get; }
        public Leaderboard Leaderboard { get; }
        public RouteTips Tips { get; }
        public BanditAttack Attack { get; }

        public GamePhase Phase { get; private set; }
        public int CurrentStation { get; private set; }
        public int Destination { get; private set; } = -1;
        public DynamicArray<int> PlannedRoute { get; }
        public float PlannedCost { get; private set; }
        public TrackPath Path { get; }
        public float LocoDistance { get; private set; }
        public float Speed { get; private set; }
        public float JourneyTime { get; private set; }
        public float WorldTime { get; private set; }
        public bool IsRewinding { get; private set; }
        /// <summary>Seconds of extra steam left; the cooldown starts when it runs out.</summary>
        public float BoostLeft { get; private set; }
        public float BoostCooldownLeft { get; private set; }
        public bool Boosting => BoostLeft > 0f && Phase == GamePhase.Journey;
        public bool BoostReady => BoostLeft <= 0f && BoostCooldownLeft <= 0f;
        public int ArrivedFrom => _arrivedFrom;
        public int VisitedCount { get; private set; }
        public int ChapterIndex { get; private set; }
        public int PassengersDelivered { get; private set; }
        public int WagonsLost { get; private set; }
        public int LastCutEventId { get; private set; }

        public ChapterSpec Chapter => Content.Chapters[ChapterIndex];
        public StationState Current => Stations[CurrentStation];
        public bool CanyonRepaired => CanyonLine < 0 || !Network.Edge(CanyonLine).Broken;
        public bool AtCanyon => Phase == GamePhase.Station && CanyonLine >= 0 && !CanyonRepaired &&
                                (Network.Edge(CanyonLine).A == CurrentStation || Network.Edge(CanyonLine).B == CurrentStation);
        public int Score => Wallet.TotalEarned + VisitedCount * 150 + PassengersDelivered * 10;

        /// <summary>Raised when the train structure changed abruptly (cut, recouple, rewind) so views can react.</summary>
        public event Action<string> Notice;

        // ------------------------------------------------------------------ setup

        public void NewGame()
        {
            Phase = GamePhase.Station;
            CurrentStation = Content.StartStation;
            WorldTime = 0f;
            CompassCharge = Rules.CompassSeconds;
            Train.SetLocomotive(CreateWagon(Content.Locomotive));
            Train.AddWagon(CreateWagon(FindWagonSpec(WagonKind.Passenger)));
            Train.AddWagon(CreateWagon(FindWagonSpec(WagonKind.Cargo)));

            // Park the train as if it had just arrived from the first neighbour.
            _arrivedFrom = Network.Edge(Network.EdgesOf(CurrentStation)[0]).Other(CurrentStation);
            _pathStations.Clear();
            _pathStations.Add(_arrivedFrom);
            _pathStations.Add(CurrentStation);
            Path.Build(Network, _pathStations);
            LocoDistance = Path.Length;
            Train.UpdateFollow(LocoDistance);

            for (int s = 0; s < Stations.Length; s++)
            {
                var st = Stations[s];
                for (int c = 0; c < Cargo.Length; c++)
                {
                    st.Stock[c] = st.Produces(c) ? _rng.Range(40, 80) : (_rng.Chance(0.35f) ? _rng.Range(3, 12) : 0);
                    st.Saturation[c] = 0f;
                }
                RecomputePrices(s);
            }

            ScheduleWorld(WorldEventType.StormStart, _rng.Range(20f, 35f));
            ScheduleWorld(WorldEventType.ConsortiumRig, _rng.Range(Rules.ConsortiumIntervalMin, Rules.ConsortiumIntervalMax));

            MarkVisited(CurrentStation);
            Telegraph.Post(Chapter.Title);
            Telegraph.Post(Chapter.Intro);
            Telegraph.Post("İpucu: Peronda yolcuları bindir, pazarda mal al, haritadan bir şehir seç ve yola çık.");
            for (int i = 0; i < 5; i++) SpawnPassenger(CurrentStation, false);
            RefreshStationViews();
        }

        public Wagon CreateWagon(WagonSpec spec) => new Wagon(_nextWagonId++, spec);

        public WagonSpec FindWagonSpec(WagonKind kind)
        {
            foreach (var w in Content.Wagons) if (w.Kind == kind) return w;
            return Content.Wagons[0];
        }

        // ------------------------------------------------------------------ tick

        public void FixedTick(float dt, in JourneyInput input)
        {
            if (Phase == GamePhase.Victory) { Telegraph.Tick(dt); return; }

            if (Phase == GamePhase.Journey && input.Rewind && Compass.Count > 0 && CompassCharge > 0f)
            {
                IsRewinding = true;
                CompassCharge = Math.Max(0f, CompassCharge - dt);
                if (Compass.TryRewindStep(out var snap)) ApplySnapshot(snap);
                if (Attack.Active)
                {
                    Attack.Cancel();
                    Telegraph.Post("Zaman Pusulası eşkıyaların izini kaybettirdi!");
                }
                Telegraph.Tick(dt);
                return;
            }
            IsRewinding = false;

            WorldTime += dt;
            ProcessEvents();
            Telegraph.Tick(dt);

            if (Phase == GamePhase.Station) TickStation(dt);
            else if (Phase == GamePhase.Journey) TickJourney(dt, input);
        }

        private void TickStation(float dt)
        {
            var st = Current;
            int gaveUp = st.Platform.Tick(dt);
            if (gaveUp > 0) Telegraph.Post(gaveUp == 1 ? "Bir yolcu beklemekten sıkılıp peronu terk etti." : gaveUp + " yolcu sabrını yitirip gitti.");

            _passengerTimer -= dt;
            if (_passengerTimer <= 0f)
            {
                _passengerTimer = Rules.PassengerInterval * _rng.Range(0.6f, 1.4f);
                if (st.Platform.WaitingCount < Rules.MaxPlatform) SpawnPassenger(CurrentStation, false);
            }
            RecoverPrices(dt);
        }

        private void TickJourney(float dt, in JourneyInput input)
        {
            JourneyTime += dt;
            CompassCharge = Math.Min(Rules.CompassSeconds, CompassCharge + Rules.CompassRechargeRate * dt);
            RecoverPrices(dt);

            // --- extra coal: more power and speed for a few seconds, then the boiler has to recover
            if (BoostLeft > 0f)
            {
                BoostLeft = Math.Max(0f, BoostLeft - dt);
                if (BoostLeft <= 0f) BoostCooldownLeft = BoostCooldown;
            }
            else if (BoostCooldownLeft > 0f) BoostCooldownLeft = Math.Max(0f, BoostCooldownLeft - dt);
            else if (input.Boost)
            {
                BoostLeft = Rules.BoostSeconds;
                Notice?.Invoke("boost");
            }
            bool boost = BoostLeft > 0f;

            // --- locomotive physics
            var loco = Content.Locomotive;
            float mass = Train.TotalMass(Cargo);
            int edge = Path.EdgeAt(Math.Max(0f, LocoDistance));
            float weatherFactor = edge >= 0 ? Weather.Factor(edge) : 1f;
            if (float.IsPositiveInfinity(weatherFactor)) weatherFactor = 4f; // caught in a closing storm: crawl through
            float power = loco.Power * PartFactor(PartKind.Boiler);
            float maxSpeed = loco.MaxSpeed * PartFactor(PartKind.Gear) * Clamp(power / (mass * 3.2f), 0.5f, 1f) / weatherFactor * (boost ? Rules.BoostSpeedFactor : 1f);

            float throttle = boost ? 1f : Clamp(input.Throttle, -1f, 1f);
            float before = Speed;
            Speed += throttle * (power / mass) * (boost ? Rules.BoostPowerFactor : 1f) * dt;
            if (Math.Abs(throttle) < 0.01f) Speed = MoveTowards(Speed, 0f, Rules.Friction * dt);
            // Above the limit (after a boost) the train slows down gently instead of snapping.
            Speed = Clamp(Speed, -Rules.ReverseMaxSpeed, Math.Max(maxSpeed, before - 4f * dt));

            LocoDistance += Speed * dt;
            if (LocoDistance < 0f) { LocoDistance = 0f; Speed = 0f; }
            Train.UpdateFollow(LocoDistance);

            // --- detached wagons roll to a stop; reversing into them recouples
            if (Detached.Count > 0)
            {
                DetachedSpeed = MoveTowards(DetachedSpeed, 0f, Rules.Friction * 1.6f * dt);
                DetachedDistance += DetachedSpeed * dt;
                TrainChain.Follow(Detached, DetachedDistance, Rules.WagonSpacing);
                if (Train.TailDistance - DetachedDistance <= Rules.WagonSpacing + 0.05f)
                {
                    Train.Recouple(Detached);
                    Speed = Math.Min(Speed, 0f) * 0.3f;
                    Train.UpdateFollow(LocoDistance);
                    Telegraph.Post("Kuplör tıkırdadı: kopan vagonlar yeniden bağlandı!");
                    Notice?.Invoke("recouple");
                }
            }

            // --- bandits
            if (Attack.Active)
            {
                var result = Attack.Tick(dt, input.FirePresses, input.TargetHit, Train.Defense(), boost ? 0.35f : 1f);
                switch (result)
                {
                    case AttackResult.BanditDefeated: Telegraph.Post("Bir atlı düştü! Sıradaki geliyor..."); break;
                    case AttackResult.Repelled:
                        int bounty = 40 + 25 * Attack.Total;
                        Wallet.Earn(bounty);
                        Telegraph.Post(Attack.WaveName + " püskürtüldü! Ödül: " + bounty + " ₺");
                        break;
                    case AttackResult.CouplingCut: CutCoupling(); break;
                }
            }

            // --- Time Compass records one snapshot per FixedUpdate (zero GC)
            Compass.Record(MakeSnapshot());

            if (LocoDistance >= Path.Length)
            {
                LocoDistance = Path.Length;
                Arrive();
            }
        }

        // ------------------------------------------------------------------ station actions

        public int BoardPassengers()
        {
            if (Phase != GamePhase.Station) return 0;
            int boarded = 0;
            var platform = Current.Platform;
            for (var n = Train.Chain.Head; n != null; n = n.Next)
            {
                var w = n.Value;
                while (w.FreeSeats > 0 && platform.TryBoardNext(out var p))
                {
                    w.Passengers.Add(p);
                    boarded++;
                }
            }
            if (boarded > 0) Telegraph.Post(boarded + " yolcu sırayla trene bindi.");
            else if (platform.WaitingCount > 0) Telegraph.Post("Boş koltuk yok: atölyeden yolcu vagonu al.");
            return boarded;
        }

        public int HeldUnits(int cargo)
        {
            int units = 0;
            for (var n = Train.Chain.Head; n != null; n = n.Next)
                if (n.Value.CargoIndex == cargo) units += n.Value.CargoUnits;
            return units;
        }

        public int FreeSeats()
        {
            int s = 0;
            for (var n = Train.Chain.Head; n != null; n = n.Next) s += n.Value.FreeSeats;
            return s;
        }

        public int SeatCount()
        {
            int s = 0;
            for (var n = Train.Chain.Head; n != null; n = n.Next)
                if (n.Value.Kind == WagonKind.Passenger) s += n.Value.Spec.Capacity;
            return s;
        }

        public float FreeCargoWeight()
        {
            float f = 0f;
            for (var n = Train.Chain.Head; n != null; n = n.Next) f += n.Value.FreeWeight(Cargo);
            return f;
        }

        public float CargoCapacity()
        {
            float f = 0f;
            for (var n = Train.Chain.Head; n != null; n = n.Next)
                if (n.Value.Kind == WagonKind.Cargo) f += n.Value.Spec.Capacity;
            return f;
        }

        public int BuyCargo(int cargo, int units)
        {
            if (Phase != GamePhase.Station) return 0;
            var st = Current;
            int bought = 0;
            for (int u = 0; u < units; u++)
            {
                if (st.Stock[cargo] <= 0 || !Wallet.CanAfford(st.BuyPrice[cargo])) break;
                var wagon = FindCargoSlot(cargo);
                if (wagon == null) break;
                Wallet.TrySpend(st.BuyPrice[cargo]);
                wagon.CargoIndex = cargo;
                wagon.CargoUnits++;
                st.Stock[cargo]--;
                bought++;
            }
            if (bought > 0) RefreshStationViews();
            return bought;
        }

        public int SellCargo(int cargo, int units)
        {
            if (Phase != GamePhase.Station) return 0;
            var st = Current;
            int sold = 0, earned = 0;
            for (var n = Train.Chain.Tail; n != null && sold < units; n = n.Prev)
            {
                var w = n.Value;
                while (w.CargoIndex == cargo && w.CargoUnits > 0 && sold < units)
                {
                    earned += st.SellPrice[cargo];
                    w.CargoUnits--;
                    sold++;
                    st.Saturation[cargo] += 0.025f;
                    st.Stock[cargo]++;
                    RecomputePrice(CurrentStation, cargo);
                }
                if (w.CargoUnits == 0) w.CargoIndex = -1;
            }
            if (earned > 0)
            {
                Wallet.Earn(earned);
                RefreshStationViews();
            }
            return earned;
        }

        public int SellAllCargo()
        {
            int total = 0;
            for (int c = 0; c < Cargo.Length; c++)
            {
                int held = HeldUnits(c);
                if (held > 0) total += SellCargo(c, held);
            }
            if (total > 0) Telegraph.Post("Tüm yük satıldı: +" + total + " ₺");
            return total;
        }

        /// <summary>
        /// Auto-Load: sort cargo by expected profit per weight (descending merge sort), then fill greedily.
        /// A classic fractional-knapsack heuristic: good enough, O(c log c + units).
        /// </summary>
        public int AutoLoad()
        {
            if (Phase != GamePhase.Station) return 0;
            int n = 0;
            for (int c = 0; c < Cargo.Length; c++)
            {
                if (Current.Stock[c] <= 0) continue;
                int bestSell = 0;
                for (int s = 0; s < Stations.Length; s++)
                    if (s != CurrentStation && Stations[s].SellPrice[c] > bestSell) bestSell = Stations[s].SellPrice[c];
                float profit = bestSell - Current.BuyPrice[c];
                if (profit <= 0f) continue;
                _autoLoadScore[c] = profit / Cargo[c].Weight;
                _autoLoadOrder[n++] = c;
            }
            Sorts.MergeSort(_autoLoadOrder, n, _autoLoadBuffer, new ScoreComparer(_autoLoadScore));

            int total = 0;
            for (int i = 0; i < n; i++) total += BuyCargo(_autoLoadOrder[i], 999);
            Telegraph.Post(total > 0 ? "Otomatik yükleme: " + total + " birim yük alındı." : "Otomatik yükleme: kârlı ya da sığacak mal yok.");
            return total;
        }

        private sealed class ScoreComparer : System.Collections.Generic.IComparer<int>
        {
            private readonly float[] _score;
            public ScoreComparer(float[] score) { _score = score; }
            public int Compare(int a, int b) => _score[b].CompareTo(_score[a]); // descending
        }

        private Wagon FindCargoSlot(int cargo)
        {
            float weight = Cargo[cargo].Weight;
            Wagon empty = null;
            for (var n = Train.Chain.Head; n != null; n = n.Next)
            {
                var w = n.Value;
                if (w.Kind != WagonKind.Cargo) continue;
                if (w.CargoIndex == cargo && w.FreeWeight(Cargo) >= weight) return w;
                if (empty == null && w.CargoIndex < 0) empty = w;
            }
            return empty != null && empty.Spec.Capacity >= weight ? empty : null;
        }

        // ------------------------------------------------------------------ workshop (Upgrade)

        public bool CanUseWorkshop => Phase == GamePhase.Station && Current.Spec.HasWorkshop;

        public bool BuyWagon(WagonSpec spec, int index)
            => CanUseWorkshop && Workshop.Do(new BuyWagonCommand(this, spec, index));

        public bool SellWagon(Wagon wagon)
        {
            if (!CanUseWorkshop) return false;
            if (!wagon.IsEmpty) { Telegraph.Post("Önce vagonu boşalt: dolu vagon satılamaz."); return false; }
            return Workshop.Do(new SellWagonCommand(this, wagon));
        }

        public int PartLevel(int part) => _partLevels[part];
        public int PartCost(int part) => Content.Parts[part].Price * (_partLevels[part] + 1);
        internal void SetPartLevel(int part, int level) => _partLevels[part] = level;
        public bool BuyPart(int part) => CanUseWorkshop && Workshop.Do(new BuyPartCommand(this, part));
        public float BoostCooldown => Rules.BoostCooldown / PartFactor(PartKind.Firebox);

        /// <summary>1 plus the bonus of every level bought for this kind of part.</summary>
        public float PartFactor(PartKind kind)
        {
            float f = 1f;
            for (int i = 0; i < _partLevels.Length; i++)
                if (Content.Parts[i].Kind == kind) f += Content.Parts[i].Bonus * _partLevels[i];
            return f;
        }

        public bool AutoArrangeWagons() => CanUseWorkshop && Workshop.Do(new AutoArrangeCommand(this));
        public bool TurnAroundWagons() => CanUseWorkshop && Workshop.Do(new TurnaroundCommand(this));

        // ------------------------------------------------------------------ canyon track editor

        public bool PlaceTrack(int x, int y)
        {
            if (!AtCanyon) return false;
            return TrackHistory.Do(new PlaceTrackCommand(Canyon, Wallet, x, y, Rules.TrackTileCost));
        }

        public bool RemoveTrack(int x, int y)
        {
            if (!AtCanyon) return false;
            return TrackHistory.Do(new RemoveTrackCommand(Canyon, Wallet, x, y, Rules.TrackTileCost));
        }

        public bool CanyonConnected() => Canyon.IsConnected(CanyonPath);

        public bool CommitCanyon()
        {
            if (!AtCanyon || !Canyon.IsConnected(CanyonPath)) return false;
            Network.Edge(CanyonLine).Broken = false;
            TrackHistory.Clear();
            Telegraph.Post(Network.Edge(CanyonLine).Name + " yeniden açıldı! Altınova artık ulaşılabilir.");
            Notice?.Invoke("canyon");
            return true;
        }

        // ------------------------------------------------------------------ routing and journey

        public bool PlanRoute(int destination)
        {
            PlannedRoute.Clear();
            Destination = -1;
            if (destination == CurrentStation || destination < 0) return false;
            if (!Planner.FindFastest(CurrentStation, destination, Weather, PlannedRoute, out float cost)) return false;
            FastestStops = PlannedRoute.Count - 1;
            if (PreferFewestStops)
            {
                Planner.FindFewestHops(CurrentStation, destination, Weather, PlannedRoute);
                cost = 0f;
                for (int i = 1; i < PlannedRoute.Count; i++)
                {
                    int e = Network.FindEdge(PlannedRoute[i - 1], PlannedRoute[i]);
                    cost += Network.Edge(e).Length * Weather.Factor(e);
                }
            }
            Destination = destination;
            PlannedCost = cost;
            return true;
        }

        /// <summary>Off: Dijkstra, the fastest way around storms. On: BFS, the fewest stops.</summary>
        public bool PreferFewestStops { get; private set; }
        public int FastestStops { get; private set; }

        public void ToggleRouteMode()
        {
            PreferFewestStops = !PreferFewestStops;
            if (Phase == GamePhase.Station && Destination >= 0) PlanRoute(Destination);
        }

        public bool Depart()
        {
            if (Phase != GamePhase.Station || PlannedRoute.Count < 2) return false;
            // Re-plan in case a storm closed a line since the player chose the route.
            if (!PlanRoute(Destination))
            {
                Telegraph.Post("Rota fırtınayla kapandı! Başka bir hedef seç.");
                return false;
            }

            // Prepend the arrival line so the parked wagons stay on the rails and follow the locomotive out.
            _pathStations.Clear();
            bool prepend = _arrivedFrom >= 0 && _arrivedFrom != PlannedRoute[1];
            if (prepend) _pathStations.Add(_arrivedFrom);
            for (int i = 0; i < PlannedRoute.Count; i++) _pathStations.Add(PlannedRoute[i]);
            Path.Build(Network, _pathStations);
            Phase = GamePhase.Journey;
            // Straight on: the train already stands where the curve begins. Back the way it came: the locomotive
            // runs around to the other end, so the whole train stays on the same piece of track.
            LocoDistance = prepend
                ? Network.StraightDistance(_arrivedFrom, CurrentStation) - TrackPath.JunctionRadius
                : TrackPath.JunctionRadius + Train.WagonCount * Rules.WagonSpacing;
            BoostLeft = BoostCooldownLeft = 0f;
            Speed = 0f;
            JourneyTime = 0f;
            Compass.Clear();
            Workshop.Clear();
            Train.UpdateFollow(LocoDistance);
            _journeyToken++;

            // Bandit risk grows with distance and the destination's reputation.
            float risk = Math.Min(0.9f, 0.15f + Stations[Destination].Spec.BanditRisk * 0.6f + Path.Length / 2200f + ChapterIndex * 0.05f);
            float eta = Path.Length / (Content.Locomotive.MaxSpeed * 0.8f);
            if (_rng.Chance(risk))
            {
                int wave = Math.Min(Content.Waves.Length - 1, Math.Max(0, ChapterIndex - 1 + _rng.Range(0, 2)));
                Scheduler.Schedule(WorldTime + eta * _rng.Range(0.2f, 0.45f),
                    new WorldEvent { Type = WorldEventType.BanditAttack, Target = wave, Token = _journeyToken });
            }
            Scheduler.Schedule(WorldTime + eta * _rng.Range(0.1f, 0.25f),
                new WorldEvent { Type = WorldEventType.Telegraph, Token = _journeyToken, Text = RandomFlavour() });

            Telegraph.Post("Kara Sadakat " + Stations[Destination].Spec.Name + " yönüne yola çıktı. (W: gaz, S: fren/geri)");
            Notice?.Invoke("depart");
            return true;
        }

        private void Arrive()
        {
            int arrived = Destination;
            _arrivedFrom = PlannedRoute.Count >= 2 ? PlannedRoute[PlannedRoute.Count - 2] : -1;
            Phase = GamePhase.Station;
            CurrentStation = arrived;
            Speed = 0f;
            BoostLeft = 0f;
            Attack.Cancel();
            Compass.Clear();

            if (Detached.Count > 0)
            {
                int lost = Detached.Count;
                WagonsLost += lost;
                Detached.Clear();
                Telegraph.Post(lost + " vagon bozkırda kaldı ve yağmalandı.");
            }

            int fares = 0, delivered = 0;
            for (var n = Train.Chain.Head; n != null; n = n.Next)
            {
                var ps = n.Value.Passengers;
                if (ps == null) continue;
                for (int i = ps.Count - 1; i >= 0; i--)
                {
                    if (ps[i].Destination != arrived) continue;
                    fares += ps[i].Fare;
                    delivered++;
                    ps.RemoveAtSwapBack(i);
                }
            }
            if (delivered > 0)
            {
                Wallet.Earn(fares);
                PassengersDelivered += delivered;
                Telegraph.Post(delivered + " yolcu indi, bilet geliri: +" + fares + " ₺");
            }

            Telegraph.Post(Current.Spec.Name + ": " + Current.Spec.Description);
            MarkVisited(arrived);
            PlannedRoute.Clear();
            Destination = -1;

            var platform = Current.Platform;
            while (platform.WaitingCount < 4) SpawnPassenger(arrived, false);
            RefreshStationViews();
            Notice?.Invoke("arrive");

            if (arrived == Content.FinalStation)
            {
                Phase = GamePhase.Victory;
                Telegraph.Post("Altınova peronunda tanıdık bir siluet... " + Content.SiblingName + "! Demiryolu kardeşleri yeniden buluşturdu.");
            }
        }

        private void CutCoupling()
        {
            if (Detached.Count > 0 || Train.WagonCount == 0)
            {
                StealMoney();
                return;
            }
            // Bandits pick a random unarmoured wagon and cut the coupling in front of it.
            int candidates = 0;
            for (var n = Train.Chain.Head.Next; n != null; n = n.Next) if (n.Value.Kind != WagonKind.Armored) candidates++;
            if (candidates == 0) { StealMoney(); return; }

            int pick = _rng.Range(0, candidates);
            DLNode<Wagon> target = null;
            for (var n = Train.Chain.Head.Next; n != null; n = n.Next)
            {
                if (n.Value.Kind == WagonKind.Armored) continue;
                if (pick-- == 0) { target = n; break; }
            }

            Detached = Train.DetachAfter(target.Prev); // breakaway = SplitAfter
            DetachedDistance = target.Value.Distance - 0.6f; // the cut opens a small gap
            DetachedSpeed = Speed * 0.85f;
            LastCutEventId++;
            Telegraph.Post("Eşkıyalar kuplörü kesti! " + Detached.Count + " vagon koptu. Geri gel (S) ya da Zaman Pusulası'nı kullan (R).");
            Notice?.Invoke("cut");
        }

        private void StealMoney()
        {
            int loss = Math.Min(Wallet.Money, Math.Max(50, Wallet.Money / 10));
            Wallet.Spend(loss);
            Telegraph.Post("Eşkıyalar kasadan " + loss + " ₺ çaldı!");
        }

        private TrainSnapshot MakeSnapshot() => new TrainSnapshot
        {
            LocoDistance = LocoDistance,
            Speed = Speed,
            DetachedDistance = DetachedDistance,
            DetachedSpeed = DetachedSpeed,
            AttachedWagons = Train.WagonCount,
            JourneyTime = JourneyTime,
        };

        private void ApplySnapshot(in TrainSnapshot s)
        {
            LocoDistance = s.LocoDistance;
            Speed = s.Speed;
            JourneyTime = s.JourneyTime;

            if (Train.WagonCount != s.AttachedWagons)
            {
                // Restore the structure: recouple everything, then split at the recorded count.
                if (Detached.Count > 0) Train.Recouple(Detached);
                if (s.AttachedWagons < Train.WagonCount)
                    Detached = Train.DetachAfterWagonCount(s.AttachedWagons);
                Notice?.Invoke("rewind-structure");
            }
            DetachedDistance = s.DetachedDistance;
            DetachedSpeed = s.DetachedSpeed;
            Train.UpdateFollow(LocoDistance);
            if (Detached.Count > 0) TrainChain.Follow(Detached, DetachedDistance, Rules.WagonSpacing);
        }

        // ------------------------------------------------------------------ world events

        private void ScheduleWorld(WorldEventType type, float delay, int target = 0, int value = 0)
            => Scheduler.Schedule(WorldTime + delay, new WorldEvent { Type = type, Target = target, Value = value });

        private void ProcessEvents()
        {
            while (Scheduler.TryPopDue(WorldTime, out var e))
            {
                switch (e.Type)
                {
                    case WorldEventType.Telegraph:
                        if (e.Token == 0 || (e.Token == _journeyToken && Phase == GamePhase.Journey)) Telegraph.Post(e.Text);
                        break;

                    case WorldEventType.BanditAttack:
                        if (e.Token != _journeyToken || Phase != GamePhase.Journey || Attack.Active) break;
                        Attack.Start(Content.Waves[e.Target]);
                        Telegraph.Post(Attack.WaveName + " saldırıyor! Fareyle nişan al, sol tıkla ateş et. Zırhlı vagonlar yardım eder.");
                        Notice?.Invoke("attack");
                        break;

                    case WorldEventType.StormStart:
                    {
                        int edge = _rng.Range(0, Network.EdgeCount);
                        if (Network.Edge(edge).Broken) edge = (edge + 1) % Network.EdgeCount;
                        int intensity = _rng.Chance(0.4f) ? 3 : _rng.Range(1, 3);
                        Weather.SetStorm(edge, intensity);
                        Telegraph.Post(intensity >= 3
                            ? "TUZ FIRTINASI: " + Network.Edge(edge).Name + " kapandı!"
                            : "Tuz fırtınası " + Network.Edge(edge).Name + " üzerinde: hat yavaşladı.");
                        ScheduleWorld(WorldEventType.StormEnd, _rng.Range(Rules.StormDurationMin, Rules.StormDurationMax), edge);
                        ScheduleWorld(WorldEventType.StormStart, _rng.Range(Rules.StormIntervalMin, Rules.StormIntervalMax));
                        if (Phase == GamePhase.Station && Destination >= 0) PlanRoute(Destination);
                        break;
                    }

                    case WorldEventType.StormEnd:
                        Weather.SetStorm(e.Target, 0f);
                        Telegraph.Post(Network.Edge(e.Target).Name + " üzerinde fırtına dindi.");
                        if (Phase == GamePhase.Station && Destination >= 0) PlanRoute(Destination);
                        break;

                    case WorldEventType.ConsortiumRig:
                    {
                        int s = _rng.Range(0, Stations.Length);
                        int c = _rng.Range(0, Cargo.Length);
                        Stations[s].Rig[c] = 0.55f;
                        RecomputePrice(s, c);
                        Telegraph.Post("Konsorsiyum " + Stations[s].Spec.Name + " pazarında " + Cargo[c].Name + " fiyatını çökertti!");
                        ScheduleWorld(WorldEventType.ConsortiumEnd, 60f, s, c);
                        ScheduleWorld(WorldEventType.ConsortiumRig, _rng.Range(Rules.ConsortiumIntervalMin, Rules.ConsortiumIntervalMax));
                        if (_rng.Chance(0.5f)) ScheduleWorld(WorldEventType.VipArrival, _rng.Range(5f, 20f));
                        RefreshStationViews();
                        break;
                    }

                    case WorldEventType.ConsortiumEnd:
                        Stations[e.Target].Rig[e.Value] = 1f;
                        RecomputePrice(e.Target, e.Value);
                        RefreshStationViews();
                        break;

                    case WorldEventType.VipArrival:
                        if (Phase == GamePhase.Station)
                        {
                            SpawnPassenger(CurrentStation, true);
                            Telegraph.Post("Vali peronda! VIP yolcular sıranın önüne geçer.");
                        }
                        else ScheduleWorld(WorldEventType.VipArrival, 15f);
                        break;
                }
            }
        }

        // ------------------------------------------------------------------ economy helpers

        private void RecomputePrices(int station)
        {
            for (int c = 0; c < Cargo.Length; c++) RecomputePrice(station, c);
        }

        private void RecomputePrice(int station, int cargo)
        {
            var st = Stations[station];
            float basePrice = Cargo[cargo].BasePrice;
            float buy = basePrice * (st.Produces(cargo) ? 0.65f : 1.15f);
            float sell = basePrice * (st.Demands(cargo) ? 1.7f : st.Produces(cargo) ? 0.5f : 0.95f);
            sell *= Math.Max(0.45f, 1f - st.Saturation[cargo]) * st.Rig[cargo];
            st.BuyPrice[cargo] = Math.Max(1, (int)Math.Round(buy));
            st.SellPrice[cargo] = Math.Max(1, (int)Math.Round(sell));
        }

        private float _recoverAccumulator;

        private void RecoverPrices(float dt)
        {
            _recoverAccumulator += dt;
            if (_recoverAccumulator < 1f) return;
            _recoverAccumulator -= 1f;
            for (int s = 0; s < Stations.Length; s++)
            {
                var st = Stations[s];
                for (int c = 0; c < Cargo.Length; c++)
                {
                    if (st.Saturation[c] > 0f) st.Saturation[c] = Math.Max(0f, st.Saturation[c] - 0.01f);
                    if (st.Produces(c) && st.Stock[c] < 80 && _rng.Chance(0.3f)) st.Stock[c]++;
                }
                RecomputePrices(s);
            }
            if (Phase == GamePhase.Station) RefreshStationViews();
        }

        public void RefreshStationViews()
        {
            Market.Rebuild(Current, Cargo, _heldUnits);
            Market.Sort();
            Manifest.Rebuild(Train, Cargo);
            Tips.Compute(Stations, Cargo.Length);
        }

        private void SpawnPassenger(int station, bool vip)
        {
            int dest = _rng.Range(0, Stations.Length - 1);
            if (dest >= station) dest++;
            if (dest == Content.FinalStation && !CanyonRepaired) dest = (dest + 1) % Stations.Length;
            if (dest == station) dest = (dest + 1) % Stations.Length;

            float distance = Network.StraightDistance(station, dest);
            var p = new Passenger
            {
                Id = _nextPassengerId++,
                Name = FirstNames[_rng.Range(0, FirstNames.Length)],
                Destination = dest,
                Fare = (int)(15 + distance * 0.22f) * (vip ? 3 : 1),
                MaxPatience = _rng.Range(35f, 75f),
                IsVip = vip,
                VipRank = vip ? _rng.Range(0, 3) : 0,
            };
            if (vip) p.Name = "Vali " + p.Name;
            p.Patience = p.MaxPatience;
            Stations[station].Platform.Arrive(p);
        }

        private void MarkVisited(int station)
        {
            var st = Stations[station];
            if (!st.Visited)
            {
                st.Visited = true;
                VisitedCount++;
                if (VisitedCount > 1)
                {
                    Wallet.Earn(150);
                    Telegraph.Post("Yeni şehir hatta bağlandı: " + st.Spec.Name + " (+150 ₺)");
                }
            }
            while (ChapterIndex + 1 < Content.Chapters.Length && VisitedCount >= Content.Chapters[ChapterIndex + 1].RequiredVisits)
            {
                ChapterIndex++;
                Telegraph.Post(Chapter.Title);
                Telegraph.Post(Chapter.Intro);
                Notice?.Invoke("chapter");
            }
        }

        private string RandomFlavour()
        {
            switch (_rng.Range(0, 5))
            {
                case 0: return "Telgraf: 'Kervansaray'da kumaş bol, Tuzgölü'nde kumaşa hasret var.'";
                case 1: return "Telgraf: 'Kızılkaya gümüşü Kanyonağzı'nda altın değerinde.'";
                case 2: return "Telgraf: 'Bozkır'da tahıl ucuz, Demirhisar ekmeğe muhtaç.'";
                case 3: return "Telgraf: '" + Content.SiblingName + " son görüldüğünde güneye, kanyona gidiyordu.'";
                default: return "Telgraf: 'Konsorsiyum ajanları istasyonlarda dolaşıyor. Fiyatlara dikkat.'";
            }
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);

        private static float MoveTowards(float current, float target, float maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta) return target;
            return current + Math.Sign(target - current) * maxDelta;
        }
    }
}
