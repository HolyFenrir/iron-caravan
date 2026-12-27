using UnityEngine;
using UnityEngine.InputSystem;

namespace IronCaravan.Runtime
{
    /// <summary>
    /// Reads the keyboard through the Input System. Aiming and shooting live in GunView.
    /// </summary>
    public sealed class InputReader : MonoBehaviour
    {
        [SerializeField] private float leverSpeed = 1.4f;

        public float Lever { get; private set; }
        public bool RewindHeld { get; private set; }
        public bool BoostHeld { get; private set; }

        // One-frame hotkeys (valid during the Update in which they were pressed).
        public bool BackPressed { get; private set; }
        public bool UndoPressed { get; private set; }
        public bool RedoPressed { get; private set; }
        public bool MapPressed { get; private set; }
        public bool LedgerPressed { get; private set; }
        public bool HelpPressed { get; private set; }
        public bool BoardPressed { get; private set; }
        public bool DepartPressed { get; private set; }
        public int TabPressed { get; private set; } // 0 = none, 1..4
        public float Zoom { get; private set; }

        public void ResetLever() => Lever = 0f;
        public void SetLever(float value) => Lever = Mathf.Clamp(value, -1f, 1f);

        private bool _boost;

        /// <summary>Kept until a FixedUpdate asks, so no press is lost between physics steps.</summary>
        public bool ConsumeBoost()
        {
            bool b = _boost;
            _boost = false;
            return b;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            BackPressed = UndoPressed = RedoPressed = MapPressed = LedgerPressed = HelpPressed = BoardPressed = DepartPressed = false;
            TabPressed = 0;
            Zoom = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            if (kb == null) return;

            float dt = Time.unscaledDeltaTime;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) Lever = Mathf.Min(1f, Lever + leverSpeed * dt);
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) Lever = Mathf.Max(-1f, Lever - leverSpeed * dt);
            if (kb.xKey.wasPressedThisFrame) Lever = 0f;

            if (kb.spaceKey.wasPressedThisFrame || kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame) _boost = true;
            RewindHeld = kb.rKey.isPressed;
            BoostHeld = kb.leftShiftKey.isPressed;

            bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
            UndoPressed = ctrl && kb.zKey.wasPressedThisFrame;
            RedoPressed = ctrl && kb.yKey.wasPressedThisFrame;
            BackPressed = kb.escapeKey.wasPressedThisFrame;
            MapPressed = kb.mKey.wasPressedThisFrame;
            LedgerPressed = kb.lKey.wasPressedThisFrame;
            HelpPressed = kb.f1Key.wasPressedThisFrame;
            BoardPressed = kb.bKey.wasPressedThisFrame;
            DepartPressed = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
            if (kb.digit1Key.wasPressedThisFrame) TabPressed = 1;
            else if (kb.digit2Key.wasPressedThisFrame) TabPressed = 2;
            else if (kb.digit3Key.wasPressedThisFrame) TabPressed = 3;
            else if (kb.digit4Key.wasPressedThisFrame) TabPressed = 4;
        }
    }
}
