using System;
using System.Collections.Generic;
using UnityEngine;
using static Lakpura.Joint;

namespace Lakpura
{
    public enum Joint { None, Body, Head, ArmTool, ArmFree, Tool, String, LegA, LegB, FrontL, FrontR, BackL, BackR, Tail, JawUp, JawLow, Trunk, EarL, EarR, Count }
    public enum Extras { None, Load, Bow }

    /// <summary>Degrees. Swing above 0 takes an arm or leg forward, and a head or body up and back.</summary>
    public struct Turn
    {
        public float Swing, Yaw, Roll, Up, Forward;
        public bool Ride;
        public Turn(float swing, float yaw = 0, float up = 0, float forward = 0, float roll = 0, bool ride = false) { Swing = swing; Yaw = yaw; Up = up; Forward = forward; Roll = roll; Ride = ride; }
    }

    public class Pose
    {
        readonly Turn[] turns = new Turn[(int)Joint.Count];
        public float TailBend, TailAt, TrunkCurl, TrunkSide, Draw;
        public bool Arrow;
        public Turn this[Joint j] { get { return turns[(int)j]; } set { turns[(int)j] = value; } }
    }

    public class Rig
    {
        public class Hinge { public Vector3 Pivot; public Joint Parent; }

        public readonly Hinge[] Joints = new Hinge[(int)Joint.Count];
        public readonly Joint[] Pieces;
        public Func<Clip, float, Pose> Pose;
        public Extras Extras;
        /// <summary>Where in the working or fighting movement the blow lands.</summary>
        public float Strike = Rigs.Blow;
        /// <summary>Tiles covered by one round of steps.</summary>
        public float Walk = 0.96f, Run = 0.96f;
        public float StandSeconds = 2.5f;
        public int StandFrames = 24;

        public Rig(int pieces) { Pieces = new Joint[pieces]; }

        public Rig Add(Joint j, Joint parent, float x, float y, float z, params int[] pieces)
        {
            Joints[(int)j] = new Hinge { Pivot = new Vector3(x, y, z), Parent = parent };
            foreach (int p in pieces) Pieces[p] = j;
            return this;
        }
    }

    /// <summary>
    /// Which piece of a model hangs on which joint, and how each kind moves. Pieces are numbered from the lowest up,
    /// then from x = -1 to 1 in the model file, then from back to front.
    /// </summary>
    public static class Rigs
    {
        public const float Blow = 0.60f;

        public static Rig Of(string model)
        {
            switch (model.Replace("_Blue", "").Replace("_Red", ""))
            {
                case "Villager": return Villager();
                case "Spearman": return Spearman();
                case "Swordsman": return Swordsman();
                case "Archer": return Archer();
                case "Deer": return Deer();
                case "Boar": return Boar();
                case "Leopard": return Leopard();
                case "Crocodile": return Crocodile();
                case "WildElephant": return WildElephant();
                default: return null;
            }
        }

        static float S(float t) { return Mathf.Sin(t * Mathf.PI * 2f); }
        static float C(float t) { return Mathf.Cos(t * Mathf.PI * 2f); }
        static float Ease(float t) { return Mathf.SmoothStep(0, 1, t); }
        /// <summary>1 when drawn back for the blow, 0 when it has landed.</summary>
        static float Lift(float t) { return t < 0.48f ? Ease(t / 0.45f) : 1 - Ease((t - 0.48f) / (Blow - 0.48f)); }
        /// <summary>1 when the blow lands, and then back to rest.</summary>
        static float Hit(float t) { return t < Blow ? Ease((t - 0.48f) / (Blow - 0.48f)) : 1 - Ease((t - Blow) / 0.34f); }

        // ---------------------------------------------------------------- People

