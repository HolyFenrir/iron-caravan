using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace IronCaravan.Tests
{
    /// <summary>Reads the gameplay sources and fails on anything the team contract bans.</summary>
    public sealed class BannedApiTests
    {
        private const string Scripts = "Assets/_Project/Scripts/";
        private static readonly string[] Gameplay = { "Collections", "Simulation", "Runtime" };

        private static IEnumerable<(string file, string code)> Sources(params string[] folders)
        {
            foreach (var folder in folders)
            foreach (var file in Directory.GetFiles(Scripts + folder, "*.cs", SearchOption.AllDirectories))
            {
                string code = File.ReadAllText(file);
                code = Regex.Replace(code, @"//.*|/\*[\s\S]*?\*/", "");
                yield return (file, Regex.Replace(code, "\"(\\\\.|[^\"\\\\])*\"", "\"\""));
            }
        }

        private static void Expect(string pattern, string reason, params string[] folders)
        {
            var found = new StringBuilder();
            foreach (var (file, code) in Sources(folders))
            foreach (Match m in Regex.Matches(code, pattern)) found.AppendLine(file + ": " + m.Value.Trim());
            Assert.That(found.ToString(), Is.Empty, reason);
        }

        [Test]
        public void NoBuiltInCollections() =>
            Expect(@"\b(Stack|Queue|LinkedList|PriorityQueue|SortedList|SortedDictionary|SortedSet)\s*<", "use IronCaravan.Collections", Gameplay);

        [Test]
        public void NoBuiltInSorting() =>
            Expect(@"\bArray\s*\.\s*Sort\b|\.\s*(OrderBy|OrderByDescending|ThenBy)\b|using\s+System\.Linq|\b(?!Market\b)\w+\.Sort\s*\(", "use Sorts", Gameplay);

        [Test]
        public void CoreHasNoEngineReference() => Expect(@"\bUnity(Engine|Editor)\b", "the core is pure C#", "Collections", "Simulation");

        [Test]
        public void NoStringBasedEventsOrSceneSearches() =>
            Expect(@"\b(SendMessage|BroadcastMessage|FindAnyObjectByType|FindFirstObjectByType|FindObjectsByType|FindObjectOfType|GameObject\.Find)\b|\bRaycastAll\b", "use C# events and wired references", Gameplay);

        [Test]
        public void NoPublicSerializedFieldsOnComponents()
        {
            foreach (var (file, source) in Sources("Runtime"))
            {
                string code = Regex.Replace(source, @"struct \w+\s*\{[^}]*\}", ""); // serializable data rows are fine
                if (!Regex.IsMatch(code, @":\s*(MonoBehaviour|ScriptableObject|WagonView)\b")) continue;
                // Eight spaces: a direct member of the component, not of a nested struct.
                var m = Regex.Match(code, @"^ {8}public (?!const|static|readonly|override|event|sealed|class|struct|enum)[\w<>\[\],\. ]+ \w+( = [^;]+)?;", RegexOptions.Multiline);
                Assert.That(m.Success, Is.False, file + ": " + m.Value);
            }
        }

        [Test]
        public void NoSearchingOrCreatingInUpdateLoops()
        {
            foreach (var (file, code) in Sources("Runtime"))
            foreach (Match loop in Regex.Matches(code, @"void (Update|LateUpdate|FixedUpdate)\(\)\s*\{"))
            {
                int i = loop.Index + loop.Length, depth = 1;
                int start = i;
                while (depth > 0) { char c = code[i++]; if (c == '{') depth++; else if (c == '}') depth--; }
                var bad = Regex.Match(code.Substring(start, i - start), @"\bGetComponent|\bInstantiate\s*\(|\bDestroy\s*\(|new (List|Dictionary)\b|\.ToString\(");
                Assert.That(bad.Success, Is.False, file + " " + loop.Groups[1].Value + ": " + bad.Value);
            }
        }
    }
}
