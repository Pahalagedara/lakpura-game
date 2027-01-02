using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Lakpura.Sim;
using UnityEngine;

namespace Lakpura
{
    /// <summary>The text tables. Story texts have a key. Texts of the screens are looked up by their English words. Empty translations fall back to English.</summary>
    public static class Texts
    {
        [Serializable] class Entry { public string key = "", en = "", si = "", ta = ""; }
        [Serializable] class Table { public Entry[] entries = new Entry[0]; }

        /// <summary>"en", "si" or "ta".</summary>
        public static string Language { get { return language; } set { language = value; known.Clear(); } }
        static string language = "en";
        static Dictionary<string, Entry> byKey, byEnglish;
        static readonly List<KeyValuePair<Regex, Entry>> patterns = new List<KeyValuePair<Regex, Entry>>(); // texts with {0} in them, the most exact first
        static readonly Dictionary<string, string> known = new Dictionary<string, string>(); // what Ui has worked out before
        static readonly Regex price = new Regex(@"^\+?\d+[FWG]( \d+[FWG])*$"), counted = new Regex(@"^(\d+) ([^\d,]+)$"), list = new Regex(@"^\d+ [^\d,]+(, \d+ [^\d,]+)+$");

        /// <summary>Sinhala letters join and change places, which only the advanced text generator can draw.</summary>
        public static bool NeedsShaping(string s)
        {
            if (language != "en") return true;
            foreach (char c in s) if (c >= '\u0B80' && c <= '\u0DFF') return true;
            return false;
        }

        public static void LoadLanguage()
        {
            string device = System.Globalization.CultureInfo.CurrentCulture.TwoLetterISOLanguageName;
            Language = PlayerPrefs.GetString("language", device == "si" ? "si" : "en");
        }

        public static void SaveLanguage(string to) { Language = to; PlayerPrefs.SetString("language", to); PlayerPrefs.Save(); }

        static void Load()
        {
            byKey = new Dictionary<string, Entry>();
            byEnglish = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            patterns.Clear();
            foreach (var file in Resources.LoadAll<TextAsset>("Text"))
                foreach (var e in JsonUtility.FromJson<Table>(file.text).entries)
                {
                    if (!string.IsNullOrEmpty(e.key)) { byKey.Add(e.key, e); continue; }
                    byEnglish.Add(e.en, e);
                    if (e.en.Contains("{0}")) patterns.Add(new KeyValuePair<Regex, Entry>(new Regex("^" + Regex.Replace(Regex.Escape(e.en), @"\\\{\d}", "(.+?)") + "$"), e));
                }
            patterns.Sort((a, b) => b.Value.en.Length.CompareTo(a.Value.en.Length));
        }

        static string In(Entry e) { string s = language == "si" ? e.si : language == "ta" ? e.ta : e.en; return string.IsNullOrEmpty(s) ? e.en : s; }

        /// <summary>A button, name or message in the player's language. It also finds the pieces of a put-together one, such as "Needs the Kingdom Age".</summary>
        public static string Ui(string english)
        {
            if (language == "en" || string.IsNullOrEmpty(english)) return english;
            if (byKey == null) Load();
            if (known.TryGetValue(english, out string s)) return s;
            if (known.Count > 1000) known.Clear(); // numbers make many of them
            return known[english] = Translate(english);
        }

        /// <summary>Whether a text of the screens is in the table, for the tests.</summary>
        public static bool HasUi(string english) { if (byKey == null) Load(); return byEnglish.ContainsKey(english); }

        static string Translate(string s)
        {
            if (byEnglish.TryGetValue(s, out var e)) return In(e);
            if (s.Contains("\n")) return string.Join("\n", Array.ConvertAll(s.Split('\n'), Ui));
            if (price.IsMatch(s)) return language == "si" ? s.Replace("F", "ආ").Replace("W", "දැ").Replace("G", "ර") : s;
            if (list.IsMatch(s)) return string.Join(", ", Array.ConvertAll(s.Split(new[] { ", " }, StringSplitOptions.None), Ui));
            var m = counted.Match(s);
            if (m.Success && byEnglish.TryGetValue(m.Groups[2].Value, out e)) return In(e) + " " + m.Groups[1].Value;
            foreach (var p in patterns)
            {
                m = p.Key.Match(s);
                if (!m.Success) continue;
                string made = In(p.Value);
                for (int i = 1; i < m.Groups.Count; i++) made = made.Replace("{" + (i - 1) + "}", Ui(m.Groups[i].Value));
                return made;
            }
            return s; // a number, or a story text that is in the right language already
        }