        static Rig Person(int pieces, int[] tool, int[] free, int[] body, int[] head)
        {
            return new Rig(pieces).Add(Body, None, 0, 0.30f, 0, body).Add(Head, Body, 0, 0.69f, 0, head)
                .Add(ArmTool, Body, -0.18f, 0.65f, 0, tool).Add(ArmFree, Body, 0.18f, 0.65f, 0, free)
                .Add(LegB, None, -0.09f, 0.30f, 0, 0).Add(LegA, None, 0.09f, 0.30f, 0, 1);
        }

        static Pose Steps(float t, float swing, float bow, float up, float twist)
        {
            var p = new Pose();
            p[LegA] = new Turn(swing * S(t)); p[LegB] = new Turn(-swing * S(t));
            p[Body] = new Turn(-bow, twist * S(t), up * Mathf.Abs(C(t)));
            return p;
        }

        static Rig Villager()
        {
            var r = Person(12, new[] { 7 }, new[] { 4 }, new[] { 2, 5, 6 }, new[] { 8, 10, 11 }).Add(Tool, ArmTool, -0.20f, 0.55f, 0.20f, 3, 9);
            r.Extras = Extras.Load;
            r.Strike = 0.70f;
            r.Pose = (clip, t) =>
            {
                float s = S(t);
                Pose p;
                if (clip == Clip.Stand)
                {
                    p = new Pose();
                    p[Body] = new Turn(-1.2f * s, 0, 0.004f * s); p[Head] = new Turn(2 * s); p[ArmFree] = new Turn(3 * s); p[ArmTool] = new Turn(2 * s);
                }
                else if (clip == Clip.Work)
                {
                    // A slow lift, a fast stroke, a short rest
                    float a = t < 0.55f ? Ease(t / 0.55f) : 1 - Ease((t - 0.55f) / 0.15f);
                    p = new Pose();
                    p[LegA] = new Turn(14); p[LegB] = new Turn(-14);
                    p[Body] = new Turn(-18 + 24 * a, -10 * a); p[Head] = new Turn(8 - 10 * a); p[ArmFree] = new Turn(10 + 35 * a); p[ArmTool] = new Turn(-25 + 110 * a);
                }
                else if (clip >= Clip.CarryFood)
                {
                    p = Steps(t, 38, -5, 0.02f, 0);
                    p[Head] = new Turn(-4); p[ArmFree] = new Turn(62); p[ArmTool] = new Turn(18);
                }
                else
                {
                    p = Steps(t, 44, 5, 0.03f, 6);
                    p[Head] = new Turn(2); p[ArmFree] = new Turn(-32 * s); p[ArmTool] = new Turn(10 * s);
                }
                return p;
            };
            return r;
        }

        static Rig Spearman()
        {
            var r = Person(11, new[] { 7 }, new int[0], new[] { 3, 4, 5, 6 }, new[] { 8, 9 }).Add(Tool, ArmTool, -0.25f, 0.52f, 0.17f, 2, 10);
            r.Pose = (clip, t) =>
            {
                float s = S(t);
                var p = new Pose();
                if (clip == Clip.Stand)
                {
                    p[Body] = new Turn(-1.2f * s, 0, 0.004f * s); p[Head] = new Turn(2 * s, -10 * s); p[ArmTool] = new Turn(2 * s); p[Tool] = new Turn(-2 * s);
                }
                else if (clip == Clip.Work)
                {
                    // The spear stays level while the arm thrusts it
                    float b = Lift(t), h = Hit(t), arm = 8 - 45 * b + 38 * h, bow = 4 - 6 * b + 14 * h, yaw = 14 * b - 16 * h;
                    p[LegA] = new Turn(20 + 10 * h); p[LegB] = new Turn(-20 - 8 * h);
                    p[Body] = new Turn(-bow, yaw, 0, -0.03f * b + 0.10f * h); p[Head] = new Turn(bow * 0.6f, -yaw);
                    p[ArmTool] = new Turn(arm); p[Tool] = new Turn(-(84 + arm - bow), -yaw);
                }
                else
                {
                    p = Steps(t, 44, 5, 0.03f, -5);
                    p[Head] = new Turn(3); p[ArmTool] = new Turn(8 * s); p[Tool] = new Turn(-10 - 8 * s);
                }
                return p;
            };
            return r;
        }

