using IronCaravan.Collections;
using IronCaravan.Simulation;
using UnityEngine;

namespace IronCaravan.Runtime
{
    /// <summary>
    /// Bandit riders weave on both sides of the train. The closest one moves in as its timer runs out.
    /// Views follow rider ids, so the rider you shoot is the one that falls. Pooled.
    /// </summary>
    public sealed class BanditView : MonoBehaviour
    {
        [SerializeField] private int maxRiders = 8;
        [SerializeField] private float farOffset = 9f;
        [SerializeField] private float nearOffset = 2.4f;
        [SerializeField] private float hitRadius = 1.5f;

        private const float FallTime = 0.7f;

        private struct Rider
        {
            public Transform View;
            public SphereCollider Target;
            public int Id, HitsLeft;
            public float Side, Offset, Along, Punch;
        }

        private struct Fallen
        {
            public Transform View;
            public SphereCollider Target;
            public Quaternion Start;
            public float Age;
        }

        private CaravanGame _game;
        private ObjectPool<SphereCollider> _pool;
        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private Rider[] _riders;
        private Fallen[] _fallen;
        private int _shown, _fallenCount;

        public void Init(GameDirector director)
        {
            _game = director.Game;
            maxRiders = Mathf.Max(maxRiders, 8);
            _riders = new Rider[maxRiders];
            _fallen = new Fallen[maxRiders * 2];
            var prefab = director.Config.Theme.banditPrefab;
            if (prefab == null) return;
            _pool = new ObjectPool<SphereCollider>(
                () => CreateRider(prefab),
                t => t.gameObject.SetActive(true),
                t => t.gameObject.SetActive(false),
                maxRiders);
            _pool.Prewarm(maxRiders);
        }

        /// <summary>The rider under a screen point (0 = closest to the train), or -1. Slots match the simulation.</summary>
        public int SlotAt(Camera cam, Vector2 screen)
        {
            if (_game == null || !_game.Attack.Active || _shown == 0) return -1;
            // At least 24 pixels wide on screen, however far the camera is zoomed out.
            float radius = Mathf.Max(hitRadius, 24f * 2f * cam.orthographicSize / cam.pixelHeight);
            for (int i = 0; i < _shown; i++) _riders[i].Target.radius = radius / _riders[i].View.localScale.x;
            Physics.SyncTransforms();

            Ray ray = cam.ScreenPointToRay(screen);
            int hits = Physics.RaycastNonAlloc(ray, _hits, cam.farClipPlane, Physics.AllLayers, QueryTriggerInteraction.Collide);
            float best = float.MaxValue;
            int slot = -1;
            for (int h = 0; h < hits; h++)
            for (int i = 0; i < _shown; i++)
            {
                if (_hits[h].collider != _riders[i].Target) continue;
                // Overlapping targets: the one whose centre is nearest to the pointer wins.
                float d = Vector3.Cross(ray.direction, _riders[i].Target.bounds.center - ray.origin).sqrMagnitude;
                if (d < best) { best = d; slot = i; }
            }
            return slot;
        }

        private SphereCollider CreateRider(GameObject prefab)
        {
            var rider = Instantiate(prefab, transform);
            var target = rider.AddComponent<SphereCollider>();
            target.isTrigger = true;
            target.center = Vector3.up * 1.2f;
            return target;
        }

        private void LateUpdate()
        {
            if (_game == null || _pool == null) return;
            float dt = Time.deltaTime;
            AnimateFallen(dt);

            var attack = _game.Attack;
            bool active = attack.Active && _game.Phase == GamePhase.Journey;
            int want = active ? Mathf.Min(maxRiders, attack.Remaining) : 0;

            // Remove riders that are gone; the ones behind them keep their own view.
            for (int i = 0; i < _shown;)
            {
                if (i < want && _riders[i].Id == attack.RiderId(i)) { i++; continue; }
                if (_game.Phase == GamePhase.Journey && _fallenCount < _fallen.Length && _riders[i].HitsLeft <= 1)
                    _fallen[_fallenCount++] = new Fallen { View = _riders[i].View, Target = _riders[i].Target, Start = _riders[i].View.rotation };
                else
                    _pool.Release(_riders[i].Target);
                for (int k = i; k < _shown - 1; k++) _riders[k] = _riders[k + 1];
                _shown--;
            }
            while (_shown < want)
            {
                int id = attack.RiderId(_shown);
                var target = _pool.Get();
                _riders[_shown] = new Rider
                {
                    View = target.transform, Target = target, Id = id, HitsLeft = attack.HitsLeft(_shown),
                    Side = id % 2 == 0 ? 1f : -1f, Offset = 20f, Along = -14f - _shown * 3f,
                };
                _shown++;
            }

            float progress = active && attack.TimePerBandit > 0f ? 1f - attack.Timer / attack.TimePerBandit : 0f;
            for (int i = 0; i < _shown; i++)
            {
                ref var r = ref _riders[i];
                int left = attack.HitsLeft(i);
                if (left != r.HitsLeft) { r.HitsLeft = left; r.Punch = 1f; }
                r.Punch = Mathf.MoveTowards(r.Punch, 0f, dt * 4f);

                float t = Time.time + r.Id * 1.7f;
                float wantOffset = i == 0 ? Mathf.Lerp(farOffset, nearOffset, progress) : farOffset + i * 0.8f;
                wantOffset += Mathf.Sin(t * 1.9f) * (i == 0 ? 0.7f : 1.5f);
                float wantAlong = (_game.Boosting ? -4f : 1.5f) - i * 2.4f + Mathf.Sin(t * 1.3f) * 2.2f;
                r.Offset = Mathf.MoveTowards(r.Offset, wantOffset, dt * 9f);
                r.Along = Mathf.MoveTowards(r.Along, wantAlong, dt * 9f);

                _game.Path.Evaluate(_game.Train.TailDistance + r.Along, out float x, out float y, out float dx, out float dy);
                var side = new Vector3(dy, 0f, -dx) * r.Side;
                float gallop = Mathf.Abs(Mathf.Sin(Time.time * 9f + r.Id)) * 0.25f;
                r.View.position = new Vector3(x, gallop, y) + side * r.Offset;
                r.View.rotation = Quaternion.LookRotation(new Vector3(dx, 0f, dy), Vector3.up);
                r.View.localScale = Vector3.one * (1.15f + r.Punch * 0.35f);
            }
        }

        private void AnimateFallen(float dt)
        {
            for (int i = _fallenCount - 1; i >= 0; i--)
            {
                ref var f = ref _fallen[i];
                f.Age += dt;
                f.View.rotation = f.Start * Quaternion.Euler(0f, 0f, 90f * Mathf.Clamp01(f.Age / 0.3f));
                if (f.Age < FallTime) continue;
                _pool.Release(f.Target);
                _fallen[i] = _fallen[--_fallenCount];
            }
        }
    }
}
