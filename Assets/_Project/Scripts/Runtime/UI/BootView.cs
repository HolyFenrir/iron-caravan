using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace IronCaravan.Runtime
{
    /// <summary>The Boot scene: title, start and quit.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class BootView : MonoBehaviour
    {
        [SerializeField] private string worldScene = "World";

        private void Start()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.style.flexGrow = 1f;
            root.style.alignItems = Align.Center;
            root.style.justifyContent = Justify.Center;
            root.style.backgroundColor = new Color(0.14f, 0.09f, 0.07f);

            var title = new Label("DEMİR KERVAN");
            title.style.fontSize = 84f;
            title.style.color = new Color(1f, 0.80f, 0.35f);
            root.Add(title);
            var line = new Label("Bozkırın tek can damarı: demiryolu");
            line.style.fontSize = 24f;
            line.style.color = new Color(0.90f, 0.82f, 0.70f);
            line.style.marginBottom = 48f;
            root.Add(line);
            Add(root, "Yola çık", () => SceneManager.LoadScene(worldScene));
            Add(root, "Çıkış", Application.Quit);
        }

        private static void Add(VisualElement root, string text, System.Action action)
        {
            var b = new Button(action) { text = text };
            b.style.width = 280f;
            b.style.height = 54f;
            b.style.fontSize = 22f;
            b.style.marginTop = 8f;
            b.style.color = new Color(0.96f, 0.90f, 0.80f);
            b.style.backgroundColor = new Color(0.50f, 0.28f, 0.12f);
            root.Add(b);
        }
    }
}
