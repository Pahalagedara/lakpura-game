using System.Collections.Generic;
namespace Lakpura.Sim
{
    public enum ResKind { Food, Wood, Gold }
    // Saves and missions store these, so only ever add to the end
    public enum UnitType { Villager, Spearman, Archer, Elephant, Swordsman, Horseman, YakkhaWarrior, Vijaya, Kuveni, Pandukabhaya, Deer, Boar, Leopard, Crocodile, WildElephant, Tissa, Monk, SaplingBearers, Dutugemunu, Elara, Kandula, DutugemunuMounted, ElaraMounted,
        Kavantissa, Gemunu, Nandhimitta, Suranimila, Mahasona, Gothaimbara, Theraputtabhaya, Bharana, Velusumana, Khanjadeva, Phussadeva, Labhiyavasabha, Valagamba, Tanasiva, Dathika, Anula, Elder, Ghost, Yakadura } // saved, so only ever add to the end
    public enum BuildingType { Palace, House, Storehouse, Farm, Reservoir, Barracks, ElephantStable, Watchtower, YakkhaHut, Ship, SignalFire, Wall, Hospital, Dagoba, Rock, Gate, Bell, Cave,
        Sapling, GemPit, Road, Lawn, StatueKing, StatueLion, StatueElephant, Moonstone, GuardStone, Pond, Wedagedara, YakaduraHouse } // saved, so only ever add to the end
    public enum Difficulty { Easy, Normal, Hard }

    public struct Cost
    {
        public int Food, Wood, Gold;
        public Cost(int food, int wood, int gold) { Food = food; Wood = wood; Gold = gold; }

        public override string ToString()
        {
            string s = "";
            if (Food > 0) s += Food + "F ";
            if (Wood > 0) s += Wood + "W ";
            if (Gold > 0) s += Gold + "G ";
            return s.TrimEnd();
        }

        public string ToWords()
        {
            string s = "";
            if (Food > 0) s += ", " + Food + " food";
            if (Wood > 0) s += ", " + Wood + " wood";
            if (Gold > 0) s += ", " + Gold + " gold";
            return s.Length == 0 ? "nothing" : s.Substring(2);
        }
    }

    public class UnitDef
    {
        public string Name, Plural;
        public Cost Cost;
        public float TrainTime, Hp, Speed, Damage, Range, Cooldown, Radius;
        public BuildingType TrainedAt;
        public int Age;
        public bool Hero;
        public bool Big;      // an elephant
        public bool Peaceful; // fights nobody, and nobody harms them
        public float Height;  // where the health bar goes. 0: the usual for its kind
        public float Tall { get { return Height > 0 ? Height : Big ? 2.2f : 1.2f; } }
        public int Limit;     // how many an owner can have. 0: no limit
        public string Hint; // one line for the selection panel
        public string Ability, AbilityHelp;
        public float AbilityCooldown;
        public bool Animal;
        public bool Timid;    // runs from danger instead of fighting back
        public float Meat;    // food to be had from it
        public float Temper;  // goes for people who come this close. 0: only when hurt
        public bool Stalker;  // only goes for people who are alone
        public bool Warns;    // gives people time to leave first
        public bool GivesUp;  // leaves when badly hurt
        public bool Unkillable; // can only be driven off
        public float Roam = Defs.AnimalRoam, Leash = Defs.AnimalLeash;
        public bool Ranged { get { return Range > 2f; } }
    }

    public class BuildingDef
    {
        public string Name, Help;
        public Cost Cost;
        public int Size, Age, Pop;
        public int Deep; // tiles from front to back, if it isn't square
        /// <summary>Tiles along x.</summary>
        public int Width(bool turned) { return turned && Deep > 0 ? Deep : Size; }
        /// <summary>Tiles along z.</summary>
        public int Depth(bool turned) { return !turned && Deep > 0 ? Deep : Size; }
        public float BuildTime, Hp;
        public float Damage, Range, Cooldown; // Damage > 0 means the building shoots
        public bool Sacred; // nobody can attack it or take it down
        public bool Line;  // marked out tile by tile with the finger
        public bool Flat;  // people walk over it
        public bool Realm; // only in Four Kingdoms
        public float Beauty;
        public bool Fixed; // placed by a map or mission, never built by a player
        public UnitType[] Trains = new UnitType[0];
    }

    public class AgeDef
    {
        public string Name, News;
        public Cost Cost;       // to get there from the age before
        public float Time;
        public BuildingType Needs; // must stand before the advance can begin
    }