        public static bool Has(string key) { if (byKey == null) Load(); return key != null && byKey.ContainsKey(key); }

        public static string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            if (!Has(key)) return key; // shows up on screen, so a missing text is easy to spot
            return In(byKey[key]);
        }
    }

    /// <summary>Mission files, the mission being played and what the campaign remembers.</summary>
    public static class Story
    {
        /// <summary>In playing order. Add a chapter here once its file exists.</summary>
        public static readonly string[] Chapters = { "chapter1", "chapter2", "chapter3", "chapter4", "chapter5", "chapter6_ruhuna", "chapter6", "chapter7" };

        /// <summary>What the player sees: chapter 6 has two parts.</summary>
        static readonly string[] Numbers = { "1", "2", "3", "4", "5", "6.1", "6.2", "7" };
        public static string Number(int chapter) { return Numbers[chapter]; }

        /// <summary>The tutorial. Lessons are never saved halfway, so they leave a saved chapter alone.</summary>
        public static readonly string[] Lessons = { "lesson1", "lesson2", "lesson3" };
        public static bool IsLesson(MissionDef m) { return m != null && Array.IndexOf(Lessons, m.id) >= 0; }

        /// <summary>Nothing has been played yet.</summary>
        public static bool NewPlayer { get { return !HasSave && LoadCampaign().finished.Count == 0; } }

        [Serializable] class Campaign { public List<string> finished = new List<string>(); public SaveData.Pair[] flags = new SaveData.Pair[0]; }

        static string SavePath { get { return Path.Combine(Application.persistentDataPath, "mission.json"); } }
        static string CampaignPath { get { return Path.Combine(Application.persistentDataPath, "campaign.json"); } }

        public static MissionDef Mission(string id)
        {
            var file = Resources.Load<TextAsset>("Missions/" + id);
            if (file == null) throw new ArgumentException("No mission file called " + id);
            return JsonUtility.FromJson<MissionDef>(file.text);
        }

        /// <summary>The chapter or lesson that follows, or null after the last one.</summary>
        public static string After(string id)
        {
            var list = Array.IndexOf(Lessons, id) >= 0 ? Lessons : Chapters;
            int i = Array.IndexOf(list, id);
            return i >= 0 && i + 1 < list.Length ? list[i + 1] : null;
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

        public static bool Unlocked(int chapter) { return Unlocked(chapter, LoadCampaign().finished); }

        /// <summary>After the one before it, or when it was won already, before a newer part was put in front of it.</summary>
        public static bool Unlocked(int chapter, List<string> finished) { return chapter == 0 || finished.Contains(Chapters[chapter]) || finished.Contains(Chapters[chapter - 1]); }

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
            bool lesson = IsLesson(run.Def);
            if (!lesson) c.flags = SaveData.Pack(run.Flags);
            Write(CampaignPath, JsonUtility.ToJson(c));
            if (!lesson) DeleteSave();
        }

        public static void Save(Simulation sim) { if (!IsLesson(sim.Mission.Def)) Write(SavePath, JsonUtility.ToJson(sim.Save())); }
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

        // Four Kingdoms has a file of its own, so that it never touches the story
        static string RealmPath { get { return Path.Combine(Application.persistentDataPath, "realm.json"); } }
        public static bool HasRealm { get { return File.Exists(RealmPath); } }
        public static void SaveRealm(Simulation sim) { Write(RealmPath, JsonUtility.ToJson(sim.Save())); }
        public static void DeleteRealm() { try { File.Delete(RealmPath); } catch (IOException e) { Debug.LogWarning(e.Message); } }

        /// <summary>The saved game of Four Kingdoms, or null.</summary>
        public static Simulation ResumeRealm()
        {
            var s = Read<SaveData>(RealmPath);
            if (s == null) return null;
            try { return Simulation.Load(s, null); }
            catch (Exception e) { Debug.LogWarning("The saved game can't be loaded: " + e.Message); return null; }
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
