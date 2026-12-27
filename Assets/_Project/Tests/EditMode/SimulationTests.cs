using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using IronCaravan.Collections;
using IronCaravan.Simulation;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace IronCaravan.Tests
{
    public sealed class SimulationTests
    {
        private const float Dt = 0.02f;
        private static CaravanGame NewGame(int seed = 5) => new CaravanGame(DemoContent.Create(), seed);

        private static CaravanGame OnTheRoad(int target = 3)
        {
            var g = NewGame();
            Assert.That(g.PlanRoute(target) && g.Depart());
            return g;
        }

        private static int[] WagonIds(CaravanGame g)
        {
            var ids = new int[g.Train.WagonCount];
            for (int i = 0; i < ids.Length; i++) ids[i] = g.Train.WagonAt(i).Id;
            return ids;
        }

        // ---------------------------------------------------------------- track editor

        [Test]
        public void TrackEditor_200StepsUndoneRestoreTheExactMap()
        {
            var grid = new TrackGrid(DemoContent.Create().CanyonLayout);
            var wallet = new Wallet(100000);
            var history = new TrackEditHistory();
            ulong start = grid.StateHash();
            var rng = new Random(11);
            while (history.UndoCount < 200)
            {
                int x = rng.Next(grid.Width), y = rng.Next(grid.Height);
                history.Do(grid.Get(x, y) == TileType.Track
                    ? (IEditorCommand)new RemoveTrackCommand(grid, wallet, x, y, 30)
                    : new PlaceTrackCommand(grid, wallet, x, y, 30));
            }
            ulong end = grid.StateHash();
            int money = wallet.Money;
            for (int i = 0; i < 200; i++) Assert.That(history.Undo());
            Assert.That(grid.StateHash(), Is.EqualTo(start));
            Assert.That(wallet.Money, Is.EqualTo(100000));
            for (int i = 0; i < 200; i++) Assert.That(history.Redo());
            Assert.That(grid.StateHash(), Is.EqualTo(end));
            Assert.That(wallet.Money, Is.EqualTo(money));
        }

        [Test]
        public void NewCommandClearsTheRedoBranch()
        {
            var grid = new TrackGrid(DemoContent.Create().CanyonLayout);
            var history = new TrackEditHistory();
            history.Do(new PlaceTrackCommand(grid, null, 0, 0, 0));
            history.Undo();
            history.Do(new PlaceTrackCommand(grid, null, 1, 0, 0));
            Assert.That(history.CanRedo, Is.False);
        }

        // ---------------------------------------------------------------- Time Compass

        [Test]
        public void TimeCompass_Holds500RecordsUnder4Megabytes()
        {
            var compass = new TimeCompass();
            for (int i = 0; i < 800; i++) compass.Record(new TrainSnapshot { JourneyTime = i });
            Assert.That(compass.Capacity, Is.EqualTo(500));
            Assert.That(compass.Count, Is.EqualTo(500));
            Assert.That(compass.TryPeekOldest(out var oldest) && oldest.JourneyTime == 300f);
            Assert.That(Marshal.SizeOf(typeof(TrainSnapshot)) * compass.Capacity, Is.LessThan(4 * 1024 * 1024));
        }

        [Test]
        public void Rewind_SnapsADetachedWagonBack()
        {
            var g = OnTheRoad();
            var go = new JourneyInput { Throttle = 1f };
            for (int i = 0; i < 100; i++) g.FixedTick(Dt, go);
            var before = WagonIds(g);
            g.Attack.Start(g.Content.Waves[0]);
            int guard = 0;
            while (g.Detached.Count == 0 && guard++ < 1000) g.FixedTick(Dt, go);
            Assert.That(g.Detached.Count, Is.GreaterThan(0), "bandits must cut a coupling when nobody shoots");
            for (int i = 0; i < 25; i++) g.FixedTick(Dt, new JourneyInput { Throttle = 1f });
            guard = 0;
            while (g.Detached.Count > 0 && guard++ < 500) g.FixedTick(Dt, new JourneyInput { Rewind = true });
            Assert.That(g.Detached.Count, Is.Zero);
            Assert.That(WagonIds(g), Is.EqualTo(before));
        }

        // ---------------------------------------------------------------- queues

        [Test]
        public void Platform_SkipsPassengersWhoGaveUp_AndBoardsVipFirst()
        {
            var q = new PlatformQueue();
            q.Arrive(new Passenger { Id = 1, Patience = 1f });
            q.Arrive(new Passenger { Id = 2, Patience = 100f });
            q.Arrive(new Passenger { Id = 3, Patience = 100f, IsVip = true });
            Assert.That(q.Tick(2f), Is.EqualTo(1));
            Assert.That(q.TryBoardNext(out var first) && first.Id == 3);
            Assert.That(q.TryBoardNext(out var second) && second.Id == 2);
            Assert.That(q.TryBoardNext(out _), Is.False);
        }

        [Test]
        public void Telegraph_ShowsMessagesInOrder()
        {
            var feed = new TelegraphFeed();
            string seen = "";
            feed.MessageShown += m => seen += m;
            feed.Post("a"); feed.Post("b"); feed.Post("c");
            for (int i = 0; i < 1000; i++) feed.Tick(Dt);
            Assert.That(seen, Is.EqualTo("abc"));
        }

        [Test]
        public void Bandits_RiderShotOutOfTurnIsSkipped()
        {
            var a = new BanditAttack();
            a.Start(new BanditWaveSpec { Name = "w", Count = 3, HitsPerBandit = 1, TimePerBandit = 5f });
            int first = a.RiderId(0), last = a.RiderId(2);
            Assert.That(a.Tick(Dt, 0, 2, 0), Is.EqualTo(AttackResult.BanditDefeated)); // the middle one falls
            Assert.That(a.RiderId(0), Is.EqualTo(first));
            Assert.That(a.RiderId(1), Is.EqualTo(last));
            a.Tick(Dt, 0, 1, 0);
            Assert.That(a.RiderId(0), Is.EqualTo(last));
            Assert.That(a.Tick(Dt, 0, 1, 0), Is.EqualTo(AttackResult.Repelled));
        }

        [Test]
        public void Bandits_TimeoutCutsTheCoupling()
        {
            var a = new BanditAttack();
            a.Start(new BanditWaveSpec { Name = "w", Count = 2, HitsPerBandit = 3, TimePerBandit = 1f });
            var result = AttackResult.None;
            for (int i = 0; i < 60 && result == AttackResult.None; i++) result = a.Tick(Dt, 0, 0, 0);
            Assert.That(result, Is.EqualTo(AttackResult.CouplingCut));
        }

        // ---------------------------------------------------------------- routing

        [Test]
        public void Dijkstra_AvoidsAClosedLine_AndBfsFindsFewestStops()
        {
            // 0-1 direct but long; 0-2-3-1 is a detour.
            var net = new RailNetwork(new[] { 0f, 100f, 30f, 60f }, new[] { 0f, 0f, 10f, 10f });
            net.AddEdge(0, 1, "direct"); net.AddEdge(0, 2, "a"); net.AddEdge(2, 3, "b"); net.AddEdge(3, 1, "c");
            var weather = new Weather(net);
            var planner = new RoutePlanner(net);
            var route = new DynamicArray<int>();
            Assert.That(planner.FindFastest(0, 1, weather, route, out _));
            Assert.That(route.Count, Is.EqualTo(2));
            weather.SetStorm(0, 1f); // slower than the detour
            planner.FindFastest(0, 1, weather, route, out _);
            Assert.That(route.Count, Is.EqualTo(4));
            planner.FindFewestHops(0, 1, weather, route);
            Assert.That(route.Count, Is.EqualTo(2), "BFS ignores weather that only slows");
            weather.SetStorm(0, 3f); // closed
            planner.FindFewestHops(0, 1, weather, route);
            Assert.That(route.Count, Is.EqualTo(4));
            weather.SetStorm(1, 3f);
            Assert.That(planner.FindFastest(0, 1, weather, route, out _), Is.False);
        }

        [Test]
        public void Dijkstra_200Stations600Lines_UnderOneMillisecond()
        {
            const int stations = 200, lines = 600;
            var rng = new Random(1);
            var xs = new float[stations]; var ys = new float[stations];
            for (int i = 0; i < stations; i++) { xs[i] = rng.Next(1000); ys[i] = rng.Next(1000); }
            var net = new RailNetwork(xs, ys);
            for (int i = 1; i < stations; i++) net.AddEdge(i, rng.Next(i), "l" + i); // connected
            while (net.EdgeCount < lines)
            {
                int a = rng.Next(stations), b = rng.Next(stations);
                if (a != b && net.FindEdge(a, b) < 0) net.AddEdge(a, b, "x" + net.EdgeCount);
            }
            var planner = new RoutePlanner(net);
            var weather = new Weather(net);
            var route = new DynamicArray<int>(stations);
            for (int i = 0; i < 50; i++) planner.FindFastest(i, 199 - i, weather, route, out _); // JIT warm-up
            var times = new double[100];
            for (int i = 0; i < 100; i++)
            {
                var w = Stopwatch.StartNew();
                Assert.That(planner.FindFastest(i, 199 - i, weather, route, out _));
                times[i] = w.Elapsed.TotalMilliseconds;
            }
            Array.Sort(times);
            UnityEngine.Debug.Log("[IronCaravan] DIJKSTRA 200/600 median " + times[50].ToString("0.000") + " ms, p95 " + times[95].ToString("0.000") + " ms");
            Assert.That(times[50], Is.LessThan(1.0));
        }

        // ---------------------------------------------------------------- economy and workshop

        [Test]
        public void Market_SecondSortKeepsTheFirstOrderInsideTies()
        {
            var g = NewGame();
            g.Market.SortBy(MarketColumn.Rarity);
            g.Market.SortBy(MarketColumn.Rarity); // ascending
            var order = new int[g.Market.Count];
            for (int i = 0; i < order.Length; i++) order[g.Market[i].CargoIndex] = i;
            g.Market.SortBy(MarketColumn.Held); // nothing on board: every row ties
            for (int i = 0; i < order.Length; i++) Assert.That(order[g.Market[i].CargoIndex], Is.EqualTo(i));
        }

        [Test]
        public void Leaderboard_10001RowsSorted()
        {
            var g = NewGame();
            g.Leaderboard.UpdatePlayer(4000);
            Assert.That(g.Leaderboard.Count, Is.EqualTo(10001));
            for (int i = 1; i < g.Leaderboard.Count; i++) Assert.That(g.Leaderboard[i].Score, Is.LessThanOrEqualTo(g.Leaderboard[i - 1].Score));
            Assert.That(g.Leaderboard[g.Leaderboard.PlayerRank - 1].IsPlayer);
        }

        [Test]
        public void Workshop_WagonsPartsAndShuntingUndoCompletely()
        {
            var g = NewGame();
            g.Wallet.Add(5000);
            int money = g.Wallet.Money;
            var ids = WagonIds(g);
            Assert.That(g.BuyWagon(g.FindWagonSpec(WagonKind.Armored), 1)); // slots in mid-train
            Assert.That(g.Train.WagonAt(1).Kind, Is.EqualTo(WagonKind.Armored));
            Assert.That(g.BuyPart(0) && g.BuyPart(0));
            Assert.That(g.PartFactor(PartKind.Boiler), Is.EqualTo(1.4f).Within(0.001f));
            Assert.That(g.TurnAroundWagons());
            Assert.That(g.AutoArrangeWagons());
            while (g.Workshop.CanUndo) g.Workshop.Undo();
            Assert.That(WagonIds(g), Is.EqualTo(ids));
            Assert.That(g.PartLevel(0), Is.Zero);
            Assert.That(g.Wallet.Money, Is.EqualTo(money));
        }

        // ---------------------------------------------------------------- journey

        [Test]
        public void Boost_IsFasterAndThenCoolsDown()
        {
            var g = OnTheRoad();
            for (int i = 0; i < 150; i++) g.FixedTick(Dt, new JourneyInput { Throttle = 1f });
            float normal = g.Speed;
            g.FixedTick(Dt, new JourneyInput { Throttle = 1f, Boost = true });
            for (int i = 0; i < 100; i++) g.FixedTick(Dt, new JourneyInput { Throttle = 1f });
            Assert.That(g.Speed, Is.GreaterThan(normal * 1.3f));
            for (int i = 0; i < 110; i++) g.FixedTick(Dt, new JourneyInput { Throttle = 1f });
            Assert.That(g.BoostReady, Is.False);
        }

        [Test]
        public void JourneyTick_AllocatesNothing()
        {
            var g = OnTheRoad();
            var go = new JourneyInput { Throttle = 1f };
            for (int i = 0; i < 10; i++) g.FixedTick(Dt, go);
            Assert.That(() => { for (int i = 0; i < 40; i++) g.FixedTick(Dt, go); }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void AttackTick_AllocatesNothing()
        {
            var g = OnTheRoad();
            g.Attack.Start(g.Content.Waves[1]);
            var a = g.Attack;
            a.Tick(Dt, 0, 2, 1);
            Assert.That(() => { for (int i = 0; i < 40; i++) { a.Tick(Dt, 0, 2, 1); if (a.Active) a.RiderId(0); } }, Is.Not.AllocatingGCMemory());
        }
    }
}
