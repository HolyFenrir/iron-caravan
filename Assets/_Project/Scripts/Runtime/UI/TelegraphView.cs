using IronCaravan.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace IronCaravan.Runtime
{
    /// <summary>The telegraph strip. Subscribes in OnEnable and lets go in OnDisable, so no handler outlives the view.</summary>
    [DefaultExecutionOrder(-50)] // after GameDirector.Awake has created the game
    public sealed class TelegraphView : MonoBehaviour
    {
        [SerializeField] private GameDirector director;

        private TelegraphFeed _feed;
        private VisualElement _box;
        private Label _label;
        private string _message;
        private bool _visible;

        public string Message => _message;

        public void Bind(VisualElement box, Label label)
        {
            _box = box;
            _label = label;
            _label.text = _message ?? "";
            _visible = !string.IsNullOrEmpty(_message);
            _box.style.display = _visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void OnEnable()
        {
            _feed = director != null && director.Game != null ? director.Game.Telegraph : null;
            if (_feed != null) _feed.MessageShown += OnMessage;
        }

        private void OnDisable()
        {
            if (_feed != null) _feed.MessageShown -= OnMessage;
            _feed = null;
        }

        private void OnMessage(string message)
        {
            _message = message;
            if (_label != null) _label.text = message;
        }

        private void LateUpdate()
        {
            if (_feed == null || _box == null) return;
            bool on = _feed.Current != null;
            if (on == _visible) return;
            _visible = on;
            _box.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
