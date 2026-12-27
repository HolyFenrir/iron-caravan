using IronCaravan.Simulation;
using UnityEngine;

namespace IronCaravan.Runtime.Data
{
    [CreateAssetMenu(menuName = "Iron Caravan/Locomotive Part", fileName = "Part_")]
    public sealed class PartDefinition : ScriptableObject
    {
        [SerializeField] private string displayName;
        [SerializeField] private PartKind kind;
        [SerializeField, Min(1)] private int price = 200;
        [SerializeField, Range(0f, 1f)] private float bonus = 0.15f;
        [SerializeField, Min(1)] private int maxLevel = 3;

        public PartSpec ToSpec() => new PartSpec { Name = displayName, Kind = kind, Price = price, Bonus = bonus, MaxLevel = maxLevel };

#if UNITY_EDITOR
        public void EditorSetup(PartSpec s)
        { displayName = s.Name; kind = s.Kind; price = s.Price; bonus = s.Bonus; maxLevel = s.MaxLevel; }
#endif
    }
}
