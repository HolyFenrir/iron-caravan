using IronCaravan.Simulation;
using UnityEngine;

namespace IronCaravan.Runtime
{
    /// <summary>Visual of one wagon (or the locomotive). References are wired in the prefab; nothing is searched at runtime.</summary>
    public class WagonView : MonoBehaviour
    {
        [SerializeField] private Transform[] wheels;
        [SerializeField] private Transform cargoLoad;
        [SerializeField] private Renderer cargoRenderer;
        [SerializeField] private GameObject[] passengerHeads;
        [SerializeField] private Renderer body;
        [SerializeField] private float wheelRadius = 0.35f;

        private MaterialPropertyBlock _mpb;
        private float _lastDistance;
        private int _lastCargo = -2;
        private bool _detached;
        private Color _baseColor;

        public int WagonId { get; set; }
        public int LastSeenFrame { get; set; }

        protected virtual void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (body != null && body.sharedMaterial != null && body.sharedMaterial.HasProperty("_BaseColor"))
                _baseColor = body.sharedMaterial.GetColor("_BaseColor");
        }

        public void ResetForReuse(float distance)
        {
            _lastDistance = distance;
            _lastCargo = -2;
            SetDetached(false);
        }

        public virtual void Sync(Wagon wagon, CargoSpec[] cargo, Color[] cargoColors)
        {
            // Wheels spin with the distance travelled since the last frame.
            float delta = wagon.Distance - _lastDistance;
            _lastDistance = wagon.Distance;
            if (wheels != null && Mathf.Abs(delta) > 1e-4f)
            {
                float degrees = delta / (2f * Mathf.PI * wheelRadius) * 360f;
                for (int i = 0; i < wheels.Length; i++) wheels[i].Rotate(degrees, 0f, 0f, Space.Self);
            }

            if (cargoLoad != null)
            {
                float fill = wagon.Spec.Capacity > 0 ? Mathf.Clamp01(wagon.CargoWeight(cargo) / wagon.Spec.Capacity) : 0f;
                cargoLoad.gameObject.SetActive(fill > 0.001f);
                if (fill > 0.001f)
                {
                    var s = cargoLoad.localScale;
                    cargoLoad.localScale = new Vector3(s.x, Mathf.Lerp(0.1f, 0.9f, fill), s.z);
                }
                if (cargoRenderer != null && wagon.CargoIndex != _lastCargo)
                {
                    _lastCargo = wagon.CargoIndex;
                    _mpb.Clear();
                    _mpb.SetColor("_BaseColor", wagon.CargoIndex >= 0 && wagon.CargoIndex < cargoColors.Length ? cargoColors[wagon.CargoIndex] : Color.gray);
                    cargoRenderer.SetPropertyBlock(_mpb);
                }
            }

            if (passengerHeads != null && wagon.Passengers != null)
            {
                int seated = wagon.Passengers.Count;
                int per = Mathf.Max(1, Mathf.CeilToInt((float)wagon.Spec.Capacity / Mathf.Max(1, passengerHeads.Length)));
                for (int i = 0; i < passengerHeads.Length; i++) passengerHeads[i].SetActive(i * per < seated);
            }
        }

        public void SetDetached(bool detached)
        {
            if (body == null || detached == _detached) return;
            _detached = detached;
            _mpb.Clear();
            if (detached) _mpb.SetColor("_BaseColor", Color.Lerp(_baseColor, new Color(0.8f, 0.15f, 0.1f), 0.55f));
            body.SetPropertyBlock(_mpb);
        }

#if UNITY_EDITOR
        public void EditorSetup(Transform[] wheelTransforms, Transform load, Renderer loadRenderer, GameObject[] heads, Renderer bodyRenderer)
        {
            wheels = wheelTransforms; cargoLoad = load; cargoRenderer = loadRenderer; passengerHeads = heads; body = bodyRenderer;
        }
#endif
    }
}
