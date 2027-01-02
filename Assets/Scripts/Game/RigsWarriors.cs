using System;
using UnityEngine;
using static Lakpura.Joint;

namespace Lakpura
{
    /// <summary>King Kavantissa, the young prince and the ten warriors. Their bodies differ, so the joints come from ChampionFrames.</summary>
    public static partial class Rigs
    {
        static Rig Warrior(string model)
        {
            var f = ChampionFrames.All[model];
            var r = new Rig(f.Joints.Length);
            if (f.Hip > 0)
                r.Add(Body, None, 0, f.Hip, 0).Add(Head, Body, 0, f.Neck, 0)
                    .Add(ArmTool, Body, -f.ShoulderX, f.ShoulderY, 0).Add(ArmFree, Body, f.ShoulderX, f.ShoulderY, 0)
                    .Add(LegB, None, -f.Leg, f.Hip, 0).Add(LegA, None, f.Leg, f.Hip, 0).Add(Tool, ArmTool, f.HandX, f.HandY, f.HandZ).Add(Cape, Body, 0, f.ShoulderY, -0.12f);
            else if (model == "Hero_Anula" || model == "Hero_Somadevi") r = Kuveni(f.Joints.Length);
            else if (model == "RoyalChariot")
            {
                // Two horses side by side step together. The car stays level behind them
                var horse = Horseman(f.Joints.Length);
                r = Legs(new Rig(f.Joints.Length), 0.13f, 0.47f, 0.21f, 0.87f, new int[0], new int[0], new int[0], new int[0])
                    .Add(Body, None, 0, 0.47f, 0.55f).Add(Head, Body, 0, 0.80f, 0.93f).Add(Tail, Body, 0, 0.76f, 0.11f).Add(Skirt, None, 0, 0, 0);
                r.Pose = horse.Pose; r.Walk = horse.Walk; r.Run = horse.Run;
            }
            else r = Horseman(f.Joints.Length);
            for (int i = 0; i < f.Joints.Length; i++) r.Pieces[i] = (Joint)Enum.Parse(typeof(Joint), f.Joints[i]);
            r.StandSeconds = 3.5f; r.StandFrames = 32;
            if (model == "Hero_Anula" || model == "Hero_Somadevi" || model == "RoyalChariot") return r;
            if (f.Hip > 0) r.Walk = r.Run = 0.96f * Mathf.Lerp(1f, f.Hip / 0.30f, 0.7f); // long legs take long steps

            var sword = Pandukabhaya().Pose;
            switch (model)
            {
                case "Hero_Velusumana": r.StandSeconds = 5; r.StandFrames = 64; break;
                case "Hero_Tanasiva":
                case "Hero_Phussadeva": r.Extras = Extras.Bow; r.Pose = Archer().Pose; break;
                case "Hero_Gemunu":
                case "Hero_Bharana":
                    var spear = Spearman().Pose;
                    bool runs = model == "Hero_Bharana";
                    r.Pose = (clip, t) =>
                    {
                        var p = spear(clip, t);
                        if (clip == Clip.Stand) p[ArmFree] = new Turn(-4 + 3 * S(t));
                        else if (clip == Clip.Work) { p[ArmFree] = new Turn(20 * Lift(t) - 30 * Hit(t)); var tool = p[Tool]; tool.Forward = -0.2f; p[Tool] = tool; }
                        else { p[ArmFree] = new Turn(-34 * S(t)); if (runs) Sprint(p, t); }
                        return p;
                    };
                    break;
                case "Hero_Suranimila": r.Pose = (clip, t) => { var p = sword(clip, t); if (Goes(clip)) Sprint(p, t); return p; }; break;
                case "Hero_Khanjadeva": r.Pose = (clip, t) => { var p = sword(clip, t); if (Goes(clip)) Limp(p, t); return p; }; break;
                case "Hero_Nandhimitta":
                case "Hero_Mahasona":
                case "Hero_Theraputtabhaya": r.Pose = (clip, t) => { var p = sword(clip, t); if (Goes(clip)) Stamp(p, t); return p; }; break;
                default: r.Pose = sword; break;
            }
            return r;
        }

        static bool Goes(Clip c) { return c != Clip.Stand && c != Clip.Work && c != Clip.Dance; }

        /// <summary>Leans into it, with long quick legs.</summary>
        static void Sprint(Pose p, float t)
        {
            p[LegA] = new Turn(54 * S(t)); p[LegB] = new Turn(-54 * S(t));
            p[Body] = new Turn(-15, -6 * S(t), 0.045f * Mathf.Abs(C(t))); p[Head] = new Turn(12);
        }

        /// <summary>Slow and heavy: the whole body rolls from foot to foot, and what he carries stays nearly still.</summary>
        static void Stamp(Pose p, float t)
        {
            p[LegA] = new Turn(32 * S(t)); p[LegB] = new Turn(-32 * S(t));
            p[Body] = new Turn(-4, -7 * S(t), 0.022f * Mathf.Abs(C(t)), 0, 4f * C(t)); p[ArmTool] = new Turn(5 * S(t));
        }

        /// <summary>The thin leg takes a short step, and the body dips over it while he leans on his staff.</summary>
        static void Limp(Pose p, float t)
        {
            float dip = Mathf.Max(0, S(t + 0.25f));
            p[LegA] = new Turn(40 * S(t)); p[LegB] = new Turn(-16 * S(t));
            p[Body] = new Turn(-4 - 8 * dip, -5 * S(t), 0.03f * (1 - dip), 0, 9f * dip); p[Head] = new Turn(4 + 5 * dip, 0, 0, 0, -6f * dip);
            p[ArmTool] = new Turn(18 * S(t)); p[Tool] = new Turn(-18 * S(t)); p[ArmFree] = new Turn(-30 * S(t));
        }
    }
}
