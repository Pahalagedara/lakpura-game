using System;
using System.Collections.Generic;
using System.IO;
using Lakpura.Sim;
using UnityEngine;

namespace Lakpura
{
    /// <summary>The text table. Empty translations fall back to English.</summary>
    public static class Texts
    {
        [Serializable] class Entry { public string key = "", en = "", si = "", ta = ""; }
        [Serializable] class Table { public Entry[] entries = new Entry[0]; }

        /// <summary>"en", "si" or "ta".</summary>
        public static string Language = "en";
        static Dictionary<string, Entry> byKey;

        static void Load()
        {
            byKey = new Dictionary<string, Entry>();
            foreach (var file in Resources.LoadAll<TextAsset>("Text"))
                foreach (var e in JsonUtility.FromJson<Table>(file.text).entries) byKey.Add(e.key, e);
        }

        public static bool Has(string key) { if (byKey == null) Load(); return key != null && byKey.ContainsKey(key); }

        public static string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            if (!Has(key)) return key; // shows up on screen, so a missing text is easy to spot
            var e = byKey[key];
            string s = Language == "si" ? e.si : Language == "ta" ? e.ta : e.en;
            return string.IsNullOrEmpty(s) ? e.en : s;
        }
    }

    /// <summary>Mission files, the mission being played and what the campaign remembers.</summary>
    public static class Story
    {
        /// <summary>In playing order. Add a chapter here once its file exists.</summary>
        public static readonly string[] Chapters = { "chapter1", "chapter2", "chapter3", "chapter4", "chapter5", "chapter6" };

        [Serializable] class Campaign { public List<string> finished = new List<string>(); public SaveData.Pair[] flags = new SaveData.Pair[0]; }

        static string SavePath { get { return Path.Combine(Application.persistentDataPath, "mission.json"); } }
        static string CampaignPath { get { return Path.Combine(Application.persistentDataPath, "campaign.json"); } }

        public static MissionDef Mission(string id)
        {
            var file = Resources.Load<TextAsset>("Missions/" + id);
            if (file == null) throw new ArgumentException("No mission file called " + id);
            return JsonUtility.FromJson<MissionDef>(file.text);
        }

        /// <summary>The chapter that follows, or null after the last one.</summary>
        public static string After(string id)
        {
            int i = Array.IndexOf(Chapters, id);
            return i >= 0 && i + 1 < Chapters.Length ? Chapters[i + 1] : null;
        }

        /// <summary>The chapter a mission belongs to: itself, unless it's one side of a chapter.</summary>
        public static string ChapterOf(MissionDef m) { return string.IsNullOrEmpty(m.chapter) ? m.id : m.chapter; }

        /// <summary>Everything that can be played, with both sides of the chapters that have them.</summary>
        public static List<string> Missions()
        {
            var list = new List<string>();
            foreach (string id in Chapters)
            {
                var m = Mission(id);
                if (m.sides.Length == 0) list.Add(id); else foreach (var s in m.sides) list.Add(s.mission);
            }
            return list;
        }

        /// <summary>Whether a mission, or one side of a chapter, has been won.</summary>
        public static bool Won(string mission) { return LoadCampaign().finished.Contains(mission); }

        static Campaign LoadCampaign() { return Read<Campaign>(CampaignPath) ?? new Campaign(); }

        public static bool Unlocked(int chapter) { return chapter == 0 || LoadCampaign().finished.Contains(Chapters[chapter - 1]); }

        public static bool Finished(int chapter) { return LoadCampaign().finished.Contains(Chapters[chapter]); }

        public static Dictionary<string, int> Flags()
        {
            var d = new Dictionary<string, int>();
            SaveData.Unpack(LoadCampaign().flags, d);
            return d;
        }

        public static void Finish(MissionRunner run)
        {
            var c = LoadCampaign();
            foreach (string id in new[] { run.Def.id, ChapterOf(run.Def) }) if (!c.finished.Contains(id)) c.finished.Add(id);
            c.flags = SaveData.Pack(run.Flags);
            Write(CampaignPath, JsonUtility.ToJson(c));
            DeleteSave();
        }

        public static void Save(Simulation sim) { Write(SavePath, JsonUtility.ToJson(sim.Save())); }
        public static bool HasSave { get { return File.Exists(SavePath); } }
        /// <summary>Number of the saved chapter, counted from 0. -1: none.</summary>
        public static int SavedChapter
        {
            get
            {
                var s = Read<SaveData>(SavePath);
                if (s == null) return -1;
                int i = Array.IndexOf(Chapters, s.mission);
                return i >= 0 || Resources.Load<TextAsset>("Missions/" + s.mission) == null ? i : Array.IndexOf(Chapters, ChapterOf(Mission(s.mission)));
            }
        }
        public static void DeleteSave() { try { File.Delete(SavePath); } catch (IOException e) { Debug.LogWarning(e.Message); } }

        /// <summary>The saved mission, or null if there is none or it can't be read any more.</summary>
        public static Simulation Resume()
        {
            var s = Read<SaveData>(SavePath);
            if (s == null) return null;
            try { return Simulation.Load(s, Mission(s.mission)); }
            catch (Exception e) { Debug.LogWarning("The saved mission can't be loaded: " + e.Message); return null; }
        }

        static T Read<T>(string path) where T : class
        {
            try { return File.Exists(path) ? JsonUtility.FromJson<T>(File.ReadAllText(path)) : null; }
            catch (Exception e) { Debug.LogWarning("Can't read " + path + ": " + e.Message); return null; }
        }

        // Writes beside the old file first, so a crash halfway never leaves half a save
        static void Write(string path, string text)
        {
            try
            {
                File.WriteAllText(path + ".new", text);
                if (File.Exists(path)) File.Delete(path);
                File.Move(path + ".new", path);
            }
            catch (IOException e) { Debug.LogWarning("Can't save: " + e.Message); }
        }
    }
}
