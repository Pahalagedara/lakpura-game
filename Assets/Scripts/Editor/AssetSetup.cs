using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lakpura.EditorTools
{
    /// <summary>Makes the generated assets the game loads: pipeline, font, prefabs, sound settings and catalog. Safe to run again.</summary>
    public static class AssetSetup
    {
        const string Pack = "Assets/Lakpura", CatalogPath = "Assets/Resources/LakpuraCatalog.asset";
        const string PipelinePath = "Assets/Settings/LakpuraURP.asset", RendererPath = "Assets/Settings/LakpuraURP_Renderer.asset";

        [MenuItem("Lakpura/Set Up Assets")]
        public static void Run()
        {
            SetUpPipeline();
            LakpuraPack.LakpuraAssetSetup.CreatePrefabs();
            var font = Font("AbhayaLibre-Regular");
            SetUpSounds();
            FillCatalog(font);
            AssetDatabase.SaveAssets();
            Debug.Log("Lakpura: assets are ready");
        }

        static void SetUpPipeline()
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (asset == null)
            {
                Directory.CreateDirectory("Assets/Settings");
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
                asset = UniversalRenderPipelineAsset.Create(renderer);
                asset.supportsHDR = false;
                asset.msaaSampleCount = 2;
                asset.shadowDistance = 0;
                asset.supportsCameraDepthTexture = false;
                asset.supportsCameraOpaqueTexture = false;
                AssetDatabase.CreateAsset(asset, PipelinePath);
            }
            GraphicsSettings.defaultRenderPipeline = asset;
            // Quality levels without their own pipeline use the default one
            int level = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = null; }
            QualitySettings.SetQualityLevel(level, false);
        }

        static TMP_FontAsset Font(string file)
        {
            string path = "Assets/Settings/" + file + " SDF.asset";
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (font != null) return font;
            font = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>(Pack + "/Fonts/" + file + ".ttf"));
            font.name = file + " SDF";
            AssetDatabase.CreateAsset(font, path);
            font.material.name = file + " Material";
            font.atlasTexture.name = file + " Atlas";
            AssetDatabase.AddObjectToAsset(font.material, font);
            AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
            var set = new System.Text.StringBuilder();
            for (char c = ' '; c <= '~'; c++) set.Append(c);
            for (char c = '\u0D80'; c <= '\u0DFF'; c++) set.Append(c);
            font.TryAddCharacters(set.ToString());
            EditorUtility.SetDirty(font);
            return font;
        }

        /// <summary>Music streams from storage; short sounds stay in memory. Everything is mono and compressed for phones.</summary>
        static void SetUpSounds()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Pack + "/Audio" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                var s = importer.defaultSampleSettings;
                bool music = path.Contains("/Music/");
                var load = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                var format = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
                if (importer.forceToMono && s.loadType == load && s.compressionFormat == format) continue;
                importer.forceToMono = true;
                s.loadType = load;
                s.compressionFormat = format;
                s.quality = 0.5f;
                importer.defaultSampleSettings = s;
                importer.SaveAndReimport();
            }
        }

        static void FillCatalog(TMP_FontAsset font)
        {
            var c = AssetDatabase.LoadAssetAtPath<Catalog>(CatalogPath);
            if (c == null) { c = ScriptableObject.CreateInstance<Catalog>(); AssetDatabase.CreateAsset(c, CatalogPath); }
            c.prefabs = All<GameObject>("t:Prefab", Pack + "/Prefabs");
            c.icons = All<Texture2D>("t:Texture2D", Pack + "/Icons/Models");
            c.sounds = All<AudioClip>("t:AudioClip", Pack + "/Audio");
            c.font = font;
            EditorUtility.SetDirty(c);
        }

        static T[] All<T>(string filter, string folder) where T : Object
        {
            var list = new List<T>();
            foreach (string guid in AssetDatabase.FindAssets(filter, new[] { folder })) list.Add(AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid)));
            return list.ToArray();
        }
    }
}