        static Rig Swordsman()
        {
            var r = Person(12, new[] { 7 }, new[] { 3, 6, 8 }, new[] { 2, 4 }, new[] { 10, 11 }).Add(Tool, ArmTool, -0.25f, 0.50f, 0.19f, 5, 9);
            r.Pose = (clip, t) =>
            {
                float s = S(t);
                var p = new Pose();
                if (clip == Clip.Stand)
                {
                    p[Body] = new Turn(-1.2f * s, 0, 0.004f * s); p[Head] = new Turn(2 * s, 10 * s); p[ArmTool] = new Turn(2 * s); p[ArmFree] = new Turn(3 * s);
                }
                else if (clip == Clip.Work)
                {
                    float b = Lift(t), h = Hit(t);
                    p[LegA] = new Turn(18 + 8 * h); p[LegB] = new Turn(-18 - 6 * h);
                    p[Body] = new Turn(5 * b - 16 * h, -16 * b + 20 * h, 0, 0.06f * h); p[Head] = new Turn(8 * h, 14 * b - 18 * h);
                    p[ArmTool] = new Turn(100 * b + 22 * h); p[Tool] = new Turn(35 * b - 62 * h); p[ArmFree] = new Turn(18 * b - 10 * h);
                }
                else
                {
                    p = Steps(t, 44, 5, 0.03f, -5);
                    p[Head] = new Turn(3); p[ArmTool] = new Turn(14 * s); p[ArmFree] = new Turn(-8 * s);
                }
                return p;
            };
            return r;
        }

        static Rig Archer()
        {
            var r = Person(12, new[] { 7 }, new[] { 3, 8, 9 }, new[] { 2, 5, 6 }, new[] { 10, 11 });
            r.Pieces[4] = Joint.String;
            r.Extras = Extras.Bow;
            r.Pose = (clip, t) =>
            {
                float s = S(t);
                var p = new Pose();
                if (clip == Clip.Stand)
                {
                    p[Body] = new Turn(-1.2f * s, 0, 0.004f * s); p[Head] = new Turn(2 * s, 14 * s); p[ArmFree] = new Turn(-20 + 2 * s); p[ArmTool] = new Turn(-30 + 2 * s);
                }
                else if (clip == Clip.Work)
                {
                    float d = t < Blow ? Ease((t - 0.12f) / 0.38f) : 0, aim = t < 0.12f ? Ease(t / 0.12f) : t < 0.85f ? 1 : 1 - Ease((t - 0.85f) / 0.15f);
                    p[LegA] = new Turn(16 * aim); p[LegB] = new Turn(-14 * aim);
                    p[Body] = new Turn(2 * d, -8 * aim); p[Head] = new Turn(0, 6 * aim);
                    p[ArmFree] = new Turn(8 * aim, -22 * aim); p[ArmTool] = new Turn(4 * aim, 10 * aim, 0, -0.13f * d);
                    p.Draw = d;
                    p.Arrow = t > 0.06f && t < Blow;
                }
                else
                {
                    p = Steps(t, 44, 5, 0.03f, -4);
                    p[Head] = new Turn(3); p[ArmTool] = new Turn(-10 * s); p[ArmFree] = new Turn(-24 + 6 * s);
                }
                return p;
            };
            return r;
        }

        // ---------------------------------------------------------------- Animals

        static Rig Legs(Rig r, float x, float y, float back, float front, int[] bl, int[] fl, int[] br, int[] fr)
        {
            return r.Add(BackL, None, -x, y, back, bl).Add(FrontL, None, -x, y, front, fl).Add(BackR, None, x, y, back, br).Add(FrontR, None, x, y, front, fr);
        }

