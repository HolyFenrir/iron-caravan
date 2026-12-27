using IronCaravan.Simulation;
using UnityEngine;

namespace IronCaravan.Runtime
{
    /// <summary>Root of the additive Station scene: the waiting line and a warm lamp at the platform the train stands at.</summary>
    public sealed class StationScene : MonoBehaviour
    {
        [SerializeField] private PlatformCrowdView crowd;
        [SerializeField] private Light lamp;

        private GameDirector _director;

        public PlatformCrowdView Crowd => crowd;

        public void Init(GameDirector director)
        {
            _director = director;
            crowd.Init(director);
        }

        private void LateUpdate()
        {
            if (_director == null) return;
            bool on = _director.Game.Phase != GamePhase.Journey;
            if (lamp.enabled != on) lamp.enabled = on;
            if (on) lamp.transform.position = _director.World.WaitingSpot(_director.Game.CurrentStation, 7) + Vector3.up * 3.2f;
        }
    }
}
