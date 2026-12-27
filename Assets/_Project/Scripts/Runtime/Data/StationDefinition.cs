using UnityEngine;

namespace IronCaravan.Runtime.Data
{
    [CreateAssetMenu(menuName = "Iron Caravan/Station", fileName = "Station_")]
    public sealed class StationDefinition : ScriptableObject
    {
        [SerializeField] private string displayName;
        [SerializeField, TextArea] private string description;
        [SerializeField] private Vector2 mapPosition;
        [SerializeField] private CargoDefinition[] produces = new CargoDefinition[0];
        [SerializeField] private CargoDefinition[] demands = new CargoDefinition[0];
        [SerializeField, Range(0f, 1f)] private float banditRisk = 0.2f;
        [SerializeField] private bool hasWorkshop;
        [SerializeField] private Color roofColor = new Color(0.65f, 0.32f, 0.12f);

        public string DisplayName => displayName;
        public string Description => description;
        public Vector2 MapPosition => mapPosition;
        public CargoDefinition[] Produces => produces;
        public CargoDefinition[] Demands => demands;
        public float BanditRisk => banditRisk;
        public bool HasWorkshop => hasWorkshop;
        public Color RoofColor => roofColor;

#if UNITY_EDITOR
        public void EditorSetup(string name, string desc, Vector2 pos, CargoDefinition[] prod, CargoDefinition[] dem, float risk, bool workshop, Color roof)
        {
            displayName = name; description = desc; mapPosition = pos; produces = prod; demands = dem;
            banditRisk = risk; hasWorkshop = workshop; roofColor = roof;
        }
#endif
    }
}