        static Pose Trot(float t, float swing)
        {
            var p = new Pose();
            p[FrontL] = p[BackR] = new Turn(swing * S(t)); p[FrontR] = p[BackL] = new Turn(-swing * S(t));
            p[Body] = new Turn(0, 0, 0.012f * Mathf.Abs(C(t)));
            return p;
        }

        static Pose Gallop(float t, float swing)
        {
            var p = new Pose(); // the front pair against the back pair
            p[FrontL] = new Turn(swing * S(t), ride: true); p[FrontR] = new Turn(swing * S(t + 0.12f), ride: true);
            p[BackL] = new Turn(-swing * S(t - 0.08f), ride: true); p[BackR] = new Turn(-swing * S(t + 0.04f), ride: true);
            p[Body] = new Turn(7 * S(t + 0.25f), 0, 0.05f * Mathf.Max(0, C(t)) + 0.01f);
            return p;
        }

        static Rig Deer()
        {
            var r = Legs(new Rig(33), 0.08f, 0.48f, -0.27f, 0.20f, new[] { 0, 4 }, new[] { 1, 5 }, new[] { 2, 6 }, new[] { 3, 7 })
                .Add(Body, None, 0, 0.48f, 0, 8, 9, 11, 12, 13, 14, 15, 16, 18, 19, 20, 21, 22, 23)
                .Add(Head, Body, 0, 0.60f, 0.20f, 17, 24, 25, 26, 27, 28, 29, 30, 31, 32).Add(Tail, Body, 0, 0.67f, -0.36f, 10);
            r.Walk = 0.85f; r.Run = 1.5f; r.StandSeconds = 6; r.StandFrames = 64;
            r.Pose = (clip, t) =>
            {
                Pose p;
                if (clip == Clip.Run) { p = Gallop(t, 48); p[Head] = new Turn(-4 - 8 * S(t + 0.25f)); p[Tail] = new Turn(-60); return p; }
                if (clip == Clip.Walk) { p = Trot(t, 26); p[Head] = new Turn(-4 + 3 * S(2 * t)); p[Tail] = new Turn(8 * S(2 * t)); return p; }
                float d = Ease(t / 0.14f) * (1 - Ease((t - 0.66f) / 0.14f)); // head down in the grass, then a look around
                p = new Pose();
                p[Head] = new Turn(-118 * d + (d > 0.9f ? 3 * S(6 * t) : 0), 18 * S(2 * t) * (1 - d)); p[Tail] = new Turn(0, 25 * S(5 * t));
                p[FrontL] = new Turn(9 * d); p[FrontR] = new Turn(-7 * d); p[Body] = new Turn(-3 * d);
                return p;
            };
            return r;
        }

        static Rig Boar()
        {
            var r = Legs(new Rig(14), 0.10f, 0.25f, -0.27f, 0.165f, new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3 })
                .Add(Body, None, 0, 0.25f, 0, 4, 12).Add(Head, Body, 0, 0.44f, 0.24f, 5, 6, 7, 9, 10, 11, 13).Add(Tail, Body, 0, 0.45f, -0.41f, 8);
            r.Walk = 0.5f; r.Run = 1f; r.StandSeconds = 4; r.StandFrames = 48;
            r.Pose = (clip, t) =>
            {
                Pose p;
                if (clip == Clip.Run) { p = Gallop(t, 52); p[Head] = new Turn(-8); p[Tail] = new Turn(0, 20 * S(2 * t)); return p; }
                if (clip == Clip.Walk) { p = Trot(t, 30); p[Head] = new Turn(-4 + 3 * S(2 * t)); p[Tail] = new Turn(0, 20 * S(2 * t)); return p; }
                p = new Pose();
                if (clip != Clip.Work) { p[Head] = new Turn(-20 - 7 * S(3 * t), 12 * S(t)); p[Tail] = new Turn(0, 30 * S(4 * t)); p[Body] = new Turn(0, 0, 0.003f * S(t)); return p; }
                float b = Lift(t), h = Hit(t); // the tusks go in low and come up
                p[Body] = new Turn(-5 * b + 8 * h, 0, 0, -0.07f * b + 0.16f * h); p[Head] = new Turn(-26 * b + 34 * h); p[Tail] = new Turn(-40 * h);
                p[FrontL] = new Turn(-10 * b + 26 * h); p[FrontR] = new Turn(-10 * b + 18 * h); p[BackL] = new Turn(8 * b - 24 * h); p[BackR] = new Turn(8 * b - 28 * h);
                return p;
            };
            return r;
        }

