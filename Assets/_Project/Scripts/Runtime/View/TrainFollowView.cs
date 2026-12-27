using System.Collections.Generic;
using IronCaravan.Collections;
using IronCaravan.Simulation;
using UnityEngine;

namespace IronCaravan.Runtime
{
    /// <summary>
    /// Draws the train in LateUpdate: every wagon is placed by its distance along the track path
    /// (the simulation applies the "follow the one ahead" rule through the Prev link).
    /// Views come from stack-based object pools, one per wagon definition; no Instantiate churn.
    /// </summary>
    public sealed class TrainFollowView : MonoBehaviour
    {
        [SerializeField] private float bogieOffset = 1.1f;
        [SerializeField] private float railHeight = 0.3f;

        private GameDirector _director;
        private CaravanGame _game;
        private ObjectPool<WagonView>[] _pools;
        private readonly Dictionary<int, WagonView> _views = new Dictionary<int, WagonView>(32);
        private readonly DynamicArray<int> _stale = new DynamicArray<int>(16);
        private Color[] _cargoColors;
        private int _frame;

        public Transform LocomotiveTransform { get; private set; }

        public void Init(GameDirector director)
        {
            _director = director;
            _game = director.Game;
            var config = director.Config;

            int defs = config.Wagons.Length + 1;
            _pools = new ObjectPool<WagonView>[defs];
            for (int i = 0; i < defs; i++)
            {
                var prefab = config.WagonByIndex(i).Prefab;
                _pools[i] = new ObjectPool<WagonView>(
                    () => CreateView(prefab),
                    v => v.gameObject.SetActive(true),
                    v => v.gameObject.SetActive(false),
                    8);
            }

            _cargoColors = new Color[config.Cargo.Length];
            for (int i = 0; i < _cargoColors.Length; i++) _cargoColors[i] = config.Cargo[i].Color;
            LateUpdate();
        }

        private WagonView CreateView(GameObject prefab)
        {
            var go = Instantiate(prefab, transform);
            var view = go.GetComponent<WagonView>();
            if (view == null) view = go.AddComponent<WagonView>();
            return view;
        }

        private void LateUpdate()
        {
            if (_game == null) return;
            _frame++;

            Place(_game.Train.Chain, false);
            Place(_game.Detached, true);

            // Release views of wagons that were sold or lost.
            _stale.Clear();
            foreach (var pair in _views)
                if (pair.Value.LastSeenFrame != _frame) _stale.Add(pair.Key);
            for (int i = 0; i < _stale.Count; i++)
            {
                int id = _stale[i];
                var view = _views[id];
                _views.Remove(id);
                _pools[DefinitionIndexOf(view)].Release(view);
            }
        }

        private void Place(DoublyLinkedList<Wagon> chain, bool detached)
        {
            var path = _game.Path;
            for (var n = chain.Head; n != null; n = n.Next)
            {
                var wagon = n.Value;
                if (!_views.TryGetValue(wagon.Id, out var view))
                {
                    view = _pools[wagon.Spec.DefinitionIndex].Get();
                    view.WagonId = wagon.Id;
                    view.ResetForReuse(wagon.Distance);
                    _definitionOf[view] = wagon.Spec.DefinitionIndex;
                    _views.Add(wagon.Id, view);
                    if (wagon.Kind == WagonKind.Locomotive) LocomotiveTransform = view.transform;
                }
                view.LastSeenFrame = _frame;

                // Two bogies give a smooth heading through the corners at stations.
                path.Evaluate(wagon.Distance + bogieOffset, out float fx, out float fy, out _, out _);
                path.Evaluate(wagon.Distance - bogieOffset, out float bx, out float by, out _, out _);
                var front = new Vector3(fx, railHeight, fy);
                var back = new Vector3(bx, railHeight, by);
                var dir = front - back;
                var tr = view.transform;
                tr.position = (front + back) * 0.5f;
                if (dir.sqrMagnitude > 1e-6f) tr.rotation = Quaternion.LookRotation(dir, Vector3.up);

                if (view is LocomotiveView engine) engine.Boosting = _game.Boosting;
                view.Sync(wagon, _game.Cargo, _cargoColors);
                view.SetDetached(detached);
            }
        }

        private readonly Dictionary<WagonView, int> _definitionOf = new Dictionary<WagonView, int>(32);
        private int DefinitionIndexOf(WagonView view) => _definitionOf.TryGetValue(view, out int i) ? i : 1;

        public bool TryGetWagonPosition(int wagonId, out Vector3 position)
        {
            if (_views.TryGetValue(wagonId, out var v)) { position = v.transform.position; return true; }
            position = default;
            return false;
        }
    }
}
