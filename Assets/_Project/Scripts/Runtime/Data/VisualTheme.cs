using UnityEngine;

namespace IronCaravan.Runtime.Data
{
    /// <summary>Materials and prefabs used by the view layer, so no shader lookup happens at runtime.</summary>
    [CreateAssetMenu(menuName = "Iron Caravan/Visual Theme", fileName = "VisualTheme")]
    public sealed class VisualTheme : ScriptableObject
    {
        [field: Header("World")]
        [field: SerializeField] public Material ground { get; internal set; }
        [field: SerializeField] public Material gravel { get; internal set; }
        [field: SerializeField] public Material rail { get; internal set; }
        [field: SerializeField] public Material sleeper { get; internal set; }
        [field: SerializeField] public Material railStorm { get; internal set; }
        [field: SerializeField] public Material railBroken { get; internal set; }
        [field: SerializeField] public Material routeLine { get; internal set; }
        [field: SerializeField] public Material rock { get; internal set; }
        [field: SerializeField] public Material stormCloud { get; internal set; }

        [field: Header("Environment")]
        [field: SerializeField] public Material foliage { get; internal set; }
        [field: SerializeField] public Material pine { get; internal set; }
        [field: SerializeField] public Material dryGrass { get; internal set; }
        [field: SerializeField] public Material wheat { get; internal set; }
        [field: SerializeField] public Material field { get; internal set; }
        [field: SerializeField] public Material salt { get; internal set; }
        [field: SerializeField] public Material water { get; internal set; }
        [field: SerializeField] public Material redRock { get; internal set; }
        [field: SerializeField] public Material sandDark { get; internal set; }

        [field: Header("Stations")]
        [field: SerializeField] public GameObject stationPrefab { get; internal set; }
        [field: SerializeField] public Material stationWall { get; internal set; }
        [field: SerializeField] public Material platform { get; internal set; }

        [field: Header("Actors")]
        [field: SerializeField] public GameObject banditPrefab { get; internal set; }
        [field: SerializeField] public GameObject passengerPrefab { get; internal set; }
        [field: SerializeField] public GameObject smokePuffPrefab { get; internal set; }
        [field: SerializeField] public Material cargoCrate { get; internal set; }
        [field: SerializeField] public Material detachedTint { get; internal set; }
    }
}
