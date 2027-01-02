using System;
using System.Collections.Generic;

namespace Lakpura.Sim
{
    /// <summary>What a villager can suffer from. Nobody ever dies of it.</summary>
    public enum Ill { None, Fever, Bite }

    // Four Kingdoms has day and night. After dark ghosts frighten the player's people, and now and then somebody has a fever
    // or is bitten by a snake. Three healers help: the wedagedara the sick, the yakadura and the monk the frightened.
    // Ghosts are not yakkhas, who are people. They frighten and never hurt.
    public partial class Simulation
    {
        struct Haven { public float X, Z, Range; public Building Place; }
        readonly List<Haven> havens = new List<Haven>(); // where ghosts don't come
        float quietUntil;  // after a ceremony no ghost comes back in that night
        int ghostNight = -1, ghostsCame;
        /// <summary>Off: no ghosts and nobody falls ill, such as when the computer plays for everyone.</summary>
        public bool Troubles = true;

        // ---------------------------------------------------------------- The clock. It follows from the time, so it isn't saved

        /// <summary>The first day is 0.</summary>
        public int Day { get { return Realm ? (int)(Time / Defs.DayLength) : 0; } }

        /// <summary>From 0 in daylight to 1 in the middle of the night.</summary>
        public float Darkness
        {
            get
            {
                if (!Realm) return 0;
                float h = Time / Defs.DayLength - Day;
                return Math.Max(0f, Math.Min(1f, Math.Min((h - Defs.Dusk) / Defs.Twilight, (1f - h) / Defs.Twilight)));
            }
        }

        public bool IsNight { get { return Darkness >= 0.5f; } }
        public bool Quiet { get { return Time < quietUntil; } }

        /// <summary>People who pass by for a moment and aren't saved.</summary>
        static bool Passing(UnitType t) { return t == UnitType.Elder || t == UnitType.Ghost || t == UnitType.Yakadura; }

        void StepNight(float dt)
        {
            if (!Realm) return;
            bool half = Every(0.5f, dt);
            if (half) FindHavens();
            StepCeremonies(dt);
            if (!Troubles || AIs.Exists(a => a.Owner == 0)) return;
            StepGhosts(dt);
            if (half) for (int i = 0; i < Units.Count; i++) if (!Units[i].Dead && Units[i].Owner == 0) Care(Units[i], 0.5f);
            if (Every(Defs.FeverEvery, dt) && Time > Defs.FirstFever) FallIll(Ill.Fever);
            if (Every(Defs.BiteEvery, dt) && Time > Defs.FirstFever) FallIll(Ill.Bite);
        }

        void FindHavens()
        {
            havens.Clear();
            foreach (var b in Buildings)
            {
                if (b.Dead || !b.Done || b.Owner != 0) continue;
                float range = b.Type == BuildingType.Palace ? Defs.PalaceCalm : b.Type == BuildingType.YakaduraHouse ? Defs.YakaduraCalm : b.Type == BuildingType.Dagoba ? Defs.DagobaCalm : 0;
                if (range > 0) havens.Add(new Haven { X = b.X, Z = b.Z, Range = range, Place = b });
            }
            foreach (var u in Units) if (!u.Dead && u.Type == UnitType.Monk && u.Owner == 0) havens.Add(new Haven { X = u.X, Z = u.Z, Range = Defs.MonkRange });
        }

        /// <summary>Near the palace, a yakadura's house, a dagoba or a monk.</summary>
        public bool SafeFromGhosts(float x, float z)
        {
            foreach (var h in havens) if (Dist(x, z, h.X, h.Z) < h.Range) return true;
            return false;
        }

        // ---------------------------------------------------------------- Ghosts

        /// <summary>How many walk about at once. The first night is quiet, and a beautiful city sees fewer.</summary>
        int GhostsTonight() { return Day == 0 || Quiet ? 0 : Math.Max(1, Math.Min(4, 1 + Day) - (int)(Beauty(0) / 45f)); }

        void StepGhosts(float dt)
        {
            bool night = IsNight;
            if (night && ghostNight != Day) { ghostNight = Day; ghostsCame = 0; }
            int here = 0;
            for (int i = 0; i < Units.Count; i++)
            {
                var g = Units[i];
                if (g.Dead || g.Type != UnitType.Ghost) continue;
                if (!night || Quiet || SafeFromGhosts(g.X, g.Z)) { Vanish(g); continue; }
                here++;
                Haunt(g, dt);
            }
            if (!night || !Every(4f, dt)) return;
            int want = GhostsTonight();
            if (here < want && ghostsCame < want * 3) GhostComes();
        }

        static bool Person(Unit u) { return !u.Dead && u.Owner == 0 && !u.Def.Animal && !u.Def.Hero && u.Type != UnitType.Monk; }

