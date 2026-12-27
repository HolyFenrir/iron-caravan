using IronCaravan.Collections;
using IronCaravan.Simulation;
using UnityEngine;

namespace IronCaravan.Runtime
{
    /// <summary>Waiting passengers stand on the platform in line order (VIPs in gold at the front). Pooled.</summary>
    public sealed class PlatformCrowdView : MonoBehaviour
    {
        [SerializeField] private int maxShown = 16;
        [SerializeField] private Color vipColor = new Color(1f, 0.78f, 0.2f);
        [SerializeField] private Color impatientColor = new Color(0.85f, 0.25f, 0.2f);

        private CaravanGame _game;
        private WorldView _world;
        private ObjectPool<Renderer> _pool;
        private Renderer[] _shown;
        private int _count;
        private MaterialPropertyBlock _mpb;
        private Color _baseColor = Color.white;

        public void Init(GameDirector director)
        {
            _game = director.Game;
            _world = director.World;
            _mpb = new MaterialPropertyBlock();
            _shown = new Renderer[maxShown];
            var prefab = director.Config.Theme.passengerPrefab;
            if (prefab == null) return;
            var mat = prefab.GetComponentInChildren<Renderer>().sharedMaterial;
            if (mat != null && mat.HasProperty("_BaseColor")) _baseColor = mat.GetColor("_BaseColor");
            _pool = new ObjectPool<Renderer>(
                () => Instantiate(prefab).GetComponentInChildren<Renderer>() /* unparented: Pose moves transform.root */,
                r => r.transform.root.gameObject.SetActive(true),
                r => r.transform.root.gameObject.SetActive(false),
                maxShown);
        }

        private void LateUpdate()
        {
            if (_game == null || _pool == null || _world == null) return;
            int want = 0;
            if (_game.Phase == GamePhase.Station)
                want = Mathf.Min(maxShown, _game.Current.Platform.VipCount + _game.Current.Platform.LineCount);

            while (_count < want) _shown[_count++] = _pool.Get();
            while (_count > want) _pool.Release(_shown[--_count]);
            if (_count == 0) return;

            var platform = _game.Current.Platform;
            int slot = 0;
            for (int v = 0; v < platform.VipCount && slot < _count; v++, slot++)
                Pose(slot, vipColor, false);
            for (int i = 0; i < platform.LineCount && slot < _count; i++, slot++)
            {
                var p = platform.LineAt(i);
                var color = Color.Lerp(impatientColor, _baseColor, p.MaxPatience > 0f ? p.Patience / p.MaxPatience : 1f);
                Pose(slot, color, p.Cancelled);
            }
        }

        private void Pose(int slot, Color color, bool leaving)
        {
            var r = _shown[slot];
            var root = r.transform.root;
            float bob = Mathf.Sin(Time.time * 3f + slot) * 0.03f;
            root.position = _world.WaitingSpot(_game.CurrentStation, slot) + Vector3.up * bob + (leaving ? Vector3.back * 2f : Vector3.zero);
            _mpb.SetColor("_BaseColor", color);
            r.SetPropertyBlock(_mpb);
        }
    }
}
