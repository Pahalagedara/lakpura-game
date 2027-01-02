using System.Collections.Generic;
using Lakpura.Sim;
using TMPro;
using UnityEngine;

namespace Lakpura
{
    /// <summary>
    /// Finds the pack's prefabs and icons by name while the game runs. The asset is filled by the
    /// menu item Lakpura > Set Up Assets; run that again after adding models.
    /// </summary>
    public class Catalog : ScriptableObject
    {
        public GameObject[] prefabs;
        public Texture2D[] icons;
        public AudioClip[] sounds;
        public TMP_FontAsset font;

        static Catalog loaded;
        Dictionary<string, GameObject> prefabByName;
        Dictionary<string, Texture2D> iconByName;
        Dictionary<string, AudioClip> soundByName;

        public static Catalog Get
        {
            get
            {
                if (loaded != null) return loaded;
                loaded = Resources.Load<Catalog>("LakpuraCatalog");
                if (loaded == null) throw new System.InvalidOperationException("Run the menu item Lakpura > Set Up Assets first");
                loaded.prefabByName = new Dictionary<string, GameObject>();
                loaded.iconByName = new Dictionary<string, Texture2D>();
                foreach (var p in loaded.prefabs) loaded.prefabByName[p.name] = p;
                foreach (var t in loaded.icons) loaded.iconByName[t.name] = t;
                loaded.soundByName = new Dictionary<string, AudioClip>();
                foreach (var s in loaded.sounds) loaded.soundByName[s.name] = s;
                return loaded;
            }
        }

        public Transform Spawn(string name, Transform parent)
        {
            GameObject prefab;
            if (!prefabByName.TryGetValue(name, out prefab)) throw new System.ArgumentException("No model called " + name);
            var t = Instantiate(prefab, parent, false).transform;
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return t;
        }

        static readonly Dictionary<int, Material> paints = new Dictionary<int, Material>();

        /// <summary>A model in the colours of its owner. The pack has blue and red; the other kingdoms wear the blue models with another palette.</summary>
        public Transform Spawn(string name, Transform parent, int owner)
        {
            var t = Spawn(name, parent);
            if (owner >= 4) Paint(t, owner);
            return t;
        }

        /// <summary>The flag of a kingdom. There is one model of each, with a blue cloth.</summary>
        public Transform Flag(string kingdom, Transform parent, int owner)
        {
            var t = Spawn("Flag_" + kingdom, parent);
            if (owner != 0) Paint(t, owner);
            t.gameObject.AddComponent<FlagWave>();
            return t;
        }

        /// <summary>The picture of that flag, in the colour of its owner.</summary>
        public Texture2D FlagIcon(string kingdom, int owner) { return Icon("Flag_" + kingdom + (owner == 1 ? "_Red" : owner == 4 ? "_Green" : owner == 5 ? "_Yellow" : "")); }

        static void Paint(Transform t, int owner)
        {
            var all = t.GetComponentsInChildren<Renderer>();
            Material paint;
            if (!paints.TryGetValue(owner, out paint) || paint == null)
            {
                paint = paints[owner] = new Material(all[0].sharedMaterial);
                paint.SetTexture("_BaseMap", Resources.Load<Texture2D>("Teams/Palette_" + (owner == 1 ? "Red" : owner == 4 ? "Green" : "Yellow")));
            }
            foreach (var r in all) r.sharedMaterial = paint;
        }

        /// <summary>The mesh of a model, before anything moved it.</summary>
        public Mesh Model(string name) { return prefabByName[name].GetComponentInChildren<MeshFilter>().sharedMesh; }

        public AudioClip Sound(string name)
        {
            AudioClip c;
            if (!soundByName.TryGetValue(name, out c)) throw new System.ArgumentException("No sound called " + name + ". Run the menu item Lakpura > Set Up Assets");
            return c;
        }

        public Texture2D Icon(string name)
        {
            Texture2D t;
            return !string.IsNullOrEmpty(name) && iconByName.TryGetValue(name, out t) ? t : null;
        }

        // ---------------------------------------------------------------- Names in the pack

