using IronCaravan.Collections;
using IronCaravan.Simulation;
using UnityEngine;

namespace IronCaravan.Runtime
{
    /// <summary>"Black Devotion": wagon visuals plus pooled smoke puffs from the chimney.</summary>
    public sealed class LocomotiveView : WagonView
    {
        [SerializeField] private Transform chimney;
        [SerializeField] private GameObject smokePrefab;
        [SerializeField] private int maxPuffs = 48;

        private ObjectPool<Renderer> _pool;
        private Renderer[] _puffs;
        private float[] _age;
        private int _active;
        private float _emit;
        private float _lastDistance;

        // Extra coal: lumps fly from the tender side into the glowing cab while the chimney pours black smoke.
        private const int Lumps = 6;
        private readonly Transform[] _lumps = new Transform[Lumps];
        private Light _fire;
        private Transform _glow;
        private float _heat;
        private MaterialPropertyBlock _smokeColor;

        public bool Boosting { get; set; }

        protected override void Awake()
        {
            base.Awake();
            _puffs = new Renderer[maxPuffs];
            _age = new float[maxPuffs];
            BuildFire();
            if (smokePrefab == null) return;
            _pool = new ObjectPool<Renderer>(
                () => Instantiate(smokePrefab).GetComponent<Renderer>(),
                t => t.gameObject.SetActive(true),
                t => t.gameObject.SetActive(false),
                maxPuffs);
            _pool.Prewarm(maxPuffs / 2);
        }

        private void BuildFire()
        {
            _smokeColor = new MaterialPropertyBlock();
            var black = GetComponentInChildren<MeshRenderer>().sharedMaterial;
            var paint = new MaterialPropertyBlock();
            paint.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.06f));
            for (int i = 0; i < Lumps; i++)
            {
                _lumps[i] = Piece("Coal", PrimitiveType.Cube, Vector3.one * 0.24f, black, paint);
                _lumps[i].gameObject.SetActive(false);
            }
            paint.SetColor("_BaseColor", new Color(3f, 1.1f, 0.2f)); // brighter than white: reads as fire
            paint.SetFloat("_Metallic", 0f);
            _glow = Piece("Firebox", PrimitiveType.Cube, new Vector3(1.1f, 0.7f, 0.12f), black, paint);
            _glow.localPosition = new Vector3(0f, 1.35f, -1.5f);
            _glow.gameObject.SetActive(false);

            _fire = new GameObject("FireLight").AddComponent<Light>();
            _fire.transform.SetParent(transform, false);
            _fire.transform.localPosition = new Vector3(0f, 1.8f, -2.1f);
            _fire.type = LightType.Point;
            _fire.color = new Color(1f, 0.45f, 0.12f);
            _fire.range = 9f;
            _fire.intensity = 0f;
        }

        private Transform Piece(string name, PrimitiveType type, Vector3 size, Material material, MaterialPropertyBlock paint)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.SetPropertyBlock(paint);
            return go.transform;
        }

        private void AnimateFire(float dt)
        {
            _heat = Mathf.MoveTowards(_heat, Boosting ? 1f : 0f, dt * (Boosting ? 4f : 0.8f));
            _fire.intensity = _heat * (22f + 10f * Mathf.PerlinNoise(Time.time * 14f, 0f));
            _glow.gameObject.SetActive(_heat > 0.02f);
            for (int i = 0; i < Lumps; i++)
            {
                _lumps[i].gameObject.SetActive(Boosting);
                if (!Boosting) continue;
                float t = Mathf.Repeat(Time.time * 1.8f + (float)i / Lumps, 1f);
                float side = i % 2 == 0 ? -0.35f : 0.35f;
                _lumps[i].localPosition = new Vector3(side * (1f - t), Mathf.Lerp(1.1f, 1.4f, t) + Mathf.Sin(t * Mathf.PI) * 1.5f, Mathf.Lerp(-3.3f, -1.4f, t));
                _lumps[i].localRotation = Quaternion.Euler(t * 500f, i * 60f, t * 300f);
            }
        }

        public override void Sync(Wagon wagon, CargoSpec[] cargo, Color[] cargoColors)
        {
            base.Sync(wagon, cargo, cargoColors);
            float dt = Time.deltaTime;
            AnimateFire(dt);
            if (_pool == null || chimney == null) return;

            float speed = dt > 0f ? Mathf.Abs(wagon.Distance - _lastDistance) / dt : 0f;
            _lastDistance = wagon.Distance;

            _emit += dt * (1.5f + speed * 0.6f) * (1f + _heat * 1.2f);
            if (_emit >= 1f && _active < maxPuffs)
            {
                _emit = 0f;
                var p = _pool.Get();
                p.transform.position = chimney.position;
                p.transform.localScale = Vector3.one * 0.35f;
                float soot = 1f - _heat * 0.85f;
                _smokeColor.SetColor("_BaseColor", new Color(0.85f * soot, 0.83f * soot, 0.80f * soot, 0.4f + _heat * 0.35f));
                p.SetPropertyBlock(_smokeColor);
                _puffs[_active] = p;
                _age[_active] = 0f;
                _active++;
            }

            for (int i = _active - 1; i >= 0; i--)
            {
                _age[i] += dt;
                var p = _puffs[i];
                var puff = p.transform;
                puff.position += new Vector3(0.3f, 1.6f, 0.2f) * dt;
                puff.localScale = Vector3.one * (0.35f + _age[i] * 0.9f);
                if (_age[i] > 2.2f)
                {
                    _pool.Release(p);
                    _active--;
                    _puffs[i] = _puffs[_active];
                    _age[i] = _age[_active];
                }
            }
        }

#if UNITY_EDITOR
        public void EditorSetupLoco(Transform chimneyTransform, GameObject smoke) { chimney = chimneyTransform; smokePrefab = smoke; }
#endif
    }
}
