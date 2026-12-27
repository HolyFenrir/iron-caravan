namespace IronCaravan.Simulation
{
    /// <summary>
    /// The default vertical-slice content in pure C#. The editor setup turns this into ScriptableObject
    /// assets (Assets/_Project/Data); tests use it directly.
    /// </summary>
    public static class DemoContent
    {
        /// <summary>Station coordinates below are multiplied by this: raise it for longer journeys.</summary>
        public const float MapScale = 2.5f;

        public static GameContent Create()
        {
            var c = new GameContent();

            c.Cargo = new[]
            {
                Cargo("coal", "Kömür", 18, 2.0f, 1),
                Cargo("salt", "Tuz", 22, 1.5f, 1),
                Cargo("grain", "Tahıl", 16, 1.2f, 1),
                Cargo("cloth", "Kumaş", 40, 1.0f, 2),
                Cargo("tea", "Çay", 35, 0.6f, 2),
                Cargo("spice", "Baharat", 70, 0.5f, 3),
                Cargo("machine", "Makine Parçası", 95, 3.0f, 4),
                Cargo("silver", "Gümüş", 150, 1.8f, 5),
            };

            c.Locomotive = new WagonSpec
            {
                Id = "loco_black_devotion", Name = "Kara Sadakat", Kind = WagonKind.Locomotive,
                Mass = 40f, Power = 330f, MaxSpeed = 12f, DefinitionIndex = 0,
            };

            c.Wagons = new[]
            {
                new WagonSpec { Id = "wagon_passenger", Name = "Yolcu Vagonu", Kind = WagonKind.Passenger, Mass = 10f, Capacity = 10, Price = 350, DefinitionIndex = 1 },
                new WagonSpec { Id = "wagon_cargo", Name = "Yük Vagonu", Kind = WagonKind.Cargo, Mass = 8f, Capacity = 24, Price = 300, DefinitionIndex = 2 },
                new WagonSpec { Id = "wagon_armored", Name = "Zırhlı Vagon", Kind = WagonKind.Armored, Mass = 22f, Capacity = 0, Price = 550, Defense = 1, DefinitionIndex = 3 },
            };

            c.Parts = new[]
            {
                new PartSpec { Name = "Kazan", Kind = PartKind.Boiler, Price = 250, Bonus = 0.20f, MaxLevel = 3 },
                new PartSpec { Name = "Dişli", Kind = PartKind.Gear, Price = 300, Bonus = 0.10f, MaxLevel = 3 },
                new PartSpec { Name = "Ocak", Kind = PartKind.Firebox, Price = 200, Bonus = 0.25f, MaxLevel = 3 },
            };

            c.Stations = new[]
            {
                Station("demirhisar", "Demirhisar", "Ustaların şehri. Kara Sadakat'ın doğduğu atölye burada.", 0, 0, new[] { 0, 6 }, new[] { 2, 4 }, 0.10f, true),
                Station("tuzgolu", "Tuzgölü", "Beyaz çölün kıyısında tuz işçileri kasabası.", -70, 44, new[] { 1 }, new[] { 0, 3 }, 0.25f, false),
                Station("kervansaray", "Kervansaray", "Eski ipek yolunun durak yeri; kumaş ve baharat kokar.", 64, 52, new[] { 3, 5 }, new[] { 1, 6 }, 0.30f, true),
                Station("bozkir", "Bozkır Kavşağı", "Rüzgârın hiç durmadığı tahıl ambarları.", 6, 104, new[] { 2 }, new[] { 5, 1 }, 0.45f, false),
                Station("kizilkaya", "Kızılkaya", "Gümüş madenleri ve kızıl kayalıklar.", -96, -52, new[] { 7 }, new[] { 2, 4 }, 0.40f, false),
                Station("yesilvadi", "Yeşilvadi", "Çay bahçeleriyle bozkırın tek yeşil köşesi.", 78, -40, new[] { 4, 2 }, new[] { 0, 7 }, 0.20f, true),
                Station("kanyonagzi", "Kanyonağzı", "Büyük Deprem'in yardığı kanyonun eşiği.", -26, -92, new[] { 6 }, new[] { 7, 5 }, 0.35f, false),
                Station("altinova", "Altınova", "Kanyonun ötesindeki kayıp şehir. Telgraf son kez buradan çekildi.", 52, -130, new[] { 5, 7 }, new[] { 1, 3, 6 }, 0.30f, false),
            };

            c.Lines = new[]
            {
                Line("Tuz Hattı", 0, 1),
                Line("İpek Hattı", 0, 2),
                Line("Kuzey Rüzgârı", 1, 3),
                Line("Ambar Yolu", 2, 3),
                Line("Maden Hattı", 0, 4),
                Line("Beyaz Çöl Hattı", 1, 4),
                Line("Çay Hattı", 0, 5),
                Line("Doğu Kıvrımı", 2, 5),
                Line("Kızıl Geçit", 4, 6),
                Line("Güney Hattı", 0, 6),
                Line("Kanyon Geçidi", 6, 7, broken: true),
            };

            c.Waves = new[]
            {
                new BanditWaveSpec { Name = "Bozkır Akıncıları", Count = 3, HitsPerBandit = 2, TimePerBandit = 6f },
                new BanditWaveSpec { Name = "Kızıl Atlılar", Count = 4, HitsPerBandit = 3, TimePerBandit = 5.5f },
                new BanditWaveSpec { Name = "Kara Pençe Çetesi", Count = 5, HitsPerBandit = 3, TimePerBandit = 5f },
            };

            c.Chapters = new[]
            {
                new ChapterSpec { Title = "Bölüm I · Kara Sadakat", RequiredVisits = 1,
                    Intro = "Dedemin lokomotifi yeniden nefes alıyor. Şehirleri birbirine bağlamanın vakti geldi." },
                new ChapterSpec { Title = "Bölüm II · Tuz Fırtınaları", RequiredVisits = 3,
                    Intro = "Telgraf: 'Tuz fırtınaları hatları kapatıyor. Haritadaki rota önerisine güven.'" },
                new ChapterSpec { Title = "Bölüm III · Bozkır Eşkıyaları", RequiredVisits = 5,
                    Intro = "Telgraf: 'Eşkıyalar kuplörleri kesiyor. Zırhlı vagon al, Zaman Pusulası'nı unutma.'" },
                new ChapterSpec { Title = "Bölüm IV · Konsorsiyum", RequiredVisits = 6,
                    Intro = "Telgraf: 'Konsorsiyum fiyatlarla oynuyor. Tabloyu sırala, kârlı rotaları bul.'" },
                new ChapterSpec { Title = "Bölüm V · Kanyonun Ötesi", RequiredVisits = 7,
                    Intro = "Telgraf: 'Deniz'in son mesajı Altınova'dan geldi. Kanyon Geçidi'ni onar!'" },
            };

            c.StartStation = 0;
            c.FinalStation = 7;
            c.SiblingName = "Deniz";
            c.CanyonLayout = new[]
            {
                "..#...##....",
                "S.#.#....#..",
                "..#.#.##.#.E",
                "....#..#.#..",
                ".##...##...#",
                "....#.......",
            };
            return c;
        }

        private static CargoSpec Cargo(string id, string name, int price, float weight, int rarity)
            => new CargoSpec { Id = id, Name = name, BasePrice = price, Weight = weight, Rarity = rarity };

        private static StationSpec Station(string id, string name, string desc, float x, float y,
            int[] produces, int[] demands, float risk, bool workshop)
            => new StationSpec
            {
                Id = id, Name = name, Description = desc, X = x * MapScale, Y = y * MapScale,
                Produces = produces, Demands = demands, BanditRisk = risk, HasWorkshop = workshop,
            };

        private static RailLineSpec Line(string name, int a, int b, bool broken = false)
            => new RailLineSpec { Name = name, A = a, B = b, StartsBroken = broken };
    }
}
