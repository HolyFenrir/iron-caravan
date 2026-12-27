using System;
using IronCaravan.Simulation;
using UnityEngine;

namespace IronCaravan.Runtime.Data
{
    [Serializable]
    public struct RailLineEntry
    {
        public string name;
        public StationDefinition a;
        public StationDefinition b;
        public bool startsBroken;
    }

    [Serializable]
    public struct ChapterEntry
    {
        public string title;
        [TextArea] public string intro;
        public int requiredVisits;
    }

    /// <summary>The root data asset: every number a designer may tune lives here or in the referenced definitions.</summary>
    [CreateAssetMenu(menuName = "Iron Caravan/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [Header("Content")]
        [SerializeField] private CargoDefinition[] cargo;
        [SerializeField] private WagonDefinition locomotive;
        [SerializeField] private WagonDefinition[] wagons;
        [SerializeField] private PartDefinition[] parts;
        [SerializeField] private StationDefinition[] stations;
        [SerializeField] private RailLineEntry[] lines;
        [SerializeField] private BanditWaveDefinition[] waves;
        [SerializeField] private ChapterEntry[] chapters;
        [SerializeField] private StationDefinition startStation;
        [SerializeField] private StationDefinition finalStation;
        [SerializeField] private string siblingName = "Deniz";
        [SerializeField] private string[] canyonLayout;

        [Header("Rules")]
        [SerializeField] private int startMoney = 900;
        [SerializeField] private int goalMoney = 5000;
        [SerializeField] private float wagonSpacing = 3.1f;
        [SerializeField] private int trackTileCost = 30;
        [SerializeField] private float compassSeconds = 10f;
        [SerializeField] private float passengerInterval = 5f;
        [SerializeField] private int maxPlatform = 12;
        [SerializeField] private int seed = 1887;

        [Header("View")]
        [SerializeField] private VisualTheme theme;
        [SerializeField] private SoundBank sounds;

        public CargoDefinition[] Cargo => cargo;
        public WagonDefinition Locomotive => locomotive;
        public WagonDefinition[] Wagons => wagons;
        public StationDefinition[] Stations => stations;
        public VisualTheme Theme => theme;
        public SoundBank Sounds => sounds;
        public int Seed => seed;

        /// <summary>Wagon definitions indexed by <see cref="WagonSpec.DefinitionIndex"/>: [locomotive, wagons...].</summary>
        public WagonDefinition WagonByIndex(int index) => index == 0 ? locomotive : wagons[index - 1];

        /// <summary>Converts assets into the pure C# content the simulation understands.</summary>
        public GameContent BuildContent()
        {
            var c = new GameContent
            {
                Cargo = new CargoSpec[cargo.Length],
                Wagons = new WagonSpec[wagons.Length],
                Parts = new PartSpec[parts.Length],
                Stations = new StationSpec[stations.Length],
                Lines = new RailLineSpec[lines.Length],
                Waves = new BanditWaveSpec[waves.Length],
                Chapters = new ChapterSpec[chapters.Length],
                CanyonLayout = canyonLayout,
                SiblingName = siblingName,
                Rules = new GameRules
                {
                    StartMoney = startMoney, GoalMoney = goalMoney, WagonSpacing = wagonSpacing,
                    TrackTileCost = trackTileCost, CompassSeconds = compassSeconds,
                    FixedHz = Mathf.RoundToInt(1f / Time.fixedDeltaTime),
                    PassengerInterval = passengerInterval, MaxPlatform = maxPlatform,
                },
            };

            for (int i = 0; i < cargo.Length; i++)
                c.Cargo[i] = new CargoSpec { Id = cargo[i].name, Name = cargo[i].DisplayName, BasePrice = cargo[i].BasePrice, Weight = cargo[i].Weight, Rarity = cargo[i].Rarity };

            for (int i = 0; i < parts.Length; i++) c.Parts[i] = parts[i].ToSpec();
            c.Locomotive = ToSpec(locomotive, 0);
            for (int i = 0; i < wagons.Length; i++) c.Wagons[i] = ToSpec(wagons[i], i + 1);

            for (int i = 0; i < stations.Length; i++)
            {
                var s = stations[i];
                c.Stations[i] = new StationSpec
                {
                    Id = s.name, Name = s.DisplayName, Description = s.Description,
                    X = s.MapPosition.x, Y = s.MapPosition.y,
                    Produces = Indices(s.Produces), Demands = Indices(s.Demands),
                    BanditRisk = s.BanditRisk, HasWorkshop = s.HasWorkshop,
                };
            }

            for (int i = 0; i < lines.Length; i++)
                c.Lines[i] = new RailLineSpec { Name = lines[i].name, A = Array.IndexOf(stations, lines[i].a), B = Array.IndexOf(stations, lines[i].b), StartsBroken = lines[i].startsBroken };

            for (int i = 0; i < waves.Length; i++)
                c.Waves[i] = new BanditWaveSpec { Name = waves[i].DisplayName, Count = waves[i].Count, HitsPerBandit = waves[i].HitsPerBandit, TimePerBandit = waves[i].TimePerBandit };

            for (int i = 0; i < chapters.Length; i++)
                c.Chapters[i] = new ChapterSpec { Title = chapters[i].title, Intro = chapters[i].intro, RequiredVisits = chapters[i].requiredVisits };

            c.StartStation = Mathf.Max(0, Array.IndexOf(stations, startStation));
            c.FinalStation = Mathf.Max(0, Array.IndexOf(stations, finalStation));
            return c;
        }

        private static WagonSpec ToSpec(WagonDefinition d, int index) => new WagonSpec
        {
            Id = d.name, Name = d.DisplayName, Kind = d.Kind, Mass = d.Mass, Capacity = d.Capacity,
            Price = d.Price, Defense = d.Defense, Power = d.Power, MaxSpeed = d.MaxSpeed, DefinitionIndex = index,
        };

        private int[] Indices(CargoDefinition[] defs)
        {
            var result = new int[defs.Length];
            for (int i = 0; i < defs.Length; i++) result[i] = Array.IndexOf(cargo, defs[i]);
            return result;
        }

#if UNITY_EDITOR
        public void EditorSetup(GameContent content, CargoDefinition[] cargoDefs, WagonDefinition loco, WagonDefinition[] wagonDefs,
            StationDefinition[] stationDefs, BanditWaveDefinition[] waveDefs, PartDefinition[] partDefs, VisualTheme visualTheme, SoundBank soundBank)
        {
            cargo = cargoDefs; locomotive = loco; wagons = wagonDefs; stations = stationDefs; waves = waveDefs; theme = visualTheme; parts = partDefs; sounds = soundBank;
            lines = new RailLineEntry[content.Lines.Length];
            for (int i = 0; i < lines.Length; i++)
            {
                var l = content.Lines[i];
                lines[i] = new RailLineEntry { name = l.Name, a = stationDefs[l.A], b = stationDefs[l.B], startsBroken = l.StartsBroken };
            }
            chapters = new ChapterEntry[content.Chapters.Length];
            for (int i = 0; i < chapters.Length; i++)
                chapters[i] = new ChapterEntry { title = content.Chapters[i].Title, intro = content.Chapters[i].Intro, requiredVisits = content.Chapters[i].RequiredVisits };
            startStation = stationDefs[content.StartStation];
            finalStation = stationDefs[content.FinalStation];
            siblingName = content.SiblingName;
            canyonLayout = content.CanyonLayout;
            var r = content.Rules;
            startMoney = r.StartMoney; goalMoney = r.GoalMoney; wagonSpacing = r.WagonSpacing; trackTileCost = r.TrackTileCost;
            compassSeconds = r.CompassSeconds; passengerInterval = r.PassengerInterval; maxPlatform = r.MaxPlatform;
        }
#endif
    }
}