        void GhostComes()
        {
            var people = Units.FindAll(u => Person(u) && !SafeFromGhosts(u.X, u.Z));
            if (people.Count == 0) return;
            var victim = people[dice.Next(people.Count)];
            double a = dice.NextDouble() * Math.PI * 2;
            for (int i = 0; i < 12; i++, a += Math.PI / 6)
            {
                float x = victim.X + (float)Math.Cos(a) * Defs.GhostFrom, z = victim.Z + (float)Math.Sin(a) * Defs.GhostFrom;
                if (!Map.InBounds((int)x, (int)z) || SafeFromGhosts(x, z)) continue;
                var g = SpawnUnit(Neutral, UnitType.Ghost, x, z);
                g.GhostTime = Defs.GhostScares;
                if (ghostsCame++ == 0) Emit(EventKind.GhostsCome, g);
                return;
            }
        }

        /// <summary>It floats over trees and water to the nearest person who is out in the dark, and has soon had enough.</summary>
        void Haunt(Unit g, float dt)
        {
            Unit near = null;
            float best = float.MaxValue;
            foreach (var u in Units)
            {
                if (!Person(u) || SafeFromGhosts(u.X, u.Z)) continue;
                float d = Dist(u, g) + (u.Fear > 80f ? 6f : 0f); // rather somebody new
                if (d < best) { best = d; near = u; }
            }
            if (near == null) { Vanish(g); return; }
            float away = Dist(near, g);
            if (away > 0.01f) { g.FaceX = (near.X - g.X) / away; g.FaceZ = (near.Z - g.Z) / away; }
            if (away > 1.2f) { g.X += g.FaceX * g.Def.Speed * dt; g.Z += g.FaceZ * g.Def.Speed * dt; }
            bool scares = false;
            float fear = Defs.GhostFear * (1f - 0.5f * Beauty(0) / 100f) * dt;
            foreach (var u in Units)
                if (Person(u) && Dist(u, g) < Defs.GhostRange && !SafeFromGhosts(u.X, u.Z)) { u.Fear = Math.Min(100f, u.Fear + fear); scares = true; }
            if (scares && (g.GhostTime -= dt) <= 0) Vanish(g);
        }

        // ---------------------------------------------------------------- Fever and snake bites

        void FallIll(Ill what)
        {
            int ill = 0;
            var who = new List<Unit>();
            foreach (var u in Units)
            {
                if (u.Dead || u.Owner != 0 || !u.IsWorker) continue;
                if (u.Sick != Ill.None) ill++;
                else if (what == Ill.Fever || (u.Order == Order.Gather && u.GatherKind == ResKind.Wood) || u.Order == Order.Hunt) who.Add(u); // snakes live in the forest
            }
            if (who.Count == 0 || ill >= Defs.MostSick || dice.NextDouble() > (what == Ill.Fever ? 0.7 : IsNight ? 0.6 : 0.3)) return;
            MakeSick(who[dice.Next(who.Count)], what);
        }

        public void MakeSick(Unit u, Ill what)
        {
            u.Sick = what;
            u.SickTime = Defs.SickFor;
            Emit(EventKind.FellIll, u);
        }

        /// <summary>Everybody who cares for the sick.</summary>
        static bool Cures(Building b) { return b.Done && !b.Dead && (b.Type == BuildingType.Wedagedara || b.Type == BuildingType.Hospital); }

        // ---------------------------------------------------------------- How they feel, and where they go for help

        /// <summary>1 when well. Somebody ill or frightened is slower at work and weaker in a fight.</summary>
        static float Spirit(Unit u) { return (u.Sick != Ill.None ? 0.5f : 1f) * (u.Fear >= Defs.Afraid ? 0.65f : 1f); }

        void Care(Unit u, float dt)
        {
            if (u.CareWait > 0) u.CareWait -= dt;
            if (u.Fear > 0)
            {
                bool calm = SafeFromGhosts(u.X, u.Z);
                u.Fear = Math.Max(0f, u.Fear - (calm ? Defs.CalmRate : Defs.FearFades) * dt);
            }
            if (u.Sick != Ill.None)
            {
                float floor = u.MaxHp * (u.Sick == Ill.Bite ? 0.3f : 0.5f);
                bool helped = Buildings.Exists(b => b.Owner == 0 && Cures(b) && Dist(u, b) < Defs.CureRange);
                u.SickTime -= dt * (helped ? Defs.SickFor / Defs.CureTime : 1f);
                if (!helped && u.Hp > floor) u.Hp = Math.Max(floor, u.Hp - u.MaxHp * 0.01f * dt);
                if (u.SickTime <= 0) { u.Sick = Ill.None; u.SickTime = 0; }
            }
            if (!u.IsWorker || u.Tower != 0) return;
            if (u.CareId == 0) { LookForHelp(u); return; }

            // On the way, or there
            var place = Get(u.CareId) as Building;
            bool sent = u.Order != Order.Idle && !(u.Order == Order.Move && Dist(u.DestX, u.DestZ, u.CareX, u.CareZ) < 0.1f);
            if (sent) { u.CareId = 0; u.CareWait = Defs.CarePatience; return; } // the player wants something else
            bool well = u.Sick == Ill.None && u.Fear < 10f, lost = place == null || (u.Order == Order.Idle && Dist(u, place) > Defs.CureRange);
            if (!well && !lost) return;
            u.CareId = 0;
            if (!well) u.CareWait = Defs.CarePatience;
            BackToWork(u);
        }

