using System;

namespace Lakpura.Sim
{
    // Wild animals, and the villagers who hunt them. Deer run when hurt or crowded; boar turn on whoever hurt them.
    // Leopards, crocodiles and wild elephants go for people who come too close, and give up the chase not far from home.
    public partial class Simulation
    {
        readonly Random dice = new Random(11);

        public static bool IsAnimal(Entity e) { var u = e as Unit; return u != null && u.Def.Animal; }

        /// <summary>An animal that is attacking one of this owner's people. Soldiers and towers help without being told.</summary>
        bool Menaces(Unit animal, int owner)
        {
            if (!animal.Def.Animal || animal.Order != Order.Attack) return false;
            var victim = Get(animal.TargetId);
            return victim != null && victim.Owner == owner;
        }

        /// <summary>Whether a dangerous animal that this owner knows of lives here. Villagers don't go there by themselves.</summary>
        bool Dangerous(int owner, Entity place)
        {
            foreach (var u in Units)
                if (u.Def.Temper > 0 && !u.Dead && Dist(place.X, place.Z, u.PostX, u.PostZ) < u.Def.Temper + u.Def.Roam && !HiddenFrom(owner, u)) return true;
            return false;
        }

        /// <summary>A wild elephant that has given up is left in peace.</summary>
        static bool DrivenOff(Entity e) { var u = e as Unit; return u != null && u.Def.Unkillable && u.Calm > 0 && u.Hp < u.MaxHp; }

        /// <summary>A young animal, or one close to a monk, no matter whose monk it is. Nobody hurts it, and it hurts nobody.</summary>
        public bool AtPeace(Entity e)
        {
            if (!IsAnimal(e)) return false;
            if (((Unit)e).YoungTime > 0) return true; // nobody hunts the little ones
            foreach (var u in Units) if (u.Type == UnitType.Monk && !u.Dead && Dist(u, e) <= Defs.MonkRange) return true;
            return false;
        }

        bool LeftAlone(Entity e) { return DrivenOff(e) || AtPeace(e); }

        /// <summary>The nearest animal that could attack someone here, or null. Ones that have just been driven off or are near a monk don't count.</summary>
        internal Unit DangerNear(Entity place, float range)
        {
            Unit best = null;
            foreach (var u in Units)
            {
                if (u.Dead || u.Def.Temper <= 0 || u.Calm > Defs.CalmAfterKill) continue;
                float d = Dist(u, place);
                if (d < range && !AtPeace(u)) { range = d; best = u; }
            }
            return best;
        }

        // ---------------------------------------------------------------- Animals

        void UpdateAnimal(Unit u, float dt)
        {
            if (u.Fright > 0) u.Fright -= dt;
            if (u.Calm > 0) u.Calm -= dt;
            if (!u.Def.Timid && u.Order != Order.Attack) u.Hp = Math.Min(u.MaxHp, u.Hp + Defs.AnimalHeal * dt);
            switch (u.Order)
            {
                case Order.Attack:
                    var foe = Get(u.TargetId) as Unit;
                    if (foe == null || foe.VeilTime > 0 || AtPeace(u) || Dist(u.X, u.Z, u.PostX, u.PostZ) > u.Def.Leash)
                    {
                        u.Calm = foe == null ? Defs.CalmAfterKill : Defs.CalmAfterChase;
                        GoHome(u);
                        return;
                    }
                    Fight(u, foe, dt);
                    return;
                case Order.Move:
                    if (Threaten(u, dt)) return;
                    if (GoTo(u, dt)) Rest(u); else Startle(u);
                    return;
                default:
                    if (!Map.WalkableAt(u.X, u.Z)) { int tx, ty; if (Map.NearestWalkable(u.X, u.Z, out tx, out ty)) Walk(u, tx + 0.5f, ty + 0.5f); return; } // something was built here
                    if (Threaten(u, dt)) return;
                    Startle(u);
                    if (u.Order == Order.Idle && u.AcquireTimer <= 0) Wander(u);
                    return;
            }
        }

