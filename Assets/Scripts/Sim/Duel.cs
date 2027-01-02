using System;
using System.Collections.Generic;

namespace Lakpura.Sim
{
    /// <summary>Two kings on elephants in a ring of soldiers. Everyone else stands still and watches.</summary>
    [Serializable]
    public class Duel
    {
        /// <summary>What the computer's king is doing.</summary>
        public enum Part { Fight, BackOff, Warn, Charge, Dazed }

        public int Mine, Foe;         // unit ids
        public float X, Z, R;         // the ring
        public float FoeStops;        // the other king has had enough at this health
        public Part Now;
        public float Left;            // seconds of this part left, or tiles of the charge
        public float DirX, DirZ;      // the line of the charge
        public float Run, RunX, RunZ; // the player's own charge: tiles left, and which way
    }

    public partial class Simulation
    {
        public Duel Duel { get; private set; }

        public bool Duelist(Entity e) { return Duel != null && (e.Id == Duel.Mine || e.Id == Duel.Foe); }

        /// <summary>Whether this king is running at the other one.</summary>
        public bool Charging(Unit u) { return Duel != null && (u.Id == Duel.Mine ? Duel.Run > 0 : u.Id == Duel.Foe && Duel.Now == Duel.Part.Charge); }

        /// <summary>Brings on the two kings, and lets the soldiers make a ring around them.</summary>
        public void StartDuel(UnitType mine, UnitType foe, float x, float z, float r, float foeStops = 0)
        {
            Projectiles.Clear();
            foreach (var u in Units) if (!u.Dead && u.Tower == 0) { Halt(u); u.Patrol = false; }
            for (int owner = 0; owner < 2; owner++)
            {
                var near = Units.FindAll(u => !u.Dead && u.Owner == owner && u.IsMilitary && u.Tower == 0);
                near.Sort((a, b) => Dist(a.X, a.Z, x, z).CompareTo(Dist(b.X, b.Z, x, z)));
                int n = Math.Min(near.Count, Defs.Spectators);
                for (int i = 0; i < n; i++)
                {
                    // The player's people stand on the left of the screen, the others on the right
                    double a = Math.PI * (owner == 0 ? 0.75 : -0.25) + (i - (n - 1) * 0.5) * 0.19;
                    Put(near[i], x + (float)Math.Cos(a) * (r + 1.3f), z + (float)Math.Sin(a) * (r + 1.3f), x, z);
                }
            }
            foreach (var u in Units)
            {
                if (u.Dead || u.Tower != 0) continue;
                float d = Dist(u.X, u.Z, x, z);
                if (d >= r + 1f) continue;
                float ux = d < 0.1f ? 1f : (u.X - x) / d, uz = d < 0.1f ? 0f : (u.Z - z) / d;
                Put(u, x + ux * (r + 2.4f), z + uz * (r + 2.4f), x, z);
            }
            float off = r * 0.55f;
            var m = SpawnUnit(0, mine, x - off, z + off);
            var f = SpawnUnit(1, foe, x + off, z - off);
            Duel = new Duel { Mine = m.Id, Foe = f.Id, X = x, Z = z, R = r, FoeStops = foeStops, Now = Duel.Part.Fight, Left = Defs.DuelFights };
            Face(m, f); Face(f, m);
            if (Fog) Look();
        }

        void Put(Unit u, float x, float z, float lookX, float lookZ)
        {
            int tx, ty;
            if (!Map.WalkableAt(x, z) && Map.NearestWalkable(x, z, out tx, out ty)) { x = tx + 0.5f; z = ty + 0.5f; }
            u.X = x; u.Z = z;
            float d = Math.Max(0.01f, Dist(x, z, lookX, lookZ));
            u.FaceX = (lookX - x) / d; u.FaceZ = (lookZ - z) / d;
        }

        void EndDuel(Unit beaten)
        {
            bool won = beaten.Id == Duel.Foe;
            beaten.Hp = Math.Max(1, won ? Duel.FoeStops : 0);
            var m = Get(Duel.Mine) as Unit; var f = Get(Duel.Foe) as Unit;
            Duel = null;
            foreach (var u in new[] { m, f }) { Halt(u); u.Moving = u.Working = false; }
            f.Owner = Neutral; // they have stopped fighting
            if (Mission != null) Mission.DuelEnded(won);
        }

        string StartCharge(Unit king)
        {
            if (Duel == null) return "Only in a duel";
            if (Duel.Run > 0) return "Already charging";
            Face(king, Get(Duel.Foe));
            Duel.Run = Defs.ChargeLength;
            Duel.RunX = king.FaceX; Duel.RunZ = king.FaceZ;
            return null;
        }

