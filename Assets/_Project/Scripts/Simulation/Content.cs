namespace IronCaravan.Simulation
{
    public enum WagonKind { Locomotive = 0, Passenger = 1, Cargo = 2, Armored = 3 }

    /// <summary>Plain data that the simulation reads. Runtime builds these from ScriptableObjects.</summary>
    public sealed class CargoSpec
    {
        public string Id;
        public string Name;
        public int BasePrice;
        public float Weight;
        public int Rarity; // 1..5
    }

    public sealed class WagonSpec
    {
        public string Id;
        public string Name;
        public WagonKind Kind;
        public float Mass;
        public int Capacity;   // seats for passenger wagons, weight units for cargo wagons
        public int Price;
        public int Defense;    // armoured wagons fight bandits automatically
        public float Power;    // locomotive only
        public float MaxSpeed; // locomotive only
        public int DefinitionIndex; // index of the source definition, used by the view layer
    }

    public enum PartKind { Boiler = 0, Gear = 1, Firebox = 2 }

    /// <summary>A locomotive upgrade sold at the workshop. Every level adds <see cref="Bonus"/>.</summary>
    public sealed class PartSpec
    {
        public string Name;
        public PartKind Kind;
        public int Price;    // first level; level n costs n times as much
        public float Bonus;  // 0.15 = +15% per level
        public int MaxLevel;
    }

    public sealed class StationSpec
    {
        public string Id;
        public string Name;
        public string Description;
        public float X, Y;
        public int[] Produces = new int[0];
        public int[] Demands = new int[0];
        public float BanditRisk;
        public bool HasWorkshop;
    }

    public sealed class RailLineSpec
    {
        public string Name;
        public int A, B;
        public bool StartsBroken;
    }

    public sealed class BanditWaveSpec
    {
        public string Name;
        public int Count;
        public int HitsPerBandit;
        public float TimePerBandit;
    }

    public sealed class ChapterSpec
    {
        public string Title;
        public string Intro;
        public int RequiredVisits;
    }

    public sealed class GameRules
    {
        public int StartMoney = 900;
        public int GoalMoney = 5000;
        public float WagonSpacing = 3.1f;
        public int TrackTileCost = 30;
        public int FixedHz = 50;
        public float CompassSeconds = 10f;
        public float CompassRechargeRate = 0.35f;
        public float PassengerInterval = 5f;
        public int MaxPlatform = 12;
        public float StormIntervalMin = 40f, StormIntervalMax = 75f;
        public float StormDurationMin = 30f, StormDurationMax = 50f;
        public float ConsortiumIntervalMin = 60f, ConsortiumIntervalMax = 100f;
        public float BoostSeconds = 4f;
        public float BoostCooldown = 14f;
        public float BoostSpeedFactor = 1.65f;
        public float BoostPowerFactor = 2.4f;
        public float ReverseMaxSpeed = 4f;
        public float Friction = 1.2f;
        public float WagonResaleFactor = 0.6f;
    }

    public sealed class GameContent
    {
        public CargoSpec[] Cargo;
        public WagonSpec Locomotive;
        public WagonSpec[] Wagons;
        public PartSpec[] Parts;
        public StationSpec[] Stations;
        public RailLineSpec[] Lines;
        public BanditWaveSpec[] Waves;
        public ChapterSpec[] Chapters;
        public GameRules Rules = new GameRules();
        public int StartStation;
        public int FinalStation;
        public string[] CanyonLayout;
        public string SiblingName = "Deniz";
    }
}