        void Rest(Unit u) { SetOrder(u, Order.Idle, 0); u.Fright = 0; u.AcquireTimer = 2f + (float)dice.NextDouble() * 6f; }

        static void Walk(Unit u, float x, float z) { SetOrder(u, Order.Move, 0); u.DestX = x; u.DestZ = z; }

        void GoHome(Unit u) { Walk(u, u.PostX, u.PostZ); u.Fright = Defs.AnimalFright; }

        void Wander(Unit u)
        {
            for (int i = 0; i < 6; i++)
            {
                double a = dice.NextDouble() * Math.PI * 2, r = dice.NextDouble() * u.Def.Roam;
                float x = u.PostX + (float)(Math.Cos(a) * r), z = u.PostZ + (float)(Math.Sin(a) * r);
                if (Map.WalkableAt(x, z)) { Walk(u, x, z); return; }
            }
            u.AcquireTimer = 3f;
        }

        /// <summary>A dangerous animal and the people near it. Returns true while it is busy with them.</summary>
        bool Threaten(Unit u, float dt)
        {
            if (u.Def.Temper <= 0 || u.Calm > 0) { u.Warning = 0; return false; }
            if (u.Warning <= 0)
            {
                if (u.RepathTimer > 0) return false;
                u.RepathTimer = 0.3f;
            }
            if (AtPeace(u)) { u.Warning = 0; return false; }
            Unit near = null;
            float best = u.Def.Temper;
            foreach (var o in Units)
            {
                if (o.Dead || o.Owner == Wild || o.Owner == Neutral || o.VeilTime > 0 || Safe(o)) continue;
                float d = Dist(u, o);
                if (d < best && !(u.Def.Stalker && HasCompany(o))) { best = d; near = o; }
            }
            if (near == null) { u.Warning = 0; return false; }
            if (u.Def.Warns && best > Defs.TooClose && u.Warning < Defs.WarnTime)
            {
                if (u.Warning <= 0) { SetOrder(u, Order.Idle, 0); u.Fright = 0; if (near.Owner == 0) Emit(EventKind.Warned, u); }
                u.Warning += dt;
                Face(u, near);
                return true;
            }
            u.Warning = 0;
            SetOrder(u, Order.Attack, near.Id);
            return true;
        }

        bool HasCompany(Unit u)
        {
            foreach (var o in Units) if (o != u && !o.Dead && o.Owner == u.Owner && Dist(o, u) < Defs.AloneRange) return true;
            return false;
        }

        /// <summary>Badly hurt: it leaves, and doesn't come near people for a good while.</summary>
        void GiveUp(Unit u, Entity source)
        {
            u.Hp = Math.Max(1f, u.Hp);
            if (u.Calm < Defs.CalmAfterChase) Emit(EventKind.DrivenOff, u);
            u.Calm = Defs.CalmAfterDefeat;
            u.Warning = 0;
            if (source != null && u.Fright <= 0) Flee(u, source.X, source.Z); else if (u.Order == Order.Attack) GoHome(u);
        }

        /// <summary>Timid animals move off when people come too close.</summary>
        void Startle(Unit u)
        {
            if (!u.Def.Timid || u.Fright > 0 || u.RepathTimer > 0) return;
            u.RepathTimer = 0.4f;
            foreach (var o in Units)
                if (!o.Dead && o.Owner != Wild && o.VeilTime <= 0 && Dist(u, o) < Defs.AnimalShy) { Flee(u, o.X, o.Z); return; }
        }

