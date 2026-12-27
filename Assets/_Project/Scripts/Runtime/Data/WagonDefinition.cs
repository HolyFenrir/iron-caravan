using IronCaravan.Simulation;
using UnityEngine;

namespace IronCaravan.Runtime.Data
{
    [CreateAssetMenu(menuName = "Iron Caravan/Wagon", fileName = "Wagon_")]
    public sealed class WagonDefinition : ScriptableObject
    {
        [SerializeField] private string displayName;
        [SerializeField] private WagonKind kind;
        [SerializeField, Min(1)] private float mass = 12f;
        [SerializeField] private int capacity = 20;
        [SerializeField] private int price = 300;
        [SerializeField] private int defense;
        [Header("Locomotive only")]
        [SerializeField] private float power = 330f;
        [SerializeField] private float maxSpeed = 12f;
        [Header("View")]
        [SerializeField] private GameObject prefab;

        public string DisplayName => displayName;
        public WagonKind Kind => kind;
        public float Mass => mass;
        public int Capacity => capacity;
        public int Price => price;
        public int Defense => defense;
        public float Power => power;
        public float MaxSpeed => maxSpeed;
        public GameObject Prefab => prefab;

#if UNITY_EDITOR
        public void EditorSetup(WagonSpec s, GameObject viewPrefab)
        {
            displayName = s.Name; kind = s.Kind; mass = s.Mass; capacity = s.Capacity; price = s.Price;
            defense = s.Defense; power = s.Power; maxSpeed = s.MaxSpeed; prefab = viewPrefab;
        }
#endif
    }
}
