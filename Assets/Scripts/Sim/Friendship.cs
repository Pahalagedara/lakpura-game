using System;

namespace Lakpura.Sim
{
    /// <summary>How two kingdoms stand to each other. Saved nowhere: it follows from peace and from how the king feels.</summary>
    public enum Bond { War, Peace, Trade, Friend, Brother }

    // How the computer kings of Four Kingdoms feel about the others, and what a ruler can ask of them
    public partial class Simulation
    {
        /// <summary>What a king thinks of another ruler, from 0 to 100, by [king * Owners + other].</summary>
        readonly float[] feeling = new float[Owners * Owners];
        enum Errand { Gift, Ask, Trade, Help }
        readonly float[] waits = new float[Owners * 4]; // the time when a king next receives the player's messenger

        /// <summary>The place in 'waits'. Help came later, so it stands behind the others: older saves stay right.</summary>
        static int At(int king, Errand what) { return what == Errand.Help ? Owners * 3 + king : king * 3 + (int)what; }

        public float Feeling(int king, int other) { return feeling[king * Owners + other]; }
        bool Rules(int owner) { return Realm && Players[owner].Name.Length > 0 && !Players[owner].Fallen; }
        KingStyle StyleOf(int king) { return Defs.Kingdoms.Find(k => k.Name == Players[king].Name).Style; }

        public Bond BondWith(int king, int other)
        {
            if (Hostile(king, other)) return Bond.War;
            float f = Feeling(king, other);
            return f >= Defs.BrotherFeeling ? Bond.Brother : f >= Defs.FriendFeeling ? Bond.Friend : f >= Defs.TradeFeeling ? Bond.Trade : Bond.Peace;
        }

        internal void Feel(int king, int other, float change)
        {
            int i = king * Owners + other;
            feeling[i] = Math.Max(0f, Math.Min(100f, feeling[i] + change));
        }

        void FirstFeelings(Difficulty difficulty)
        {
            foreach (int k in Rulers)
                if (Rules(k)) foreach (int o in Rulers) if (o != k) feeling[k * Owners + o] = StyleOf(k).Trust + (difficulty == Difficulty.Easy ? 8 : difficulty == Difficulty.Hard ? -8 : 0);
        }

        int Soldiers(int owner) { int n = 0; foreach (var u in Units) if (!u.Dead && u.Owner == owner && u.IsMilitary) n++; return n; }

        // ---------------------------------------------------------------- What the player can do. Each returns null, or why not

        string Send(Errand what, int king, float wait)
        {
            if (!Rules(king)) return "That kingdom has fallen";
            if (Time < waits[At(king, what)]) return "Your messenger is still on the way";
            waits[At(king, what)] = Time + wait;
            return null;
        }

        /// <summary>Gives a king 100 of something. Each likes some things more than others.</summary>
        public string CmdGift(int owner, int king, ResKind kind)
        {
            if (Players[owner].Get(kind) < Defs.GiftSize) return "Not enough resources";
            string no = Send(Errand.Gift, king, Defs.GiftWait);
            if (no != null) return no;
            Players[owner].Stock[(int)kind] -= Defs.GiftSize;
            Players[king].Stock[(int)kind] += Defs.GiftSize;
            Feel(king, owner, StyleOf(king).Gifts[(int)kind]);
            foreach (int k in Rulers) if (k != owner && k != king && Rules(k) && Hostile(k, king)) Feel(k, owner, -Defs.JealousOfGift);
            return null;
        }

        /// <summary>A king agrees when he trusts the one who asks. Some also count the soldiers.</summary>
        public string CmdAskPeace(int owner, int king)
        {
            string no = Send(Errand.Ask, king, Defs.AskWait);
            if (no != null) return no;
            var style = StyleOf(king);
            float strong = Math.Min(1f, Soldiers(owner) / (Soldiers(king) + 1f));
            if (Feeling(king, owner) + style.Respect * strong < Defs.PeaceFeeling)
                return style.Respect > 0 && strong < 0.9f ? "They respect a strong army. Train more soldiers, or send gifts" : "They don't trust you yet. Send gifts first";
            Feel(king, owner, Math.Max(0f, Defs.PeaceBegins - Feeling(king, owner)));
            SetPeace(king, owner, true);
            return null;
        }

        /// <summary>Everybody hears of a broken promise.</summary>
        public void CmdBreakPeace(int owner, int king)
        {
            if (!Rules(king) || Hostile(owner, king)) return;
            float shame = BondWith(king, owner) >= Bond.Friend ? 15f : 8f;
            SetPeace(king, owner, false);
            Feel(king, owner, -Math.Max(40f, Feeling(king, owner) - 10f));
            foreach (int k in Rulers) if (k != owner && k != king && Rules(k)) Feel(k, owner, -shame);
        }

        /// <summary>What comes back for 100 of something else. Friends pay better.</summary>
        public int TradePays(int king, int owner)
        {
            var bond = BondWith(king, owner);
            return StyleOf(king).Pays + (bond == Bond.Brother ? 15 : bond == Bond.Friend ? 8 : 0);
        }

        public string CmdTrade(int owner, int king, ResKind give, ResKind want)
        {
            if (!Rules(king)) return "That kingdom has fallen";
            if (BondWith(king, owner) < Bond.Trade) return "They only trade with partners. Win their trust first";
            if (Players[owner].Get(give) < Defs.GiftSize) return "Not enough resources";
            int back = TradePays(king, owner);
            if (Players[king].Get(want) < back) return "They don't have enough of that";
            string no = Send(Errand.Trade, king, Defs.TradeWait);
            if (no != null) return no;
            Players[owner].Stock[(int)give] -= Defs.GiftSize; Players[king].Stock[(int)give] += Defs.GiftSize;
            Players[king].Stock[(int)want] -= back; Players[owner].Stock[(int)want] += back;
            Feel(king, owner, Defs.TradeTrust);
            return null;
        }