        /// <summary>Runs to the best place a few steps away: far from the danger, but not too far from home.</summary>
        void Flee(Unit u, float fromX, float fromZ)
        {
            float bestScore = float.MinValue, bx = u.PostX, bz = u.PostZ;
            double turn = dice.NextDouble();
            for (int i = 0; i < 12; i++)
            {
                double a = (i + turn) * Math.PI / 6;
                float x = u.X + (float)Math.Cos(a) * 4f, z = u.Z + (float)Math.Sin(a) * 4f;
                if (!Map.WalkableAt(x, z) || !Map.WalkableAt((x + u.X) * 0.5f, (z + u.Z) * 0.5f)) continue;
                float score = Dist(x, z, fromX, fromZ) - Math.Max(0f, Dist(x, z, u.PostX, u.PostZ) - 5f);
                if (score > bestScore) { bestScore = score; bx = x; bz = z; }
            }
            Walk(u, bx, bz);
            u.Fright = Defs.AnimalFright;
        }

        /// <summary>It was hurt and lived.</summary>
        void Provoke(Unit u, Entity source)
        {
            var by = source as Unit;
            if (!u.Def.Timid && by != null)
            {
                if (u.Order != Order.Attack) SetOrder(u, Order.Attack, by.Id); // stays with the first one
                return;
            }
            if (source != null) Flee(u, source.X, source.Z); else Flee(u, u.X + 0.1f, u.Z);
        }

        /// <summary>Leaves its meat on the ground, and its hunters start on that.</summary>
        void AnimalDied(Unit u)
        {
            Emit(EventKind.UnitDied, u);
            if (u.Def.Meat <= 0) return;
            int x, y;
            if (!MeatSpot(u.X, u.Z, out x, out y)) return;
            var meat = SpawnNode(ResKind.Food, x, y, u.Def.Meat);
            Map.Occupy(x, y, 1, meat.Id, false); // people can step over it
            meat.Carcass = u.Type;
            meat.Mother = u.Mother;
            meat.FaceX = u.FaceX; meat.FaceZ = u.FaceZ;
            foreach (var h in Units)
                if (!h.Dead && h.Order == Order.Hunt && h.TargetId == u.Id) SetOrder(h, Order.Gather, meat.Id);
        }

        bool MeatSpot(float px, float pz, out int x, out int y)
        {
            int cx = (int)Math.Floor(px), cy = (int)Math.Floor(pz);
            for (int ring = 0; ring < 6; ring++)
                for (y = cy - ring; y <= cy + ring; y++)
                    for (x = cx - ring; x <= cx + ring; x++)
                        if (Math.Max(Math.Abs(x - cx), Math.Abs(y - cy)) == ring && Map.Walkable(x, y) && Map.Buildable(x, y)) return true;
            x = y = 0;
            return false;
        }

        // ---------------------------------------------------------------- Hunters

        void UpdateHunt(Unit u, float dt)
        {
            var prey = Get(u.TargetId) as Unit;
            if (prey == null || !prey.Def.Animal || HiddenFrom(u.Owner, prey) || LeftAlone(prey) || u.PathFails > 4)
            {
                if (u.PathFails > 4 || !NextPrey(u)) Stop(u);
                return;
            }
            if (!Approach(u, prey, Defs.HuntRange, dt)) return;
            Face(u, prey);
            u.Working = true;
            if (u.Cooldown > 0) return;
            u.Cooldown = Defs.HuntCooldown;
            Shoot(u, prey, Defs.HuntDamage);
        }

        /// <summary>Deer hunters go on to the next deer by themselves. Boar are too dangerous for that.</summary>
        bool NextPrey(Unit u)
        {
            if (u.Prey == 0 || !Defs.Of(u.Prey).Timid || u.GatherKind != ResKind.Food) return false;
            var prey = FindPrey(u, u.Prey, Defs.NextPreyRange);
            if (prey == null) return false;
            SetOrder(u, Order.Hunt, prey.Id);
            return true;
        }

        public Unit FindPrey(Unit u, UnitType type, float range)
        {
            Unit best = null;
            foreach (var o in Units)
            {
                if (o.Dead || o.Type != type || HiddenFrom(u.Owner, o) || AtPeace(o)) continue;
                float d = Dist(u, o) + (o.Mother ? 5f : 0f); // rather not a mother
                if (d < range) { range = d; best = o; }
            }
            return best;
        }
    }
}
