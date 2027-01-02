using System;
using UnityEngine;
using UnityEngine.UI;
using Text = TMPro.TextMeshProUGUI;

namespace Lakpura
{
    /// <summary>The story page: Sri Lanka with the chapters where they happened, and what is known about the chosen one.</summary>
    public class StoryMap
    {
        public const float Width = 1180, Height = 660; // the painted map fills the page
        const float Side = 470, Scale = 140f;          // size of a degree
        static readonly Vector2 Middle = new Vector2(-262, 0);

        static readonly Color Dark = new Color(0.20f, 0.16f, 0.13f, 1f), Locked = new Color(0.42f, 0.40f, 0.38f, 1f);

        public readonly Image Page;
        readonly IslandGraphic island;
        readonly IslandDef.Place[] places;
        readonly Button[] pins;
        readonly Image[] rims;
        readonly Button play;
        readonly Text title, date, tag, place, today, history, note;
        int chosen, saved = -1;

        public StoryMap(Transform parent, Action back, Action<string> start)
        {
            var def = IslandDef.Get;
            places = Array.ConvertAll(Story.Chapters, id => Array.Find(def.chapters, p => p.id == id));
            Page = UiKit.Box(parent, "Story page", UiKit.Panel);
            UiKit.Place(Page, 0.5f, 0.5f, 0, 0, Width + 20, Height + 20);

            var map = UiKit.Picture(Page.transform, Resources.Load<Texture2D>("Island/map")); // made by Lakpura > Paint Story Map
            UiKit.Place(map, 0.5f, 0.5f, 0, 0, Width, Height);
            island = UiKit.Group(map.transform, "Island").gameObject.AddComponent<IslandGraphic>();
            island.raycastTarget = false;
            UiKit.Place(island, 0.5f, 0.5f, 0, 0, Width, Height);

            foreach (var t in def.towns)
            {
                var at = OnMap(t.lon, t.lat);
                UiKit.Place(UiKit.Disc(island.transform, t.name, UiKit.Ink), 0.5f, 0.5f, at.x, at.y, 9, 9);
                float wide = Texts.Ui(t.name).Length * 9 + 16;
                var tile = UiKit.Box(island.transform, t.name + " name", new Color(0.13f, 0.10f, 0.08f, 0.78f), false);
                UiKit.Place(tile, 0.5f, 0.5f, at.x + (t.up > 0 ? 0 : (t.left ? -1 : 1) * (wide * 0.5f + 8)), at.y + t.up, wide, 24);
                UiKit.Fill(UiKit.Label(tile.transform, t.name, 16, TextAnchor.MiddleCenter, UiKit.Ink, true));
            }

            pins = new Button[places.Length];
            rims = new Image[places.Length];
            for (int i = 0; i < places.Length; i++)
            {
                int k = i;
                var at = PinAt(places[i]);
                rims[i] = UiKit.Disc(island.transform, "Rim", UiKit.Ink);
                UiKit.Place(rims[i], 0.5f, 0.5f, at.x, at.y, 76, 76);
                pins[i] = UiKit.MakeButton(island.transform, Story.Number(i), Story.Number(i).Length > 1 ? 25 : 32, UiKit.Button, () => Choose(k));
                var face = (Image)pins[i].targetGraphic;
                face.sprite = rims[i].sprite;
                face.type = Image.Type.Simple;
                UiKit.Place(pins[i], 0.5f, 0.5f, at.x, at.y, 66, 66);
            }

            UiKit.Place(UiKit.MakeButton(Page.transform, "Back", 20, Dark, back), 0, 1, 24, -24, 110, 68);

            var board = UiKit.Box(Page.transform, "About", new Color(0.13f, 0.10f, 0.08f, 0.93f));
            UiKit.Place(board, 1, 0.5f, -24, 0, Side + 40, 632);
            var side = UiKit.Group(board.transform, "Text");
            UiKit.Place(side, 0.5f, 0.5f, 0, 0, Side, 600);
            float y = -4;
            title = Row(side, 34, UiKit.Accent, true, ref y, 48);
            var tagBox = UiKit.Box(side, "Tag", UiKit.Accent, false);
            UiKit.Place(tagBox, 0, 1, 0, y, 116, 30);
            tag = UiKit.Label(tagBox.transform, "", 17, TextAnchor.MiddleCenter, new Color(0.12f, 0.08f, 0.05f), true);
            UiKit.Fill(tag);
            date = UiKit.Label(side, "", 18, TextAnchor.MiddleLeft, UiKit.Muted);
            UiKit.Place(date, 0, 1, 130, y, Side - 130, 30);
            y -= 54;
            place = Row(side, 25, UiKit.Ink, true, ref y, 34);
            today = Row(side, 18, UiKit.Accent, false, ref y, 52);
            history = Row(side, 20, UiKit.Ink, false, ref y, 220);
            note = UiKit.Label(side, "", 17, TextAnchor.MiddleCenter, UiKit.Muted);
            UiKit.Place(note, 0.5f, 0, 0, 92, Side, 28);
            play = UiKit.MakeButton(side, "Play", 28, UiKit.Good, () => start(Story.Chapters[chosen]));
            UiKit.Place(play, 0.5f, 0, 0, 8, Side, 78);
        }