        void StepDuel(float dt)
        {
            var d = Duel;
            var me = Get(d.Mine) as Unit; var foe = Get(d.Foe) as Unit;

            // The player's king
            if (me.Order == Order.Move && Dist(me.DestX, me.DestZ, d.X, d.Z) > d.R - 0.6f)
            {
                float k = (d.R - 0.7f) / Dist(me.DestX, me.DestZ, d.X, d.Z);
                me.DestX = d.X + (me.DestX - d.X) * k; me.DestZ = d.Z + (me.DestZ - d.Z) * k;
                ClearPath(me);
            }
            if (d.Run <= 0) UpdateUnit(me, dt);
            else
            {
                me.AbilityTimer -= dt;
                me.Cooldown -= dt;
                if (Ride(me, foe, d.RunX, d.RunZ, ref d.Run, dt)) Damage(foe, Defs.OwnCharge * (d.Now == Duel.Part.Dazed ? Defs.DazedHurt : 1f), 0, me);
                if (Duel == null) return;
                if (d.Run <= 0) { SetOrder(me, Order.Attack, foe.Id); me.AcquireTimer = 0; }
            }
            if (Duel == null) return;

            // The other one
            switch (d.Now)
            {
                case Duel.Part.Fight:
                    if (foe.Order != Order.Attack) SetOrder(foe, Order.Attack, me.Id);
                    UpdateUnit(foe, dt);
                    if (Duel == null) return;
                    if ((d.Left -= dt) > 0) break;
                    d.Now = Duel.Part.BackOff; d.Left = Defs.DuelBacksOff;
                    // To the far side of the ring, so that there is room for a run
                    float gap = Math.Max(0.1f, Dist(me.X, me.Z, d.X, d.Z)), ux = (d.X - me.X) / gap, uz = (d.Z - me.Z) / gap;
                    if (gap < 1f) { ux = foe.X - me.X; uz = foe.Z - me.Z; gap = Math.Max(0.1f, (float)Math.Sqrt(ux * ux + uz * uz)); ux /= gap; uz /= gap; }
                    Send(foe, d.X + ux * (d.R - 1f), d.Z + uz * (d.R - 1f));
                    break;
                case Duel.Part.BackOff:
                    UpdateUnit(foe, dt);
                    if ((d.Left -= dt) > 0 && foe.Order == Order.Move) break;
                    Halt(foe);
                    foe.Moving = false;
                    Face(foe, me);
                    d.Now = Duel.Part.Warn; d.Left = Defs.DuelWarns;
                    d.DirX = foe.FaceX; d.DirZ = foe.FaceZ;
                    Emit(EventKind.DuelWarns, foe);
                    break;
                case Duel.Part.Warn:
                    foe.FaceX = d.DirX; foe.FaceZ = d.DirZ;
                    if ((d.Left -= dt) > 0) break;
                    d.Now = Duel.Part.Charge; d.Left = Defs.ChargeLength;
                    break;
                case Duel.Part.Charge:
                    if (Ride(foe, me, d.DirX, d.DirZ, ref d.Left, dt))
                    {
                        Emit(EventKind.DuelHit, foe);
                        Damage(me, Defs.FoeCharge, 1, foe);
                        if (Duel == null) return;
                        d.Now = Duel.Part.Fight; d.Left = Defs.DuelFights;
                    }
                    else if (d.Left <= 0) { foe.Moving = false; d.Now = Duel.Part.Dazed; d.Left = Defs.DuelDazed; Emit(EventKind.DuelMissed, foe); }
                    break;
                case Duel.Part.Dazed:
                    if ((d.Left -= dt) > 0) break;
                    d.Now = Duel.Part.Fight; d.Left = Defs.DuelFights;
                    break;
            }

            // Elephants don't stand in each other, and nobody leaves the ring
            float apart = Dist(me, foe);
            if (apart < 1.1f)
            {
                float px = apart < 0.01f ? 1f : (me.X - foe.X) / apart, pz = apart < 0.01f ? 0f : (me.Z - foe.Z) / apart, push = (1.1f - apart) * 0.5f;
                me.X += px * push; me.Z += pz * push; foe.X -= px * push; foe.Z -= pz * push;
            }
            KeepIn(me); KeepIn(foe);
        }

        void KeepIn(Unit u)
        {
            float d = Dist(u.X, u.Z, Duel.X, Duel.Z), most = Duel.R - 0.4f;
            if (d <= most) return;
            u.X = Duel.X + (u.X - Duel.X) * most / d; u.Z = Duel.Z + (u.Z - Duel.Z) * most / d;
        }

        /// <summary>One step of a charge in a straight line. True when it hits; the run is then over, as it is at the edge of the ring.</summary>
        bool Ride(Unit u, Unit other, float dx, float dz, ref float left, float dt)
        {
            float step = Math.Min(left, Defs.ChargeSpeed * dt);
            u.X += dx * step; u.Z += dz * step;
            u.FaceX = dx; u.FaceZ = dz;
            u.Moving = true; u.Working = false;
            left -= step;
            if (left < 0.001f || Dist(u.X, u.Z, Duel.X, Duel.Z) >= Duel.R - 0.4f) left = 0;
            if (Dist(u, other) > Defs.ChargeWidth) return false;
            left = 0;
            return true;
        }
    }
}