    /// <summary>All balance numbers live here. Change these to tune the game.</summary>
    public static class Defs
    {
        public const float Tick = 0.05f;       // simulation step: 20 per second
        public const int MaxPopulation = 60;   // keeps phones running smoothly
        public const int KingPopulation = 40;  // of a computer king in Four Kingdoms
        /// <summary>The player can rule any of them. North is up on the screen, which is along x and z.</summary>
        public static readonly List<KingdomDef> Kingdoms = new List<KingdomDef>
        {
            new KingdomDef { Name = "Pihiti", DirX = 1, DirY = 1, // builds wewas and fields, and grows
                Style = new KingStyle { FirstAttack = 1.3f, Between = 1.3f, Villagers = 4, Farms = 16, Reservoirs = 2, GoldenArmy = 8, Gifts = new float[] { 9, 6, 5 } } },    // north, also called Rajarata
            new KingdomDef { Name = "Ruhunu", DirX = -1, DirY = -1, // strong soldiers, early and often
                Style = new KingStyle { FirstAttack = 0.7f, Between = 0.7f, Army = 1.3f, Villagers = -3, Towers = 1, Barracks = 3, ArmyFirst = 6, Trust = 15, Gifts = new float[] { 5, 5, 7 }, Respect = 30, Likes = UnitType.Swordsman } },  // south
            new KingdomDef { Name = "Maya", DirX = 1, DirY = -1, // stays home behind towers full of archers
                Style = new KingStyle { FirstAttack = 1.6f, Between = 1.6f, Army = 0.8f, Towers = 5, MansTowers = true, Gifts = new float[] { 5, 9, 6 }, Likes = UnitType.Archer } },     // east
            new KingdomDef { Name = "Mathota", DirX = -1, DirY = 1, // rich: gold pays for elephants
                Style = new KingStyle { FirstAttack = 1.2f, Army = 0.9f, Villagers = 2, Gold = 0.14f, ArmyBeforeStable = 8, Trust = 32, Gifts = new float[] { 4, 4, 10 }, Pays = 82, Likes = UnitType.Elephant } },  // west: the old port near Mannar
        };
        // Friendship between kingdoms: trust goes from 0 to 100
        public const float PeaceFeeling = 55, TradeFeeling = 60, FriendFeeling = 70, BrotherFeeling = 90;
        public const float WarFeeling = 12, PeaceBegins = 30; // below the first a king breaks the peace
        public const int GiftSize = 100;
        public const float GiftWait = 40, AskWait = 45, TradeWait = 20; // seconds until the next messenger
        public const float HelpWait = 180, HelpCosts = 5; // trust: a favour is paid back with gifts
        public const float JealousOfGift = 2, TradeTrust = 2;
        // The living land of Four Kingdoms
        public const float TreeWood = 100, TreeGrows = 240, BerriesGrow = 300, RipeAt = 0.5f; // seconds to grow; the part at which it can be used
        public const float ForestSpreads = 5;      // seconds between seeds
        public const float GemRate = 0.22f;        // gold from a gem pit, for ever but slowly
        public const float YoungEvery = 150, YoungFor = 180; // seconds
        public const int MostDeer = 110, MostBoar = 24, TreesForYoung = 4;
        public const float ScoldChance = 0.2f, ScoldTime = 7f, ScoldRest = 600f;
        public const int ScoldLines = 5;
        // Day and night
        public const float DayLength = 300, Dusk = 0.58f, Twilight = 0.07f; // seconds; parts of a day
        public const float GhostFrom = 9, GhostRange = 2.2f, GhostFear = 13, GhostScares = 9; // fear in a second; seconds until it has had enough
        public const float Afraid = 30, RunsHome = 70, FearFades = 0.4f, CalmRate = 7; // fear that slows people, and that makes them run
        public const float PalaceCalm = 4.5f, YakaduraCalm = 7, DagobaCalm = 8;
        public const float FeverEvery = 110, BiteEvery = 70, FirstFever = 200, SickFor = 160, CureTime = 10, CureRange = 4.5f, CarePatience = 40;
        public const int MostSick = 3;
        public const float WedagedaraHeals = 0.025f; // half as good for wounds as the hospital
        public const float CeremonyTime = 14, CeremonyRange = 14, FireX = -0.42f, FireZ = -0.74f;
        public static readonly Cost CeremonyCost = new Cost(60, 0, 30);
        // The beautiful city
        public const float CityRange = 20, BeautyWork = 0.15f, RoadSpeed = 1.3f; // around the palace; how much faster people work at 100
        public const int SameBeauty = 3;           // of one kind that count in full
        public const int CarryCapacity = 10;
        public const int WallLimit = 30;       // tiles of wall in one go
        public const float BreachSight = 9f;   // how far soldiers look for a wall or gate that keeps them out
        public const int TowerRoom = 3;        // archers on one watchtower
        public const float TowerReach = 2f;    // how much further they shoot from up there
        public const float TakeDownRefund = 0.7f; // part of the price that comes back
        public const float SightRange = 8f;
        public const float GuideWaits = 5f, GuideGoesOn = 3f; // how far behind the follower may fall, and how near they must come again
        public const float CompanyGap = 2.5f, CompanyStops = 1.4f; // the guide's friends set off when this far away, and stop this near
        public const float ChaseRange = 10f; // how far soldiers without orders follow an enemy before they go back
        // How far the clouds clear, in tiles. Units see at least as far as soldiers pick fights.
        public const float UnitVision = 8f, HeroVision = 9f, BuildingVision = 5f, TowerVision = 10f;
        public const float ReservoirRange = 6f;
        public const float HospitalRange = 5.5f;  // from its middle
        public const float HospitalHeals = 0.05f; // part of full health per second
        public const float MedicineTime = 30f, MedicineHealth = 1.15f; // Strong Medicine: full health of all people
        public const float HealDelay = 4f;        // seconds without being hit before care begins
        /// <summary>Real ancient wewas, given in this order. A mission can bring names of its own time.</summary>
        public static readonly string[] WewaNames = { "Abhaya Wewa", "Tissa Wewa", "Nuwara Wewa", "Minneriya Wewa", "Kala Wewa",
            "Giritale Wewa", "Nachchaduwa Wewa", "Kaudulla Wewa", "Padaviya Wewa" };
        public const float ReservoirBonus = 1.4f;
        public const float FarmRate = 0.55f;
        // Missions where people eat: without food, one villager after another leaves after this many seconds
        public const float HungerPatience = 10f, FoodWarning = 30f; // seconds of food left when the warning comes
        public const float MonkRange = 4f, MonkHeals = 0.03f; // like the hospital, but on foot and slower. Animals in this range are at peace
        public const float HelpingBonus = 1.5f, HelpingTime = 15f, HelpingRange = 7f; // King Tissa's Helping Hands
        public const float RoadDanger = 7f; // a careful guide stops when a dangerous animal is this near
        public const int QueueLimit = 5;
        public const float ForestSpeed = 1.2f; // yakkha warriors near trees
        public const float LionsCallBonus = 1.25f, LionsCallTime = 10f, LionsCallRange = 7f;
        public const float VeilTime = 12f, VeilRange = 6f;
        public const int VeilUnits = 6; // besides the hero
        public const float SmokeTime = 8f;      // King Valagamba's Gone Like Smoke
        public const int SmokeUnits = 8;
        public const float CaveRange = 3.3f, CaveHeals = 0.02f; // from its middle; part of full health per second
        public const int CaveRoom = 8;          // people who can hide in one cave
        public const float AmbushBonus = 3f; // first strike out of the veil
        // A sentry who sees someone calls out after this many seconds, unless stopped first
        public const float SentrySight = 5f, SentryDelay = 3f;
        public const float CommonCauseRange = 7f, CommonCauseHeal = 0.3f;
        public const float HeroReturnTime = 45f;
        public const float ChampionsTime = 12f, ChampionsRange = 7f, ChampionsGuard = 0.5f; // Dutugemunu's Ten Champions: part of the damage that still hurts
        public const int Champions = 10;
        public const float BellTime = 5f, BellRange = 6f;            // Elara's Bell of Justice
        public const float GateBreakerTime = 10f, GateBreakerBonus = 2f; // Kandula
        // The duel of the kings. The other king fights, backs off, warns, and then charges along a line that can be stepped out of.
        public const float DuelFights = 6f, DuelBacksOff = 3.5f, DuelWarns = 1.7f, DuelDazed = 3.5f;
        public const float ChargeSpeed = 7.5f, ChargeWidth = 1.35f, ChargeLength = 9f, FoeCharge = 75f, OwnCharge = 45f, DazedHurt = 2f;
        public const int Spectators = 12; // on each side
        // Hunting. Villagers throw from a distance, and then carry the meat home like anything else.
        public const float HuntRange = 4f, HuntDamage = 5f, HuntCooldown = 1.5f, MeatRate = 3f;
        public const int MeatLoad = 25;            // a hunter's full load, instead of CarryCapacity
        public const float NextPreyRange = 12f;    // how far deer hunters look for the next deer
        public const float AnimalCalmSpeed = 0.35f, AnimalRoam = 3.5f, AnimalShy = 1.8f, AnimalFright = 2.5f;
        public const float AnimalLeash = 9f;       // an angry animal goes no further than this from its home
        public const float WarnTime = 3f, TooClose = 2f;    // a wild elephant's patience
        public const float AloneRange = 2.5f;               // company this near keeps a leopard away
        public const float GiveUpHealth = 0.35f, AnimalHeal = 1f;
        public const float CalmAfterChase = 8f, CalmAfterKill = 30f, CalmAfterDefeat = 90f;
        public static readonly Cost MedicineCost = new Cost(200, 0, 100); // the hospital's Strong Medicine
        public static readonly AgeDef[] Ages =
        {
            new AgeDef { Name = "Village Age" },
            new AgeDef { Name = "Kingdom Age", Cost = new Cost(400, 0, 150), Time = 40, Needs = BuildingType.Barracks, News = "Elephant stables and watchtowers unlocked" },
            new AgeDef { Name = "Golden Age", Cost = new Cost(600, 0, 300), Time = 50, Needs = BuildingType.Reservoir, News = "You can build a dagoba, and monks will come" },
        };

