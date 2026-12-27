using UnityEngine;

namespace IronCaravan.Runtime.Data
{
    [CreateAssetMenu(menuName = "Iron Caravan/Bandit Wave", fileName = "Wave_")]
    public sealed class BanditWaveDefinition : ScriptableObject
    {
        [SerializeField] private string displayName;
        [SerializeField, Min(1)] private int count = 2;
        [SerializeField, Min(1)] private int hitsPerBandit = 3;
        [SerializeField, Min(0.5f)] private float timePerBandit = 2.5f;

        public string DisplayName => displayName;
        public int Count => count;
        public int HitsPerBandit => hitsPerBandit;
        public float TimePerBandit => timePerBandit;

#if UNITY_EDITOR
        public void EditorSetup(string name, int c, int hits, float time)
        { displayName = name; count = c; hitsPerBandit = hits; timePerBandit = time; }
#endif
    }
}
