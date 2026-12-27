using IronCaravan.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IronCaravan.Runtime
{
    /// <summary>Mouse aim: a left click fires from the locomotive at the pointer. A hit is sent to the simulation, a miss only shows the tracer.</summary>
    [DefaultExecutionOrder(150)] // after the camera and the riders have moved
    public sealed class GunView : MonoBehaviour
    {
        [SerializeField] private float cooldown = 0.18f;
        [SerializeField] private float tracerTime = 0.09f;

        private GameDirector _director;
        private Camera _camera;
        private LineRenderer _tracer;
        private float _ready;
        private float _tracerLeft;

        public void Init(GameDirector director)
        {
            _director = director;
            _camera = Camera.main;
            _tracer = new GameObject("Tracer").AddComponent<LineRenderer>();
            _tracer.sharedMaterial = director.Config.Theme.routeLine;
            _tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _tracer.positionCount = 2;
            _tracer.enabled = false;
        }

        private void LateUpdate()
        {
            if (_director == null || _camera == null) return;
            if (_tracerLeft > 0f)
            {
                _tracerLeft -= Time.deltaTime;
                _tracer.widthMultiplier = 0.22f * Mathf.Clamp01(_tracerLeft / tracerTime);
                if (_tracerLeft <= 0f) _tracer.enabled = false;
            }

            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || Time.time < _ready) return;
            if (_director.Game.Phase != GamePhase.Journey || !_director.Screens.IsEmpty || _director.Game.IsRewinding) return;
            Vector2 screen = mouse.position.ReadValue();
            if (_director.Hud.PointerOverUi(screen)) return;

            _ready = Time.time + cooldown;
            if (_director.Sound != null) _director.Sound.PlayShot();
            int slot = _director.Bandits != null ? _director.Bandits.SlotAt(_camera, screen) : -1;
            if (slot >= 0) _director.QueueHit(slot);

            // Aim at chest height above the ground.
            Ray ray = _camera.ScreenPointToRay(screen);
            Vector3 target = ray.GetPoint((ray.origin.y - 1.3f) / Mathf.Max(0.01f, -ray.direction.y));
            var loco = _director.Train.LocomotiveTransform;
            Vector3 muzzle = loco != null ? loco.position + Vector3.up * 2.2f : target;
            _tracer.SetPosition(0, muzzle);
            _tracer.SetPosition(1, target);
            _tracer.widthMultiplier = 0.22f;
            _tracer.enabled = true;
            _tracerLeft = tracerTime;
        }
    }
}