        // Indexed by UnitType.
        public static readonly UnitDef[] Units =
        {
            new UnitDef { Name = "Villager", Plural = "Villagers", Cost = new Cost(50, 0, 0), TrainTime = 10, Hp = 30, Speed = 2.3f,
                Damage = 3, Range = 0.9f, Cooldown = 1.5f, Radius = 0.25f, TrainedAt = BuildingType.Palace },
            new UnitDef { Name = "Spearman", Plural = "Spearmen", Cost = new Cost(40, 20, 0), TrainTime = 11, Hp = 60, Speed = 2.3f,
                Damage = 7, Range = 1.0f, Cooldown = 1.3f, Radius = 0.28f, TrainedAt = BuildingType.Barracks, Hint = "Strong against horsemen and elephants" },
            new UnitDef { Name = "Archer", Plural = "Archers", Cost = new Cost(0, 30, 35), TrainTime = 13, Hp = 38, Speed = 2.4f,
                Damage = 6, Range = 5.5f, Cooldown = 1.6f, Radius = 0.25f, TrainedAt = BuildingType.Barracks, Hint = "Strong against spearmen" },
            new UnitDef { Name = "War Elephant", Plural = "War elephants", Cost = new Cost(90, 0, 70), TrainTime = 22, Hp = 190, Speed = 1.9f, Big = true,
                Damage = 14, Range = 1.3f, Cooldown = 1.7f, Radius = 0.55f, TrainedAt = BuildingType.ElephantStable, Hint = "Breaks gates and buildings. Strong against archers" },
            new UnitDef { Name = "Swordsman", Plural = "Swordsmen", Cost = new Cost(50, 0, 25), TrainTime = 13, Hp = 75, Speed = 2.2f,
                Damage = 9, Range = 1.0f, Cooldown = 1.3f, Radius = 0.28f, TrainedAt = BuildingType.Barracks, Age = 1, Hint = "Strong against spearmen" },
            new UnitDef { Name = "Horseman", Plural = "Horsemen", Cost = new Cost(70, 0, 40), TrainTime = 16, Hp = 95, Speed = 3.6f,
                Damage = 9, Range = 1.2f, Cooldown = 1.4f, Radius = 0.42f, TrainedAt = BuildingType.Barracks, Age = 1, Hint = "Fast. Strong against archers" },
            new UnitDef { Name = "Yakkha Warrior", Plural = "Yakkha warriors", Cost = new Cost(45, 25, 0), TrainTime = 13, Hp = 70, Speed = 2.5f,
                Damage = 9, Range = 1.0f, Cooldown = 1.3f, Radius = 0.3f, TrainedAt = BuildingType.Barracks, Hint = "Quick near trees. Strong against spearmen" },
            new UnitDef { Name = "Vijaya", Plural = "Vijaya", Hp = 260, Speed = 2.5f, Hero = true,
                Damage = 14, Range = 1.0f, Cooldown = 1.2f, Radius = 0.3f, TrainedAt = BuildingType.Palace, Hint = "Hero",
                Ability = "Lion's Call", AbilityHelp = "Nearby soldiers hit 25% harder for 10 seconds", AbilityCooldown = 60 },
            new UnitDef { Name = "Kuveni", Plural = "Kuveni", Hp = 180, Speed = 2.5f, Hero = true,
                Damage = 8, Range = 1.0f, Cooldown = 1.3f, Radius = 0.28f, TrainedAt = BuildingType.Palace, Hint = "Hero",
                Ability = "Forest Veil", AbilityHelp = "Near trees, hides her and 6 others for 12 s. The first strike from hiding hits 3 times as hard", AbilityCooldown = 75 },
            new UnitDef { Name = "Pandukabhaya", Plural = "Pandukabhaya", Hp = 280, Speed = 2.5f, Hero = true,
                Damage = 13, Range = 1.0f, Cooldown = 1.2f, Radius = 0.32f, TrainedAt = BuildingType.Palace, Hint = "Hero",
                Ability = "Common Cause", AbilityHelp = "Heals nearby allies by 30%", AbilityCooldown = 70 },
            new UnitDef { Name = "Spotted Deer", Plural = "Spotted deer", Hp = 15, Speed = 3.4f, Radius = 0.3f, Cooldown = 2f, Range = 0.9f, Animal = true, Timid = true, Meat = 100, Hint = "Select villagers first, then tap it to hunt" },
            new UnitDef { Name = "Wild Boar", Plural = "Wild boar", Hp = 45, Speed = 2.7f, Radius = 0.32f, Damage = 5, Cooldown = 1.4f, Range = 0.9f, Animal = true, Meat = 160, Hint = "Select villagers first, then tap it to hunt" },
            new UnitDef { Name = "Leopard", Plural = "Leopards", Hp = 55, Speed = 3.5f, Radius = 0.3f, Damage = 6, Cooldown = 1.5f, Range = 0.9f,
                Animal = true, Temper = 4.5f, Stalker = true, GivesUp = true, Roam = 2.5f, Hint = "It attacks people who are alone. Keep together" },
            new UnitDef { Name = "Crocodile", Plural = "Crocodiles", Hp = 80, Speed = 2f, Radius = 0.4f, Damage = 10, Cooldown = 1.8f, Range = 1f,
                Animal = true, Temper = 2.6f, Roam = 1.5f, Leash = 4.5f, Hint = "It attacks people near the water. Keep away from the edge" },
            new UnitDef { Name = "Wild Elephant", Plural = "Wild elephants", Hp = 260, Speed = 2.7f, Radius = 0.55f, Big = true, Damage = 18, Cooldown = 2f, Range = 1.2f,
                Animal = true, Temper = 5f, Warns = true, GivesUp = true, Unkillable = true, Hint = "It warns you before it charges. Move away in time" },
            new UnitDef { Name = "King Tissa", Plural = "King Tissa", Hp = 250, Speed = 2.5f, Hero = true,
                Damage = 12, Range = 1.0f, Cooldown = 1.2f, Radius = 0.3f, TrainedAt = BuildingType.Palace, Hint = "Hero",
                Ability = "Helping Hands", AbilityHelp = "Nearby villagers work 50% faster for 15 seconds", AbilityCooldown = 60 },
            new UnitDef { Name = "Monk", Plural = "Monks", Cost = new Cost(80, 0, 0), TrainTime = 18, Hp = 40, Speed = 2.1f, Radius = 0.25f, Range = 0.9f, Cooldown = 2f,
                TrainedAt = BuildingType.Dagoba, Age = 2, Peaceful = true, Limit = 5, Hint = "Heals hurt people nearby. Nobody harms a monk" },
            new UnitDef { Name = "Sapling Bearers", Plural = "Sapling bearers", Hp = 100, Speed = 1.7f, Radius = 0.8f, Range = 0.9f, Cooldown = 2f,
                TrainedAt = BuildingType.Palace, Peaceful = true, Hint = "They stop when a dangerous animal is near" },
            new UnitDef { Name = "Dutugemunu", Plural = "Dutugemunu", Hp = 290, Speed = 2.5f, Hero = true,
                Damage = 15, Range = 1.3f, Cooldown = 1.3f, Radius = 0.3f, TrainedAt = BuildingType.Palace, Hint = "Hero",
                Ability = "Ten Champions", AbilityHelp = "The 10 nearest soldiers take half the damage for 12 seconds", AbilityCooldown = 60 },
            new UnitDef { Name = "King Elara", Plural = "King Elara", Hp = 290, Speed = 2.3f, Hero = true,
                Damage = 13, Range = 1.0f, Cooldown = 1.2f, Radius = 0.3f, TrainedAt = BuildingType.Palace, Hint = "Hero",
                Ability = "Bell of Justice", AbilityHelp = "Enemies nearby stop and listen for 5 seconds", AbilityCooldown = 60 },
            new UnitDef { Name = "Kandula", Plural = "Kandula", Hp = 420, Speed = 2.1f, Hero = true, Big = true,
                Damage = 18, Range = 1.4f, Cooldown = 1.7f, Radius = 0.6f, TrainedAt = BuildingType.Palace, Hint = "Hero",
                Ability = "Gate Breaker", AbilityHelp = "Hits gates and buildings twice as hard for 10 seconds", AbilityCooldown = 50 },
            new UnitDef { Name = "Dutugemunu", Plural = "Dutugemunu", Hp = 700, Speed = 2.4f, Hero = true, Big = true,
                Damage = 16, Range = 1.5f, Cooldown = 1.6f, Radius = 0.6f, TrainedAt = BuildingType.Palace, Hint = "Hero",
                Height = 2.6f, Ability = "Charge", AbilityHelp = "Runs at the other king. Best when he is dizzy", AbilityCooldown = 12 },
            new UnitDef { Name = "King Elara", Plural = "King Elara", Hp = 700, Speed = 2.4f, Hero = true, Big = true,
                Damage = 16, Range = 1.5f, Cooldown = 1.6f, Radius = 0.6f, TrainedAt = BuildingType.Palace, Hint = "Hero",
                Height = 2.6f, Ability = "Charge", AbilityHelp = "Runs at the other king. Best when he is dizzy", AbilityCooldown = 12 },
            new UnitDef { Name = "King Kavantissa", Plural = "King Kavantissa", Hp = 240, Speed = 2.1f, Hero = true,
                Damage = 11, Range = 1.0f, Cooldown = 1.3f, Radius = 0.33f, TrainedAt = BuildingType.Palace, Hint = "Hero",
                Ability = "King's Care", AbilityHelp = "Heals nearby allies by 30%", AbilityCooldown = 70 },
            new UnitDef { Name = "Prince Gemunu", Plural = "Prince Gemunu", Hp = 230, Speed = 2.7f, Hero = true,
                Damage = 12, Range = 1.2f, Cooldown = 1.2f, Radius = 0.28f, TrainedAt = BuildingType.Palace, Hint = "Hero",
                Ability = "Call of Ruhuna", AbilityHelp = "Nearby soldiers hit 25% harder for 10 seconds", AbilityCooldown = 60 },
            new UnitDef { Name = "Nandhimitta", Plural = "Nandhimitta", Hp = 200, Speed = 2.2f, Hero = true,
                Damage = 15, Range = 1.1f, Cooldown = 1.5f, Radius = 0.38f, TrainedAt = BuildingType.Palace, Hint = "Strong as an ox. Breaks gates and buildings" },
            new UnitDef { Name = "Suranimila", Plural = "Suranimila", Hp = 130, Speed = 3.4f, Hero = true,
                Damage = 10, Range = 1.0f, Cooldown = 1.1f, Radius = 0.28f, Height = 1.35f, TrainedAt = BuildingType.Palace, Hint = "Runs all day. Strong against spearmen" },
            new UnitDef { Name = "Mahasona", Plural = "Mahasona", Hp = 220, Speed = 2.1f, Hero = true,
                Damage = 18, Range = 1.3f, Cooldown = 1.8f, Radius = 0.4f, Height = 1.75f, TrainedAt = BuildingType.Palace, Hint = "The tallest of the ten. He fights with a palm tree" },
            new UnitDef { Name = "Gothaimbara", Plural = "Gothaimbara", Hp = 170, Speed = 2.0f, Hero = true,
                Damage = 13, Range = 1.0f, Cooldown = 1.2f, Radius = 0.33f, Height = 1.0f, TrainedAt = BuildingType.Palace, Hint = "Small, but he cuts down big trees. Strong against spearmen" },
            new UnitDef { Name = "Theraputtabhaya", Plural = "Theraputtabhaya", Hp = 180, Speed = 2.3f, Hero = true,
                Damage = 17, Range = 1.2f, Cooldown = 1.7f, Radius = 0.34f, Height = 1.5f, TrainedAt = BuildingType.Palace, Hint = "His club breaks gates and buildings" },
            new UnitDef { Name = "Bharana", Plural = "Bharana", Hp = 130, Speed = 3.3f, Hero = true,
                Damage = 11, Range = 1.2f, Cooldown = 1.2f, Radius = 0.28f, Height = 1.45f, TrainedAt = BuildingType.Palace, Hint = "Faster than a deer. Strong against horsemen and elephants" },
            new UnitDef { Name = "Velusumana", Plural = "Velusumana", Hp = 160, Speed = 3.9f, Hero = true,
                Damage = 12, Range = 1.3f, Cooldown = 1.3f, Radius = 0.42f, Height = 1.65f, TrainedAt = BuildingType.Palace, Hint = "The best rider in Ruhuna. Strong against archers" },
            new UnitDef { Name = "Khanjadeva", Plural = "Khanjadeva", Hp = 190, Speed = 1.8f, Hero = true,
                Damage = 16, Range = 1.1f, Cooldown = 1.5f, Radius = 0.35f, TrainedAt = BuildingType.Palace, Hint = "He limps, but his arms are mighty. Strong against horsemen and elephants" },
            new UnitDef { Name = "Phussadeva", Plural = "Phussadeva", Hp = 110, Speed = 2.4f, Hero = true,
                Damage = 11, Range = 7.0f, Cooldown = 1.5f, Radius = 0.26f, TrainedAt = BuildingType.Palace, Hint = "He can hit what he only hears. Shoots very far" },
            new UnitDef { Name = "Labhiyavasabha", Plural = "Labhiyavasabha", Hp = 180, Speed = 2.5f, Hero = true,
                Damage = 13, Range = 1.1f, Cooldown = 1.2f, Radius = 0.31f, Height = 1.35f, TrainedAt = BuildingType.Palace, Hint = "Builder of a wewa. Strong against spearmen" },
            new UnitDef { Name = "King Valagamba", Plural = "King Valagamba", Hp = 270, Speed = 2.6f, Hero = true,
                Damage = 13, Range = 1.0f, Cooldown = 1.2f, Radius = 0.3f, TrainedAt = BuildingType.Palace, Hint = "Hero",
                Ability = "Gone Like Smoke", AbilityHelp = "Hides him and 8 others for 8 s. The first strike from hiding hits 3 times as hard", AbilityCooldown = 50 },
            new UnitDef { Name = "Tanasiva", Plural = "Tanasiva", Hp = 170, Speed = 2.5f, Hero = true,
                Damage = 11, Range = 6.0f, Cooldown = 1.5f, Radius = 0.3f, TrainedAt = BuildingType.Palace, Hint = "He knows every path in the hills. Strong against spearmen" },
            new UnitDef { Name = "King Dathika", Plural = "King Dathika", Hp = 420, Speed = 2.2f, Hero = true,
                Damage = 15, Range = 1.0f, Cooldown = 1.3f, Radius = 0.33f, TrainedAt = BuildingType.Palace, Hint = "Hero" },
            new UnitDef { Name = "Queen Anula", Plural = "Queen Anula", Hp = 100, Speed = 2.5f, Radius = 0.28f, Range = 0.9f, Cooldown = 2f,
                TrainedAt = BuildingType.Palace, Peaceful = true, Hint = "She shares the years in the forest. Nobody harms her" },
            new UnitDef { Name = "Old Villager", Plural = "Old villagers", Hp = 50, Speed = 4.2f, Radius = 0.25f, Range = 0.9f, Cooldown = 0.9f,
                TrainedAt = BuildingType.Palace, Peaceful = true, Hint = "Knows every animal in the forest by name" },
            new UnitDef { Name = "Ghost", Plural = "Ghosts", Hp = 50, Speed = 1.5f, Radius = 0.01f, Range = 0.9f, Cooldown = 1f,
                TrainedAt = BuildingType.Palace, Peaceful = true, Hint = "Frightens people, but can't hurt them" },
            new UnitDef { Name = "Yakadura", Plural = "Yakaduras", Hp = 50, Speed = 2.2f, Radius = 0.01f, Range = 0.9f, Cooldown = 0.9f,
                TrainedAt = BuildingType.Palace, Peaceful = true, Hint = "Dances until the ghosts are gone" },
        };

