using IronCaravan.Runtime.Data;
using IronCaravan.Simulation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronCaravan.Runtime
{
    /// <summary>
    /// The composition root. Owns the pure C# <see cref="CaravanGame"/> and wires the thin view components.
    /// Lifecycle: Awake builds references, FixedUpdate ticks the simulation at 50 Hz (Time Compass records here),
    /// LateUpdate views (train, camera) draw the result.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameDirector : MonoBehaviour
    {
        [SerializeField] private GameConfig config;
        [SerializeField] private InputReader input;
        [SerializeField] private WorldView world;
        [SerializeField] private TrainFollowView train;
        [SerializeField] private CameraRig cameraRig;
        [SerializeField] private HudView hud;
        [SerializeField] private BanditView bandits;
        [SerializeField] private TelegraphView telegraph;
        [SerializeField] private AudioView sound;

        private const string StationSceneName = "Station";

        private int _targetHit;

        public CaravanGame Game { get; private set; }
        public GameConfig Config => config;
        public InputReader Input => input;
        public TrainFollowView Train => train;
        public BanditView Bandits => bandits;
        public HudView Hud => hud;
        public WorldView World => world;
        public CameraRig Rig => cameraRig;
        public TelegraphView Telegraph => telegraph;
        public AudioView Sound => sound;
        public StationScene Station { get; private set; }

        /// <summary>An aimed shot hit this bandit (0 = closest). The next FixedUpdate applies it.</summary>
        public void QueueHit(int slot) => _targetHit = slot + 1;
        public UIScreenStack Screens { get; } = new UIScreenStack();
        public bool Paused => !Screens.IsEmpty && (Screens.Top == ScreenId.Pause || Screens.Top == ScreenId.Help);

        private void Awake()
        {
            if (config == null)
            {
                Debug.LogError("GameDirector: GameConfig is missing. Run 'Iron Caravan/Build Vertical Slice' from the menu.");
                enabled = false;
                return;
            }
            if (input == null) input = GetComponent<InputReader>();

            Application.targetFrameRate = 120;
            Game = new CaravanGame(config.BuildContent(), config.Seed);
        }

        private void OnEnable()
        {
            if (Game != null) Game.Notice += OnNotice;
        }

        private void OnDisable()
        {
            if (Game != null) Game.Notice -= OnNotice;
        }

        private void Start()
        {
            if (Game == null) return;
            world.Build(this);
            train.Init(this);
            cameraRig.Init(this);
            hud.Init(this);
            if (bandits != null) bandits.Init(this);
            if (sound != null) sound.Init(this);
            LoadStationScene();
            gameObject.AddComponent<GunView>().Init(this);
        }

        /// <summary>The platform (waiting line, lamp) lives in its own scene, loaded next to the world.</summary>
        private void LoadStationScene()
        {
            if (!Application.CanStreamedLevelBeLoaded(StationSceneName))
            {
                Debug.LogError("GameDirector: scene '" + StationSceneName + "' is not in the build settings.");
                return;
            }
            var load = SceneManager.LoadSceneAsync(StationSceneName, LoadSceneMode.Additive);
            load.completed += _ =>
            {
                if (this == null) return; // the world was closed while loading
                foreach (var root in SceneManager.GetSceneByName(StationSceneName).GetRootGameObjects())
                {
                    if (!root.TryGetComponent(out StationScene station)) continue;
                    Station = station;
                    station.Init(this);
                }
            };
        }

        private void FixedUpdate()
        {
            bool boost = input.ConsumeBoost();
            if (Game == null || Paused) return;
            var cmd = new JourneyInput
            {
                Throttle = input.Lever,
                TargetHit = _targetHit,
                Rewind = input.RewindHeld,
                Boost = boost,
            };
            _targetHit = 0;
            Game.FixedTick(Time.fixedDeltaTime, cmd);
        }

        private void Update()
        {
            if (Game == null) return;

            if (input.BackPressed)
            {
                if (!Screens.Back()) Screens.Push(ScreenId.Pause);
            }
            if (input.HelpPressed) Screens.Push(ScreenId.Help);
            if (input.LedgerPressed)
            {
                if (Screens.Contains(ScreenId.Ledger)) Screens.Back();
                else OpenLedger();
            }
            if (input.MapPressed) cameraRig.ToggleOverview();

            if (Game.Phase == GamePhase.Station && Screens.IsEmpty)
            {
                if (input.BoardPressed) Game.BoardPassengers();
                if (input.DepartPressed) Depart();
            }

            if (input.UndoPressed || input.RedoPressed)
            {
                CommandHistory history = !Screens.IsEmpty && Screens.Top == ScreenId.TrackEditor
                    ? (CommandHistory)Game.TrackHistory
                    : Game.Workshop;
                if (input.UndoPressed) history.Undo(); else history.Redo();
                Game.RefreshStationViews();
            }
        }

        public void Depart()
        {
            if (Game.Depart())
            {
                input.ResetLever();
                cameraRig.SetOverview(false);
            }
        }

        public void OpenLedger()
        {
            Game.Leaderboard.UpdatePlayer(Game.Score); // hybrid quick sort over 10,000 rows
            Screens.Push(ScreenId.Ledger);
        }

        public void Restart()
        {
            SceneManager.LoadScene(gameObject.scene.buildIndex >= 0 ? gameObject.scene.buildIndex : 0);
        }

        private void OnNotice(string kind)
        {
            switch (kind)
            {
                case "arrive":
                    input.ResetLever();
                    break;
                case "cut":
                case "attack":
                    cameraRig.Shake(kind == "cut" ? 0.6f : 0.25f);
                    break;
                case "boost":
                    cameraRig.Shake(0.3f);
                    break;
                case "canyon":
                    world.RefreshRails();
                    break;
            }
        }
    }
}