        void LookForHelp(Unit u)
        {
            if (u.CareWait > 0 || (u.Sick == Ill.None && u.Fear < Defs.RunsHome)) return;
            if (u.Order != Order.Idle && u.Order != Order.Gather && u.Order != Order.Return && u.Order != Order.Build) return;
            Building best = null;
            float near = float.MaxValue;
            if (u.Sick != Ill.None)
            {
                foreach (var b in Buildings) if (b.Owner == 0 && Cures(b) && Dist(u, b) < near) { near = Dist(u, b); best = b; }
            }
            else foreach (var h in havens) if (h.Place != null && Dist(u, h.Place) < near) { near = Dist(u, h.Place); best = h.Place; }
            if (best == null) return;
            double a = u.Id * 2.4;
            float r = best.Size * 0.5f + 0.9f;
            int x, z;
            if (!Map.NearestWalkable(best.X + (float)Math.Cos(a) * r, best.Z + (float)Math.Sin(a) * r, out x, out z)) return;
            u.JobId = u.Order == Order.Idle ? 0 : u.TargetId;
            ReleaseFarm(u);
            Walk(u, u.CareX = x + 0.5f, u.CareZ = z + 0.5f);
            u.CareId = best.Id;
        }

        void BackToWork(Unit u)
        {
            var job = Get(u.JobId);
            bool had = u.JobId != 0;
            u.JobId = 0;
            if (!had) { if (u.Order != Order.Idle) Stop(u); return; }
            var b = job as Building;
            if (b != null && !b.Done) SetOrder(u, Order.Build, b.Id);
            else SetOrder(u, Order.Gather, job == null ? 0 : job.Id); // if it's gone, something like it nearby
        }

        // ---------------------------------------------------------------- The night ceremony

        /// <summary>Null if the yakadura could begin now, apart from the price, or the reason why not.</summary>
        public string WhyNoCeremony(int owner, Building b)
        {
            if (b == null || b.Dead || b.Owner != owner || b.Type != BuildingType.YakaduraHouse || !b.Done) return "Needs a yakadura's house";
            if (b.Ceremony > 0) return "The drums are already beating";
            if (Darkness <= 0) return "The ceremony is held at night";
            return Quiet ? "The ghosts are gone for tonight" : null;
        }

        public string CmdCeremony(int owner, Building b)
        {
            string why = WhyNoCeremony(owner, b);
            if (why != null) return why;
            if (!Players[owner].CanAfford(Defs.CeremonyCost)) return "Not enough resources";
            Players[owner].Pay(Defs.CeremonyCost);
            b.Ceremony = Defs.CeremonyTime;
            return null;
        }

        void StepCeremonies(float dt)
        {
            foreach (var b in Buildings)
            {
                if (b.Ceremony <= 0 || b.Dead) continue;
                float fx = b.X + Defs.FireX, fz = b.Z + Defs.FireZ;
                var dancer = Units.Find(u => !u.Dead && u.Type == UnitType.Yakadura && Dist(u, b) < 6f);
                if (dancer == null) { dancer = SpawnUnit(Neutral, UnitType.Yakadura, fx, fz - 1f); return; }
                b.Ceremony -= dt;
                // Around the fire, turning again and again
                double a = b.Ceremony * 1.5, turn = b.Ceremony * 1.5 + 1.57 + Math.Sin(b.Ceremony * 5) * 0.9;
                dancer.X = fx + (float)Math.Cos(a) * 0.85f; dancer.Z = fz - 0.45f + (float)Math.Sin(a) * 0.55f;
                dancer.FaceX = -(float)Math.Cos(turn); dancer.FaceZ = -(float)Math.Sin(turn);
                dancer.Moving = (int)(b.Ceremony * 0.8f) % 3 != 0;
                dancer.Working = !dancer.Moving;
                foreach (var u in Units) if (!u.Dead && u.Owner == b.Owner && u.Fear > 0 && Dist(u, b) < Defs.CeremonyRange) u.Fear = Math.Max(0f, u.Fear - 100f / Defs.CeremonyTime * dt);
                if (b.Ceremony > 0) continue;
                b.Ceremony = 0;
                Vanish(dancer);
                foreach (var g in Units) if (!g.Dead && g.Type == UnitType.Ghost) Vanish(g);
                quietUntil = (Day + 1) * Defs.DayLength;
                Emit(EventKind.CeremonyDone, b);
            }
        }
    }
}