        /// <summary>
        /// A friend sends soldiers: to the player's town when an enemy of both is there, and otherwise against an enemy of both.
        /// 'foe' is that enemy, or -1 when they come to protect.
        /// </summary>
        public string CmdAskHelp(int owner, int king, out int foe)
        {
            foe = -1;
            if (!Rules(king)) return "That kingdom has fallen";
            if (BondWith(king, owner) < Bond.Friend) return "Only friends send soldiers";
            if (Time < waits[At(king, Errand.Help)]) return "Their soldiers need a rest first";
            var ai = AIs.Find(a => a.Owner == king);
            if (ai == null) return "They need their soldiers at home";
            var threat = Threat(owner, king);
            if (threat == null)
            {
                var mine = Buildings.Find(b => !b.Dead && b.Owner == owner && b.Type == BuildingType.Palace);
                float best = float.MaxValue;
                foreach (var b in Buildings)
                {
                    if (b.Dead || b.Type != BuildingType.Palace || !Hostile(owner, b.Owner) || !Hostile(king, b.Owner)) continue;
                    float d = mine == null ? 0 : Dist(b, mine);
                    if (d < best) { best = d; foe = b.Owner; }
                }
                if (foe < 0) return "They are not at war with your enemies";
            }
            if (!ai.Help(threat, foe, BondWith(king, owner) == Bond.Brother ? 0.75f : 0.5f)) return "They need their soldiers at home";
            waits[At(king, Errand.Help)] = Time + Defs.HelpWait;
            Feel(king, owner, -Defs.HelpCosts);
            return null;
        }

        /// <summary>A soldier in the town of 'owner' who is an enemy of both.</summary>
        internal Unit Threat(int owner, int friend)
        {
            foreach (var u in Units)
            {
                if (u.Dead || !u.IsMilitary || !Hostile(owner, u.Owner) || !Hostile(friend, u.Owner)) continue;
                foreach (var b in Buildings) if (!b.Dead && b.Owner == owner && !b.IsBarrier && Dist(u, b) < 9f) return u;
            }
            return null;
        }

        /// <summary>A brother kingdom doesn't wait to be asked when the player's town is attacked.</summary>
        void BrothersCome()
        {
            foreach (var ai in AIs)
            {
                int k = ai.Owner;
                if (!Rules(k) || !Rules(0) || BondWith(k, 0) != Bond.Brother || Time < waits[At(k, Errand.Help)]) continue;
                var threat = Threat(0, k);
                if (threat == null || !ai.Help(threat, -1, 0.75f)) continue;
                waits[At(k, Errand.Help)] = Time + Defs.HelpWait;
                EmitFor(k, EventKind.FriendComes);
            }
        }

        // ---------------------------------------------------------------- As time goes by

        /// <summary>Somebody of a kingdom was killed, or a building destroyed. The victims remember, and their other enemies are glad.</summary>
        void Remember(Entity lost, int by)
        {
            if (!Realm || by < 0 || by == lost.Owner || !Rules(lost.Owner) || !Rules(by)) return;
            var u = lost as Unit;
            Feel(lost.Owner, by, u == null ? -4f : u.IsMilitary ? -0.5f : -2f);
            foreach (int k in Rulers) if (k != by && k != lost.Owner && Rules(k) && !Hostile(k, by) && Hostile(k, lost.Owner)) Feel(k, by, u == null ? 1f : 0.3f);
        }

        void StepFriendship(float dt)
        {
            if (!Realm || (int)(Time / 5f) == (int)((Time - dt) / 5f)) return; // every 5 seconds
            BrothersCome();
            foreach (int k in Rulers)
            {
                if (!Rules(k)) continue;
                foreach (int o in Rulers)
                {
                    if (o == k || !Rules(o)) continue;
                    if (Hostile(k, o)) { if (Feeling(k, o) < 25f) Feel(k, o, 0.1f); continue; }
                    if (Feeling(k, o) < 65f + 0.2f * Beauty(o)) Feel(k, o, 0.35f + 0.003f * Beauty(o)); // more than that takes gifts and trade
                    foreach (int x in Rulers)
                    {
                        if (x == k || x == o || !Rules(x) || !Hostile(k, x)) continue;
                        if (Hostile(o, x)) Feel(k, o, 0.1f);
                        else if (BondWith(x, o) >= Bond.Friend) Feel(k, o, -0.6f); // a friend of the enemy
                    }
                    if (Feeling(k, o) >= Defs.WarFeeling) continue;
                    SetPeace(k, o, false);
                    EmitFor(k, EventKind.PeaceBroken);
                }
            }
        }

        /// <summary>When peace begins, the soldiers stop, and those of computer kings go home.</summary>
        void CallOff(int a, int b)
        {
            foreach (var u in Units)
            {
                if (u.Dead || (u.Owner != a && u.Owner != b)) continue;
                var target = Get(u.TargetId);
                if (u.Order == Order.Attack && target != null && target.Owner == (u.Owner == a ? b : a)) Halt(u);
            }
            foreach (var ai in AIs) if (ai.Owner == a || ai.Owner == b) ai.ComeHome();
        }
    }
}