        static string Team(int owner) { return owner == 1 ? "_Red" : "_Blue"; }

        public static string UnitModel(UnitType t, int owner)
        {
            switch (t)
            {
                case UnitType.Elephant: return "WarElephant" + Team(owner);
                case UnitType.Vijaya: return "Hero_Vijaya";
                case UnitType.Kuveni: return "Hero_Kuveni";
                case UnitType.Pandukabhaya: return "Hero_Pandukabhaya";
                case UnitType.Tissa: return "Hero_Tissa";
                case UnitType.Dutugemunu:
                case UnitType.Elara:
                case UnitType.Kandula:
                case UnitType.DutugemunuMounted:
                case UnitType.Kavantissa:
                case UnitType.Gemunu:
                case UnitType.Nandhimitta:
                case UnitType.Suranimila:
                case UnitType.Mahasona:
                case UnitType.Gothaimbara:
                case UnitType.Theraputtabhaya:
                case UnitType.Bharana:
                case UnitType.Velusumana:
                case UnitType.Khanjadeva:
                case UnitType.Phussadeva:
                case UnitType.Labhiyavasabha:
                case UnitType.Valagamba:
                case UnitType.Tanasiva:
                case UnitType.Dathika:
                case UnitType.Anula:
                case UnitType.ElaraMounted: return "Hero_" + t;
                case UnitType.Elder:
                case UnitType.Ghost:
                case UnitType.Yakadura:
                case UnitType.Monk:
                case UnitType.SaplingBearers:
                case UnitType.YakkhaWarrior:
                case UnitType.Leopard:
                case UnitType.Crocodile:
                case UnitType.WildElephant:
                case UnitType.Deer:
                case UnitType.Boar: return t.ToString();
                default: return t + Team(owner);
            }
        }

        /// <summary>Mothers and young deer have no antlers.</summary>
        public static string UnitModel(Unit u) { return u.Type == UnitType.Deer && (u.Mother || u.YoungTime > 0) ? "Deer_Doe" : UnitModel(u.Type, u.Owner); }

        public static string BuildingModel(BuildingType t, int owner)
        {
            switch (t)
            {
                case BuildingType.Farm: return "PaddyField";
                case BuildingType.Reservoir: return "Wewa" + Team(owner);
                case BuildingType.YakkhaHut: return "YakkhaHut";
                case BuildingType.Ship: return "VijayaShip";
                case BuildingType.SignalFire: return "Campfire";
                case BuildingType.Wall: return "Wall";
                case BuildingType.Gate: return "Gate" + Team(owner);
                case BuildingType.Dagoba: return "Dagoba";
                case BuildingType.Rock: return "Boulder";
                case BuildingType.Bell: return "BellOfJustice";
                case BuildingType.Cave: return "Cave";
                case BuildingType.Road: return "RoadTile";
                case BuildingType.Lawn: return "LawnTile";
                case BuildingType.StatueKing: return "Statue_King";
                case BuildingType.StatueLion: return "Statue_Lion";
                case BuildingType.StatueElephant: return "Statue_Elephant";
                case BuildingType.Sapling:
                case BuildingType.GemPit:
                case BuildingType.Moonstone:
                case BuildingType.GuardStone:
                case BuildingType.Pond:
                case BuildingType.Wedagedara:
                case BuildingType.YakaduraHouse: return t.ToString();
                default: return t + Team(owner);
            }
        }

        public static string NodeModel(ResKind k, int variant)
        {
            if (k == ResKind.Food) return "BerryBush";
            if (k == ResKind.Gold) return "GoldMine";
            return variant % 3 == 0 ? "CoconutPalm" : variant % 3 == 1 ? "TreeLarge" : "TreeSmall";
        }

        public static Texture2D UnitIcon(UnitType t) { return Get.Icon(UnitModel(t, 0)); }
        public static Texture2D BuildingIcon(BuildingType t) { return Get.Icon(BuildingModel(t, 0)); }
        public static Texture2D NodeIcon(ResKind k) { return Get.Icon(NodeModel(k, 1)); }
    }
}
