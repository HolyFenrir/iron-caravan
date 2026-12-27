using UnityEngine;

namespace IronCaravan.Runtime
{
    public sealed class StationView : MonoBehaviour
    {
        [SerializeField] private Renderer roof;
        [SerializeField] private GameObject workshop;

        public void Setup(Color roofColor, bool hasWorkshop)
        {
            if (roof != null)
            {
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_BaseColor", roofColor);
                roof.SetPropertyBlock(mpb);
            }
            if (workshop != null) workshop.SetActive(hasWorkshop);
        }

#if UNITY_EDITOR
        public void EditorSetup(Renderer roofRenderer, GameObject workshopObject) { roof = roofRenderer; workshop = workshopObject; }
#endif
    }
}