        static Text Row(Transform side, int size, Color color, bool bold, ref float y, float height)
        {
            var t = UiKit.Label(side, "", size, TextAnchor.UpperLeft, color, bold);
            UiKit.Place(t, 0, 1, 0, y, Side, height);
            y -= height;
            return t;
        }

        /// <summary>A place on the page, measured from its middle.</summary>
        public static Vector2 OnMap(float lon, float lat) { return Middle + IslandDef.Flat(lon, lat) * Scale; }

        static Vector2 PinAt(IslandDef.Place p) { return OnMap(p.lon, p.lat) + new Vector2(p.dx, p.dy); }

        static bool Open(int i) { return Application.isEditor || Story.Unlocked(i); } // all open in the editor, for testing

        /// <summary>Called when the menu opens. Chooses the saved chapter, or the next one to play.</summary>
        public void Refresh(int savedChapter)
        {
            saved = savedChapter;
            int next = 0;
            while (next < places.Length - 1 && Story.Finished(next)) next++;
            Choose(saved >= 0 ? saved : next);
        }

        void Choose(int i)
        {
            chosen = i;
            island.Marks.Clear();
            for (int k = 0; k < places.Length; k++)
            {
                var p = places[k];
                var color = Story.Finished(k) ? UiKit.Good : Open(k) ? UiKit.Accent : Locked;
                ((Image)pins[k].targetGraphic).color = Story.Finished(k) ? UiKit.Good : Open(k) ? UiKit.Button : Locked;
                rims[k].color = k == i ? UiKit.Ink : new Color(0.16f, 0.11f, 0.07f, 1f);
                island.Marks.Add(new IslandGraphic.Mark
                {
                    At = OnMap(p.lon, p.lat), Button = PinAt(p), Reached = Open(k),
                    Radius = p.km / IslandDef.KmPerDegree * Scale, Color = color
                });
            }
            island.SetVerticesDirty();

            var m = Story.Mission(Story.Chapters[i]);
            title.text = Story.Number(i) + ". " + Texts.Get(m.title);
            tag.text = Texts.Get(m.tag);
            date.text = Texts.Get(m.date);
            place.text = Texts.Get(places[i].key + ".place");
            today.text = Texts.Get(places[i].key + ".today");
            history.text = Texts.Get(places[i].key + ".history");
            play.interactable = Open(i);
            note.text = Texts.Ui(!Open(i) ? "Finish chapter " + Story.Number(i - 1) + " first" : saved >= 0 ? "This starts from the beginning and replaces your saved game" : "");
        }
    }
}
