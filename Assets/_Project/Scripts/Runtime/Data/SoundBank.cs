using UnityEngine;

namespace IronCaravan.Runtime.Data
{
    [CreateAssetMenu(menuName = "Iron Caravan/Sound Bank", fileName = "SoundBank")]
    public sealed class SoundBank : ScriptableObject
    {
        [field: SerializeField] public AudioClip Engine { get; internal set; }
        [field: SerializeField] public AudioClip Wind { get; internal set; }
        [field: SerializeField] public AudioClip Whistle { get; internal set; }
        [field: SerializeField] public AudioClip Shot { get; internal set; }
        [field: SerializeField] public AudioClip Coal { get; internal set; }
        [field: SerializeField] public AudioClip Bell { get; internal set; }
    }
}