        /// <summary>The ten warriors of King Kavantissa.</summary>
        public static bool Warrior(UnitType t) { return t >= UnitType.Nandhimitta && t <= UnitType.Labhiyavasabha; }

        // Indexed by BuildingType.
        public static readonly BuildingDef[] Buildings =
        {
            new BuildingDef { Name = "Palace", Help = "Trains villagers. Lose it and you lose the game.",
                Cost = new Cost(0, 400, 200), Size = 3, Pop = 10, BuildTime = 90, Hp = 1400,
                Damage = 6, Range = 6.5f, Cooldown = 1.5f, Trains = new[] { UnitType.Villager } },
            new BuildingDef { Name = "House", Help = "+5 population.",
                Cost = new Cost(0, 40, 0), Size = 2, Pop = 5, BuildTime = 12, Hp = 300 },
            new BuildingDef { Name = "Storehouse", Help = "Drop-off point for food, wood and gold.",
                Cost = new Cost(0, 70, 0), Size = 2, BuildTime = 14, Hp = 350 },
            new BuildingDef { Name = "Paddy Field", Help = "Endless food for one villager.",
                Cost = new Cost(0, 50, 0), Size = 2, BuildTime = 8, Hp = 150 },
            new BuildingDef { Name = "Wewa", Help = "Reservoir. Nearby paddy fields give 40% more food.", Beauty = 3,
                Cost = new Cost(0, 80, 20), Size = 3, BuildTime = 20, Hp = 400 },
            new BuildingDef { Name = "Barracks", Help = "Trains foot soldiers and horsemen.",
                Cost = new Cost(0, 130, 0), Size = 3, BuildTime = 22, Hp = 700,
                Trains = new[] { UnitType.Spearman, UnitType.Archer, UnitType.Swordsman, UnitType.Horseman } },
            new BuildingDef { Name = "Elephant Stable", Help = "Trains war elephants.", Age = 1,
                Cost = new Cost(0, 160, 40), Size = 3, BuildTime = 28, Hp = 800,
                Trains = new[] { UnitType.Elephant } },
            new BuildingDef { Name = "Watchtower", Help = "Shoots enemies. Up to 3 archers can climb it.", Age = 1,
                Cost = new Cost(0, 80, 60), Size = 1, BuildTime = 22, Hp = 450,
                Damage = 9, Range = 7.5f, Cooldown = 1.2f },
            new BuildingDef { Name = "Yakkha Hut", Help = "Home of the people who were here first.", Size = 2, BuildTime = 12, Hp = 300, Fixed = true },
            new BuildingDef { Name = "Vijaya's Ship", Help = "Drop-off point until you build a storehouse.", Size = 4, BuildTime = 60, Hp = 1000, Fixed = true },
            new BuildingDef { Name = "Signal Fire", Help = "Warns the town. Attack it to put it out.", Size = 1, BuildTime = 5, Hp = 90, Fixed = true },
            new BuildingDef { Name = "Wall", Help = "Keeps enemies out. Your own people need a gate too.", Age = 1,
                Cost = new Cost(0, 10, 0), Size = 1, BuildTime = 4, Hp = 500 },
            new BuildingDef { Name = "Hospital", Help = "Heals hurt people nearby, but not during a fight.",
                Cost = new Cost(0, 100, 30), Size = 3, BuildTime = 20, Hp = 400 },
            new BuildingDef { Name = "Dagoba", Help = "A sacred place. Monks come to live here.", Age = 2, Sacred = true, Beauty = 15,
                Cost = new Cost(0, 300, 300), Size = 4, BuildTime = 160, Hp = 2000, Trains = new[] { UnitType.Monk } },
            new BuildingDef { Name = "Rock", Help = "Older than any city.", Size = 2, BuildTime = 1, Hp = 1000, Sacred = true, Fixed = true },
            new BuildingDef { Name = "Gate", Help = "Opens for your people and stays shut for enemies.", Age = 1,
                Cost = new Cost(0, 60, 20), Size = 3, Deep = 1, BuildTime = 15, Hp = 900 },
            new BuildingDef { Name = "Bell of Justice", Help = "Anyone who was wronged may ring it, and the king must come.", Size = 1, BuildTime = 1, Hp = 1000, Sacred = true, Fixed = true },
            new BuildingDef { Name = "Cave", Help = "8 people can hide and rest here. Nobody sees them while they stand still.", Size = 3, Pop = 10, BuildTime = 1, Hp = 1000, Sacred = true, Fixed = true,
                Trains = new[] { UnitType.Villager } },
            new BuildingDef { Name = "Plant Trees", Help = "A young tree. It gives wood when it has grown.", Realm = true, Line = true,
                Cost = new Cost(0, 5, 0), Size = 1, BuildTime = 3, Hp = 30 },
            new BuildingDef { Name = "Gem Pit", Help = "A little gold for one villager, and it never ends.", Age = 1, Realm = true, Flat = true,
                Cost = new Cost(0, 120, 0), Size = 2, BuildTime = 20, Hp = 250 },
            new BuildingDef { Name = "Road", Help = "People walk faster on it.", Realm = true, Line = true, Flat = true,
                Cost = new Cost(0, 2, 0), Size = 1, BuildTime = 2, Hp = 30 },
            new BuildingDef { Name = "Grass", Help = "Covers bare ground and old roads.", Realm = true, Line = true, Flat = true,
                Cost = new Cost(0, 1, 0), Size = 1, BuildTime = 1.5f, Hp = 30 },
            new BuildingDef { Name = "Statue of a King", Help = "Makes the city beautiful.", Age = 1, Realm = true, Beauty = 10,
                Cost = new Cost(0, 50, 120), Size = 1, BuildTime = 25, Hp = 400 },
            new BuildingDef { Name = "Stone Lion", Help = "Makes the city beautiful.", Realm = true, Beauty = 7,
                Cost = new Cost(0, 40, 70), Size = 1, BuildTime = 18, Hp = 400 },
            new BuildingDef { Name = "Stone Elephant", Help = "Makes the city beautiful.", Realm = true, Beauty = 8,
                Cost = new Cost(0, 40, 80), Size = 1, BuildTime = 20, Hp = 400 },
            new BuildingDef { Name = "Moonstone", Help = "A carved step to walk over. Makes the city beautiful.", Realm = true, Flat = true, Beauty = 3,
                Cost = new Cost(0, 10, 30), Size = 1, BuildTime = 10, Hp = 200 },
            new BuildingDef { Name = "Guard Stone", Help = "Stands beside a door. Makes the city beautiful.", Realm = true, Beauty = 4,
                Cost = new Cost(0, 10, 40), Size = 1, BuildTime = 10, Hp = 300 },
            new BuildingDef { Name = "Pond", Help = "A stone bath with lotuses. Makes the city beautiful.", Realm = true, Beauty = 7,
                Cost = new Cost(0, 80, 40), Size = 2, BuildTime = 20, Hp = 300 },
            new BuildingDef { Name = "Wedagedara", Help = "Cures fever and snake bites, and heals wounds slowly.", Realm = true,
                Cost = new Cost(0, 90, 0), Size = 2, BuildTime = 22, Hp = 350 },
            new BuildingDef { Name = "Yakadura's House", Help = "Calms frightened people. A night ceremony drives the ghosts away.", Realm = true,
                Cost = new Cost(0, 100, 20), Size = 2, BuildTime = 24, Hp = 350 },
        };

