# Iron Caravan

Unity 6 LTS, URP, C#. `Assets/_Project/Scenes/Boot.unity` sahnesinden başlar.

| Assembly | İçerik | Bağımlılık |
|---|---|---|
| Game.Collections | Liste, kuyruk, yığın, heap, halka tampon, sıralamalar | yok (saf C#) |
| Game.Simulation | Oyun kuralları | Collections (saf C#) |
| Game.Runtime | MonoBehaviour, girdi, görünüm | Simulation, Collections |
| Game.Editor | Sahne ve varlık kurucu | hepsi |

- **Iron Caravan > Build Vertical Slice** veri dosyalarını, prefab'ları ve sahneleri kurar.
- **Window > General > Test Runner** testleri çalıştırır.

## Kurallar
- `main` dalına doğrudan push yok. Dallar: `feature/wagon-chain`, `fix/queue-wrap`.
- Oyun kodunda hazır Stack, Queue, LinkedList, PriorityQueue, List.Sort ve OrderBy yasak.
- Klondan sonra bir kez: `git lfs install`
- Akıllı birleştirme için bir kez (yolu kendi Unity sürümüne göre düzelt):

```
git config merge.unityyamlmerge.driver "'C:/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Data/Tools/UnityYAMLMerge.exe' merge -p %O %B %A %A"
```
