using IronCaravan.Simulation;
using UnityEngine;

namespace IronCaravan.Runtime
{
    /// <summary>Isometric orthographic camera that follows the locomotive in LateUpdate.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        [SerializeField] private Vector3 eulerAngles = new Vector3(35f, 45f, 0f);
        [SerializeField] private float minDistance = 45f;
        [SerializeField] private float followSize = 16f;
        [SerializeField] private float minSize = 8f;
        [SerializeField] private float maxSize = 55f;
        [SerializeField] private float smooth = 4f;

        private Camera _camera;
        private GameDirector _director;
        private TrainFollowView _train;
        private WorldView _world;
        private bool _overview;
        private float _size;
        private float _shake;
        private Vector3 _focus;
        private Vector3 _overviewCenter;
        private float _overviewSize = 100f;

        public bool Overview => _overview;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _camera.orthographic = true;
            _size = followSize;
            _camera.farClipPlane = 3000f; // the overview looks at the ground from far away
        }

        public void Init(GameDirector director)
        {
            _director = director;
            _train = director.Train;
            _world = director.World;

            var net = director.Game.Network;
            Vector3 min = new Vector3(float.MaxValue, 0f, float.MaxValue), max = -min;
            for (int i = 0; i < net.StationCount; i++)
            {
                min = Vector3.Min(min, new Vector3(net.X[i], 0f, net.Y[i]));
                max = Vector3.Max(max, new Vector3(net.X[i], 0f, net.Y[i]));
            }
            _overviewCenter = (min + max) * 0.5f;
            _focus = _train != null && _train.LocomotiveTransform != null ? _train.LocomotiveTransform.position : _overviewCenter;
            transform.rotation = Quaternion.Euler(eulerAngles);

            // Fit every station into the part of the screen that the left panel leaves free.
            float halfHeight = 0f, halfWidth = 0f;
            for (int i = 0; i < net.StationCount; i++)
            {
                Vector3 d = new Vector3(net.X[i], 0f, net.Y[i]) - _overviewCenter;
                halfHeight = Mathf.Max(halfHeight, Mathf.Abs(Vector3.Dot(d, transform.up)));
                halfWidth = Mathf.Max(halfWidth, Mathf.Abs(Vector3.Dot(d, transform.right)));
            }
            _overviewSize = Mathf.Max(halfHeight * 1.2f, halfWidth * 1.15f / Mathf.Max(0.5f, _camera.aspect - 0.35f));
        }

        public void ToggleOverview() => _overview = !_overview;
        public void SetOverview(bool on) => _overview = on;
        public void Shake(float amount) => _shake = Mathf.Max(_shake, amount);

        private void LateUpdate()
        {
            if (_director == null || _director.Game == null) return;

            float zoom = _director.Input != null ? _director.Input.Zoom : 0f;
            if (!_overview && Mathf.Abs(zoom) > 0.01f && !MouseOverUi())
                followSize = Mathf.Clamp(followSize - Mathf.Sign(zoom) * 1.5f, minSize, maxSize);

            Vector3 target = _overview ? _overviewCenter
                : (_train != null && _train.LocomotiveTransform != null ? _train.LocomotiveTransform.position : _focus);
            if (!_overview && _director.Game.Phase == GamePhase.Station && _world != null)
                target = Vector3.Lerp(target, _world.StationPosition(_director.Game.CurrentStation), 0.5f);

            float k = 1f - Mathf.Exp(-smooth * Time.unscaledDeltaTime);
            _focus = Vector3.Lerp(_focus, target, k);
            _size = Mathf.Lerp(_size, _overview ? _overviewSize : followSize, k);
            _camera.orthographicSize = _size;

            Vector3 shake = Vector3.zero;
            if (_shake > 0f)
            {
                shake = Random.insideUnitSphere * _shake;
                _shake = Mathf.MoveTowards(_shake, 0f, Time.unscaledDeltaTime * 1.5f);
            }

            transform.rotation = Quaternion.Euler(eulerAngles);
            float distance = Mathf.Max(minDistance, _size * 2f + 15f); // stay above the ground at any zoom
            // Shift the focus a little to the right so the left HUD panel does not cover the train.
            Vector3 screenShift = transform.right * (-_size * 0.35f);
            transform.position = _focus + screenShift - transform.forward * distance + shake;
        }

        private static bool MouseOverUi()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) return false;
            return mouse.position.ReadValue().x < 500f; // the left HUD panel scrolls its own lists
        }
    }
}
