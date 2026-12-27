using UnityEngine;

namespace IronCaravan.Runtime.Data
{
    [CreateAssetMenu(menuName = "Iron Caravan/Cargo", fileName = "Cargo_")]
    public sealed class CargoDefinition : ScriptableObject
    {
        [SerializeField] private string displayName;
        [SerializeField, Min(1)] private int basePrice = 20;
        [SerializeField, Min(0.1f)] private float weight = 1f;
        [SerializeField, Range(1, 5)] private int rarity = 1;
        [SerializeField] private Color color = Color.white;

        public string DisplayName => displayName;
        public int BasePrice => basePrice;
        public float Weight => weight;
        public int Rarity => rarity;
        public Color Color => color;

#if UNITY_EDITOR
        public void EditorSetup(string name, int price, float w, int r, Color c)
        { displayName = name; basePrice = price; weight = w; rarity = r; color = c; }
#endif
    }
}