        static Rig Leopard()
        {
            var r = Legs(new Rig(36), 0.075f, 0.32f, -0.32f, 0.22f, new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3 })
                .Add(Body, None, 0, 0.32f, 0, 5, 6, 7, 8, 9, 10, 11, 13, 14, 15, 16, 17, 18, 19, 20, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32)
                .Add(Head, Body, 0, 0.50f, 0.30f, 12, 21, 22, 33, 34, 35).Add(Tail, Body, 0, 0.44f, -0.41f, 4);
            r.Walk = 0.64f; r.Run = 1.4f; r.StandSeconds = 5; r.StandFrames = 48;
            r.Pose = (clip, t) =>
            {
                Pose p;
                if (clip == Clip.Run) { p = Gallop(t, 55); p[Head] = new Turn(-4 - 6 * S(t + 0.25f)); p[Tail] = new Turn(-25, 16 * S(t)); return p; }
                if (clip == Clip.Walk) { p = Trot(t, 30); p[Head] = new Turn(-6); p[Tail] = new Turn(0, 16 * S(t)); return p; }
                p = new Pose();
                if (clip != Clip.Work) { p[Head] = new Turn(3 * S(2 * t), 28 * S(t)); p[Tail] = new Turn(0, 26 * S(2 * t)); p[Body] = new Turn(0, 0, 0.004f * S(2 * t)); return p; }
                float b = Lift(t), h = Hit(t); // low first, then up with both paws
                p[Body] = new Turn(-6 * b + 16 * h, 0, -0.05f * b + 0.05f * h, -0.08f * b + 0.22f * h); p[Head] = new Turn(-10 * b - 14 * h); p[Tail] = new Turn(-35 * h, 20 * S(2 * t));
                p[FrontL] = new Turn(14 * b + 78 * h, ride: true); p[FrontR] = new Turn(10 * b + 58 * h, ride: true); p[BackL] = new Turn(18 * b - 34 * h); p[BackR] = new Turn(18 * b - 30 * h);
                return p;
            };
            return r;
        }

        static Rig Crocodile()
        {
            var r = new Rig(26).Add(Body, None, 0, 0.12f, 0, 4, 5, 10, 11, 13, 15, 18, 19, 20, 21, 22, 23, 24, 25).Add(Head, Body, 0, 0.16f, 0.46f, 7, 12, 14, 16, 17)
                .Add(JawUp, Head, 0, 0.15f, 0.60f, 8, 9).Add(JawLow, Head, 0, 0.10f, 0.60f, 6)
                .Add(BackL, Body, -0.13f, 0.13f, -0.32f, 0).Add(FrontL, Body, -0.13f, 0.13f, 0.26f, 1).Add(BackR, Body, 0.13f, 0.13f, -0.32f, 2).Add(FrontR, Body, 0.13f, 0.13f, 0.26f, 3);
            r.Walk = 0.5f; r.Run = 0.9f; r.StandSeconds = 5; r.StandFrames = 48;
            r.Pose = (clip, t) =>
            {
                var p = new Pose { TailAt = t };
                float s = S(t);
                if (clip == Clip.Work)
                {
                    float b = Lift(t), h = Hit(t); // wide open, and shut on the prey with a shake
                    p[Body] = new Turn(0, 0, 0.02f, -0.06f * b + 0.24f * h); p[Head] = new Turn(10 * b, 10 * h * S(4 * t)); p[JawUp] = new Turn(44 * b); p[JawLow] = new Turn(-10 * b);
                    p[FrontL] = p[BackL] = new Turn(0, 24 * h); p[FrontR] = p[BackR] = new Turn(0, -24 * h);
                    p.TailBend = 30;
                }
                else if (clip == Clip.Stand) { p[JawUp] = new Turn(12 + 4 * s); p[Head] = new Turn(0, 4 * s); p.TailBend = 9; }
                else
                {
                    float k = clip == Clip.Run ? 1.35f : 1;
                    p[Body] = new Turn(0, 5 * k * s, 0.02f); p[Head] = new Turn(0, -7 * k * s); p[JawUp] = new Turn(3);
                    p[FrontL] = p[FrontR] = new Turn(0, -28 * k * s); p[BackL] = p[BackR] = new Turn(0, 28 * k * s);
                    p.TailBend = 26 * k;
                }
                return p;
            };
            return r;
        }

        static Rig WildElephant()
        {
            var r = Legs(new Rig(19), 0.20f, 0.64f, -0.46f, 0.34f, new[] { 0, 2 }, new[] { 1, 3 }, new[] { 4, 6 }, new[] { 5, 7 })
                .Add(Body, None, 0, 0.64f, 0, 10).Add(Head, Body, 0, 1.10f, 0.52f, 11, 12, 13, 16, 17, 18).Add(Tail, Body, 0, 1f, -0.72f, 9)
                .Add(Trunk, Head, 0, 1f, 0.97f, 8).Add(EarL, Head, -0.24f, 1.1f, 0.46f, 14).Add(EarR, Head, 0.24f, 1.1f, 0.46f, 15);
            r.Walk = 1.04f; r.Run = 1.5f; r.StandSeconds = 5; r.StandFrames = 48;
            r.Pose = (clip, t) =>
            {
                var p = new Pose();
                float s = S(t), ears;
                if (clip == Clip.Work)
                {
                    float b = Lift(t), h = Hit(t); // the head goes down, and the trunk swings up
                    p[Body] = new Turn(5 * b - 4 * h, 0, 0, -0.08f * b + 0.22f * h); p[Head] = new Turn(-20 * b + 20 * h); p[Tail] = new Turn(-35 * h);
                    p[FrontL] = new Turn(-8 * b + 24 * h); p[FrontR] = new Turn(-8 * b + 14 * h); p[BackL] = new Turn(6 * b - 22 * h); p[BackR] = new Turn(6 * b - 26 * h);
                    p.TrunkCurl = -30 * b + 125 * h;
                    ears = 45 * (b + h);
                }
                else if (clip == Clip.Stand)
                {
                    p[Body] = new Turn(0, roll: 1.2f * s); p[Head] = new Turn(-2 * s, 6 * s); p[Tail] = new Turn(0, 24 * S(3 * t));
                    p.TrunkCurl = 18 + 14 * s; p.TrunkSide = 16 * S(2 * t);
                    ears = 38 * (0.5f + 0.5f * S(3 * t));
                }
                else
                {
                    float k = clip == Clip.Run ? 1.5f : 1, a = 24 * k * s, b = 24 * k * C(t); // one foot after another
                    p[FrontL] = new Turn(a); p[BackR] = new Turn(b); p[FrontR] = new Turn(-a); p[BackL] = new Turn(-b);
                    p[Body] = new Turn(0, 0, 0.015f * k * Mathf.Abs(C(2 * t)), 0, 1.5f * s); p[Head] = new Turn(-3 * k * S(2 * t)); p[Tail] = new Turn(0, 14 * s);
                    p.TrunkCurl = clip == Clip.Run ? 70 : 14 * s;
                    ears = 18 * k * (0.5f + 0.5f * s);
                }
                p[EarL] = new Turn(0, -ears); p[EarR] = new Turn(0, ears);
                return p;
            };
            return r;
        }
    }
}
