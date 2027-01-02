using System;
using Lakpura.Sim;
using UnityEngine;
using UnityEngine.UI;
using Text = TMPro.TextMeshProUGUI;

namespace Lakpura
{
    /// <summary>Four Kingdoms: the other kings, what they think of the player, and gifts, peace and trade.</summary>
    public class KingdomsUi
    {
        enum Choosing { Nothing, Gift, Give, Want, Break }

        class Row
        {
            public int King;
            public RawImage Flag;
            public Text Name, Bond;
            public Image Fill;
            public readonly Button[] Buttons = new Button[4];
            public readonly Text[] Labels = new Text[4];
            public readonly Action[] Clicks = new Action[4];
        }

        static readonly string[] BondNames = { "At war", "Peace", "Trade partner", "Friend", "Brother kingdom" };
        static readonly Color[] BondColors = { new Color(1f, 0.5f, 0.4f), UiKit.Muted, new Color(1f, 0.8f, 0.35f), new Color(0.6f, 0.9f, 0.45f), new Color(0.55f, 0.85f, 1f) };
        static readonly string[] Kinds = { "food", "wood", "gold" };
        const float Width = 860, RowHeight = 124, BarWidth = 224;

        readonly GameRoot root;
        readonly Image panel;
        readonly Row[] rows = new Row[3];
        readonly Text answer;
        Choosing choosing;
        int king;     // whose buttons show a choice
        ResKind give;

        public bool Open { get { return panel.gameObject.activeSelf; } }

        public KingdomsUi(GameRoot root, Transform parent)
        {
            this.root = root;
            panel = UiKit.Box(parent, "Kingdoms panel", new Color(0.13f, 0.10f, 0.08f, 0.96f));
            UiKit.Place(panel, 0.5f, 0.5f, 0, -10, Width, 520);
            UiKit.Place(UiKit.Label(panel.transform, "The other kingdoms", 30, TextAnchor.MiddleCenter, UiKit.Accent, true), 0.5f, 1, 0, -12, 500, 44);
            UiKit.Place(UiKit.MakeButton(panel.transform, "X", 22, UiKit.Button, () => Show(false)), 1, 1, -6, -4, 110, 62);
            for (int i = 0; i < 3; i++) rows[i] = MakeRow(i);
            answer = UiKit.Label(panel.transform, "", 19, TextAnchor.MiddleCenter, UiKit.Ink);
            UiKit.Place(answer, 0.5f, 0, 0, 8, Width - 32, 36);
            panel.gameObject.SetActive(false);
        }

        Row MakeRow(int i)
        {
            var r = new Row { King = Simulation.Rulers[i + 1] };
            var back = UiKit.Box(panel.transform, "Kingdom", new Color(0.24f, 0.18f, 0.13f, 1f));
            UiKit.Place(back, 0.5f, 1, 0, -70 - i * (RowHeight + 8), Width - 24, RowHeight);
            r.Flag = UiKit.Picture(back.transform, null);
            UiKit.Place(r.Flag, 0, 0.5f, 6, 0, 104, 104);
            r.Name = UiKit.Label(back.transform, "", 26, TextAnchor.MiddleLeft, UiKit.Ink, true);
            UiKit.Place(r.Name, 0, 1, 120, -12, BarWidth, 36);
            r.Bond = UiKit.Label(back.transform, "", 20, TextAnchor.MiddleLeft, UiKit.Muted, true);
            UiKit.Place(r.Bond, 0, 1, 120, -48, BarWidth, 30);
            var bar = UiKit.Box(back.transform, "Trust", new Color(0, 0, 0, 0.5f), false);
            UiKit.Place(bar, 0, 1, 120, -88, BarWidth, 14);
            r.Fill = UiKit.Box(bar.transform, "Fill", UiKit.Accent, false);
            for (int k = 0; k < 4; k++)
            {
                int n = k;
                r.Buttons[k] = UiKit.MakeButton(back.transform, "Back", 18, UiKit.Button, () => r.Clicks[n]());
                r.Labels[k] = r.Buttons[k].GetComponentInChildren<Text>();
                UiKit.Place(r.Buttons[k], 1, 0.5f, -10 - (3 - k) * 118, 0, 112, 84);
            }
            return r;
        }

        public void Show(bool on)
        {
            panel.gameObject.SetActive(on);
            choosing = Choosing.Nothing;
            if (!on) return;
            Say("Gifts, trade and time make friends. Each king likes different gifts");
            Update();
        }

        void Say(string s) { Set(answer, s); }
        static void Set(Text t, string s) { s = Texts.Ui(s); if (t.text != s) t.text = s; }