        public static UnitDef Of(UnitType t) { return Units[(int)t]; }
        public static BuildingDef Of(BuildingType t) { return Buildings[(int)t]; }

        public static float GatherRate(ResKind k)
        {
            return k == ResKind.Food ? 0.75f : k == ResKind.Wood ? 0.65f : 0.55f;
        }

        /// <summary>Heroes on elephants, and Kandula, count as war elephants.</summary>
        static UnitType Kind(UnitType t) { return t == UnitType.Kandula || t == UnitType.DutugemunuMounted || t == UnitType.ElaraMounted ? UnitType.Elephant : t; }

        /// <summary>Whose way of fighting a hero shares.</summary>
        static UnitType Style(UnitType t)
        {
            switch (t)
            {
                case UnitType.Nandhimitta:
                case UnitType.Theraputtabhaya: return UnitType.Elephant;
                case UnitType.Bharana:
                case UnitType.Khanjadeva: return UnitType.Spearman;
                case UnitType.Tanasiva:
                case UnitType.Phussadeva: return UnitType.Archer;
                case UnitType.Velusumana: return UnitType.Horseman;
                case UnitType.Suranimila:
                case UnitType.Gothaimbara:
                case UnitType.Labhiyavasabha: return UnitType.Swordsman;
                default: return Kind(t);
            }
        }

