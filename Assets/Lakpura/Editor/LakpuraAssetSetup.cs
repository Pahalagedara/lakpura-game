using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LakpuraPack
{
    /// <summary>Import settings for the pack, applied automatically to everything under Assets/Lakpura.</summary>
    public class LakpuraImporter : AssetPostprocessor
    {
        const string Root = "Assets/Lakpura/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root)) return;
            var t = (TextureImporter)assetImporter;
            string file = Path.GetFileNameWithoutExtension(assetPath);

            if (assetPath.Contains("/Textures/"))
            {
                bool palette = file == "LakpuraPalette";
                t.mipmapEnabled = !palette;
                t.isReadable = palette; // ghosts take their colours from it, see WorldView.cs
                t.filterMode = palette ? FilterMode.Point : FilterMode.Bilinear;
                t.wrapMode = palette ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (palette) t.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }
            t.textureType = TextureImporterType.Sprite;
            t.spriteImportMode = SpriteImportMode.Single;
            t.mipmapEnabled = false;
            t.alphaIsTransparency = true;
            if (assetPath.Contains("/UI/")) t.spriteBorder = Border(file);
        }

        static Vector4 Border(string file)
        {
            if (file == "Panel") return Vector4.one * 26;
            if (file.StartsWith("Button_") || file == "ResourceBar") return Vector4.one * 24;
            if (file.StartsWith("Slot")) return Vector4.one * 22;
            if (file == "BarFrame") return Vector4.one * 12;
            if (file.StartsWith("BarFill")) return Vector4.one * 6;
            return Vector4.zero;
        }

        // The models in Rigs.cs
        static readonly string[] Movable = { "Villager", "Spearman", "Swordsman", "Archer", "Horseman", "WarElephant", "YakkhaWarrior", "Hero_Vijaya", "Hero_Kuveni", "Hero_Pandukabhaya", "Hero_Tissa", "Hero_Dutugemunu", "Hero_Elara", "Hero_Kandula", "Hero_DutugemunuMounted", "Hero_ElaraMounted", "Hero_Kavantissa", "Hero_Gemunu", "Hero_Nandhimitta", "Hero_Suranimila", "Hero_Mahasona", "Hero_Gothaimbara", "Hero_Theraputtabhaya", "Hero_Bharana", "Hero_Velusumana", "Hero_Khanjadeva", "Hero_Phussadeva", "Hero_Labhiyavasabha", "Hero_Valagamba", "Hero_Tanasiva", "Hero_Dathika", "Hero_Mahaculika", "Hero_Anula", "Hero_Somadevi", "RoyalChariot", "Monk", "SaplingBearers", "Cow_White", "Cow_Brown", "Deer", "Boar", "Leopard", "Crocodile", "WildElephant", "Flag_Pihiti", "Flag_Ruhunu", "Flag_Maya", "Flag_Mathota", "Deer_Doe", "Elder", "Yakadura", "Ghost" };

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root)) return;
            var m = (ModelImporter)assetImporter;
            m.materialImportMode = ModelImporterMaterialImportMode.None; // prefabs share one material instead
            m.importAnimation = false;
            m.animationType = ModelImporterAnimationType.None;
            m.isReadable = System.Array.IndexOf(Movable, Path.GetFileNameWithoutExtension(assetPath).Replace("_Blue", "").Replace("_Red", "")) >= 0; // Puppet.cs and FlagWave.cs make their shapes while the game runs
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Root)) return;
            var a = (AudioImporter)assetImporter;
            a.forceToMono = true;
            var s = a.defaultSampleSettings;
            s.loadType = assetPath.Contains("/Music/") ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            a.defaultSampleSettings = s;
        }
    }

    public static class LakpuraAssetSetup
    {
        const string Root = "Assets/Lakpura", MaterialPath = Root + "/Materials/LakpuraPalette.mat";

        /// <summary>Makes one shared material and a prefab for every model. Safe to run again.</summary>
        [MenuItem("Lakpura/Create Prefabs From Models")]
        public static void CreatePrefabs()
        {
            var material = SharedMaterial();
            if (material == null) return;
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Root + "/Models" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string folder = Root + "/Prefabs/" + Path.GetFileName(Path.GetDirectoryName(path));
                string prefabPath = folder + "/" + Path.GetFileNameWithoutExtension(path) + ".prefab";
                if (File.Exists(prefabPath)) continue; // never overwrite a prefab that has been worked on

                Directory.CreateDirectory(folder);
                var root = new GameObject(Path.GetFileNameWithoutExtension(path));
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                model.name = "Model";
                model.transform.SetParent(root.transform, false);
                foreach (var r in model.GetComponentsInChildren<Renderer>()) r.sharedMaterial = material;
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Object.DestroyImmediate(root);
                count++;
            }
            AssetDatabase.Refresh();
            Debug.Log("Lakpura: created " + count + " prefabs in " + Root + "/Prefabs");
        }

        static Material SharedMaterial()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (existing != null) return existing;
            bool urp = GraphicsSettings.defaultRenderPipeline != null;
            var shader = Shader.Find(urp ? "Universal Render Pipeline/Simple Lit" : "Mobile/Diffuse");
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/LakpuraPalette.png");
            if (shader == null || palette == null) { Debug.LogError("Lakpura: shader or palette texture not found"); return null; }
            Directory.CreateDirectory(Root + "/Materials");
            var m = new Material(shader) { enableInstancing = true };
            m.SetTexture(urp ? "_BaseMap" : "_MainTex", palette);
            AssetDatabase.CreateAsset(m, MaterialPath);
            return m;
        }
    }
}