        void Choose(Choosing what, int who) { choosing = what; king = who; Update(); }

        /// <summary>Shows what a king answered, and goes back to the first buttons.</summary>
        void Done(string no, string yes) { Say(no ?? yes); Choose(Choosing.Nothing, 0); }

        public void Update()
        {
            if (!Open) return;
            var sim = root.Sim;
            foreach (var r in rows)
            {
                var p = sim.Players[r.King];
                r.Flag.transform.parent.gameObject.SetActive(p.Name.Length > 0);
                if (p.Name.Length == 0) continue;
                var bond = sim.BondWith(r.King, 0);
                float trust = p.Fallen ? 0 : sim.Feeling(r.King, 0);
                r.Flag.texture = Catalog.Get.FlagIcon(p.Name, r.King);
                r.Flag.color = p.Fallen ? new Color(1, 1, 1, 0.3f) : Color.white;
                Set(r.Name, p.Name);
                Set(r.Bond, p.Fallen ? "Fallen" : BondNames[(int)bond]);
                r.Bond.color = p.Fallen ? UiKit.Muted : BondColors[(int)bond];
                r.Fill.color = r.Bond.color;
                UiKit.Place(r.Fill, 0, 0.5f, 0, 0, BarWidth * trust / 100f, 14);
                for (int i = 0; i < 4; i++) r.Buttons[i].gameObject.SetActive(false);
                if (!p.Fallen) SetButtons(r, sim, p.Name, bond);
            }
        }

        void SetButtons(Row r, Simulation sim, string name, Bond bond)
        {
            int k = r.King;
            var now = king == k ? choosing : Choosing.Nothing;
            if (now != Choosing.Nothing) Put(r, 3, "Back", UiKit.Button, () => Choose(Choosing.Nothing, 0));
            switch (now)
            {
                case Choosing.Nothing:
                    if (bond >= Bond.Friend) Put(r, 0, "Ask for help", UiKit.Good, () =>
                    {
                        int foe;
                        string no = sim.CmdAskHelp(0, k, out foe);
                        Done(no, foe < 0 ? name + " sends soldiers to protect you" : name + " sends soldiers against " + sim.Players[foe].Name);
                    });
                    Put(r, 1, "Send a gift", UiKit.Button, () => Choose(Choosing.Gift, k));
                    Put(r, 2, "Trade", bond >= Bond.Trade ? UiKit.Button : new Color(0.2f, 0.16f, 0.13f), () =>
                    {
                        if (sim.BondWith(k, 0) >= Bond.Trade) Choose(Choosing.Give, k); else Say("They only trade with partners. Win their trust first");
                    });
                    if (bond == Bond.War) Put(r, 3, "Ask for peace", UiKit.Good, () => Done(sim.CmdAskPeace(0, k), name + " agrees to peace"));
                    else Put(r, 3, "Break the peace", UiKit.Bad, () => { Say("The other kings will trust you less"); Choose(Choosing.Break, k); });
                    break;
                case Choosing.Break:
                    Put(r, 2, "Yes, war", UiKit.Bad, () => { sim.CmdBreakPeace(0, k); Done(null, "You broke the peace with " + name); });
                    break;
                default:
                    for (int i = 0; i < 3; i++)
                    {
                        var kind = (ResKind)i;
                        if (now == Choosing.Gift) Put(r, i, "Give " + Defs.GiftSize + " " + Kinds[i], Ready(sim, kind), () => Done(sim.CmdGift(0, k, kind), name + " thanks you for the gift"));
                        else if (now == Choosing.Give) Put(r, i, "Give " + Defs.GiftSize + " " + Kinds[i], Ready(sim, kind), () => { give = kind; Choose(Choosing.Want, k); });
                        else if (kind != give)
                        {
                            int back = sim.TradePays(k, 0);
                            Put(r, i, "Get " + back + " " + Kinds[i], UiKit.Good, () => Done(sim.CmdTrade(0, k, give, kind), "You gave " + Defs.GiftSize + " " + Kinds[(int)give] + " and got " + back + " " + Kinds[(int)kind]));
                        }
                    }
                    break;
            }
        }

        static Color Ready(Simulation sim, ResKind kind) { return sim.Players[0].Get(kind) >= Defs.GiftSize ? UiKit.Button : new Color(0.2f, 0.16f, 0.13f); }

        static void Put(Row r, int at, string name, Color color, Action click)
        {
            r.Buttons[at].gameObject.SetActive(true);
            r.Buttons[at].targetGraphic.color = color;
            Set(r.Labels[at], name);
            r.Clicks[at] = click;
        }
    }
}