        /// <summary>Counters: spearman beats horseman and elephant, both of those beat archer, archer and swordsman beat spearman.</summary>
        public static float Multiplier(UnitType attacker, Entity target)
        {
            attacker = Style(attacker);
            if (target is Building)
            {
                if (((Building)target).Type == BuildingType.Gate) return attacker == UnitType.Elephant ? 3.5f : attacker == UnitType.Archer ? 0.1f : 0.5f;
                switch (attacker)
                {
                    case UnitType.Archer: return 0.25f;
                    case UnitType.Elephant: return 2.2f;
                    default: return 0.8f;
                }
            }
            var u = target as Unit;
            if (u == null) return 1f;
            var kind = Kind(u.Type);
            switch (attacker)
            {
                case UnitType.Spearman: return kind == UnitType.Elephant || u.Type == UnitType.WildElephant ? 2.1f : u.Type == UnitType.Horseman ? 1.8f : 1f;
                case UnitType.Archer: return u.Type == UnitType.Spearman || u.Type == UnitType.YakkhaWarrior ? 1.5f : kind == UnitType.Elephant ? 0.7f : 1f;
                case UnitType.Elephant: return u.Type == UnitType.Archer ? 1.4f : 1f;
                case UnitType.Horseman: return u.Type == UnitType.Archer ? 1.5f : 1f;
                case UnitType.Swordsman:
                case UnitType.YakkhaWarrior: return u.Type == UnitType.Spearman ? 1.4f : 1f;
                default: return 1f;
            }
        }
    }
}
