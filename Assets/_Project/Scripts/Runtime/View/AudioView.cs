using IronCaravan.Runtime.Data;
using IronCaravan.Simulation;
using UnityEngine;

namespace IronCaravan.Runtime
{
    /// <summary>Two loops (engine, storm) follow the simulation; short sounds answer its notices.</summary>
    public sealed class AudioView : MonoBehaviour
    {
        [SerializeField] private GameDirector director;
        [SerializeField, Range(0f, 1f)] private float engineVolume = 0.45f;

        private CaravanGame _game;
        private SoundBank _bank;
        private AudioSource _engine, _wind, _effects;

        public void Init(GameDirector owner)
        {
            _bank = owner.Config.Sounds;
            if (_bank == null) return;
            _engine = Loop(_bank.Engine);
            _wind = Loop(_bank.Wind);
            _effects = gameObject.AddComponent<AudioSource>();
            _effects.playOnAwake = false;
        }

        private AudioSource Loop(AudioClip clip)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.volume = 0f;
            s.Play();
            return s;
        }

        private void OnEnable()
        {
            _game = director != null ? director.Game : null;
            if (_game != null) _game.Notice += OnNotice;
        }

        private void OnDisable()
        {
            if (_game != null) _game.Notice -= OnNotice;
        }

        public void PlayShot() => Play(_bank != null ? _bank.Shot : null, 0.5f);

        private void Play(AudioClip clip, float volume)
        {
            if (_effects != null && clip != null) _effects.PlayOneShot(clip, volume);
        }

        private void OnNotice(string kind)
        {
            if (_bank == null) return;
            switch (kind)
            {
                case "depart": Play(_bank.Whistle, 0.6f); break;
                case "attack": Play(_bank.Whistle, 0.35f); break;
                case "arrive": Play(_bank.Bell, 0.6f); break;
                case "recouple": case "cut": Play(_bank.Bell, 0.35f); break;
                case "boost": Play(_bank.Coal, 0.8f); break;
            }
        }

        private void Update()
        {
            if (_game == null || _engine == null) return;
            bool journey = _game.Phase == GamePhase.Journey && !director.Paused;
            float speed = Mathf.Abs(_game.Speed);
            float k = Time.unscaledDeltaTime * 3f;
            _engine.volume = Mathf.Lerp(_engine.volume, journey && speed > 0.2f ? engineVolume : 0f, k);
            _engine.pitch = Mathf.Lerp(0.45f, 1.9f, speed / 20f);
            int edge = journey ? _game.Path.EdgeAt(Mathf.Max(0f, _game.LocoDistance)) : -1;
            _wind.volume = Mathf.Lerp(_wind.volume, edge >= 0 && _game.Weather.IsStormy(edge) ? 0.5f : 0.06f, k * 0.5f);
        }
    }
}
