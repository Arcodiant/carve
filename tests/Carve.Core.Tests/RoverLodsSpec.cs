using System.Numerics;

namespace Carve.Rover;

/// <summary>
/// M-12's rover (the agreed sample, 2026-12-15) as data, over <see cref="RoverSpec"/>, which it extends and does not edit: the
/// rover refined one level further (level 2), given three LODs and its blockout as the collision level. Typed once here; the
/// scenario links this file and <c>RoverSpec.cs</c> and sends the same numbers through the tools, and
/// <c>RoverLodsSpec.Model.cs</c> (Core's tests only) builds it from <c>Model</c> calls.
/// <para>
/// Numbers the sketch does not give, chosen by T-331 and named once here: the wheel is 24-sided (the sketch's number), with
/// the hub boss of <see cref="RoverSpec"/> (inset 0.25, height 0.05) and a lug ring on its cap: an inset of 0.04 and a recess of
/// 0.03, so the boss is a light rim round a dark dish. The cab's side windows are an inset of 0.12 and a recess of 0.03 on +Z
/// and -Z (0.56 by 0.36 m on a 0.8 by 0.6 m face, well inside it), in a glass blue. The wheel's lug ring, the windows and their
/// colours are the only level 2 geometry; the Chassis and the Mast stay at level 0 and the Lamp at level 1.
/// </para>
/// </summary>
internal static class RoverLodsSpec
{
    public const string Glass = "#3E5C76";

    public const float LugInset = 0.04f, LugDepth = 0.03f, WindowInset = 0.12f, WindowDepth = 0.03f;

    /// <summary>The wheel's level 2 mesh: a 24-sided prism, defined over the 16-sided one after level 1 is kept.</summary>
    public static readonly RoverSpec.Shape Wheel24 = RoverSpec.Wheel(24);

    // A box's faces: 0 -z, 1 +z. An extrude keeps the face it is on as the new cap, and appends its walls.
    public const int BoxMinusZ = 0, BoxPlusZ = 1;

    /// <summary>The level 2 extrudes, in order: the wheel's boss and lug ring, then the cab's two windows (the windscreen is level 1's).</summary>
    public static readonly RoverSpec.Cut[] Edits =
    [
        new("Wheel_FL", RoverSpec.WheelHubCap, 0, RoverSpec.BossInset),
        new("Wheel_FL", RoverSpec.WheelHubCap, RoverSpec.BossHeight, 0),
        new("Wheel_FL", RoverSpec.WheelHubCap, 0, LugInset),
        new("Wheel_FL", RoverSpec.WheelHubCap, -LugDepth, 0),
        new("Cab", BoxPlusZ, 0, WindowInset),
        new("Cab", BoxPlusZ, -WindowDepth, 0),
        new("Cab", BoxMinusZ, 0, WindowInset),
        new("Cab", BoxMinusZ, -WindowDepth, 0),
    ];

    /// <summary>
    /// The 24-sided wheel's faces: 26 (two caps and 24 sides), the boss inset's ring 26..49, the boss's walls 50..73, the lug
    /// inset's ring 74..97 (the rim's top) and the dish's walls 98..121; the cap (1) is the dish's floor. 122 in all.
    /// </summary>
    public const int WheelFaces = 122;

    public static readonly int[] BossRimFaces = [.. Enumerable.Range(50, 48)];

    /// <summary>
    /// The cab's faces after the windscreen (14: 0..5 the box, 6..9 the inset, 10..13 the recess): +Z's inset ring 14..17 and
    /// recess walls 18..21, -Z's ring 22..25 and walls 26..29. 30 in all. The glass is each window's floor and walls.
    /// </summary>
    public const int CabFaces = 30;

    public static readonly int[] GlassFaces = [BoxPlusZ, .. Enumerable.Range(18, 4), BoxMinusZ, .. Enumerable.Range(26, 4)];

    public static readonly RoverSpec.Paint[] Paint =
    [
        new("Wheel_FL", [.. Enumerable.Range(0, WheelFaces)], RoverSpec.DarkGrey),
        new("Wheel_FL", BossRimFaces, RoverSpec.LightGrey),
        new("Cab", GlassFaces, Glass),
    ];

    /// <summary>The parts refined and kept at level 2.</summary>
    public static readonly string[] RefinedParts = ["Cab", "Wheel_FL"];

    /// <summary>One cut of an LOD, as <c>define_lod</c> takes it: a part or a depth, to a level or dropped.</summary>
    public sealed record CutSpec(string? Part, int? Depth, int? Level, bool Drop);

    /// <summary>One LOD: its number, its budget and its cuts. LOD 0 is the live model.</summary>
    public sealed record LodSpec(int Lod, int Budget, CutSpec[] Cuts, int Triangles);

    /// <summary>
    /// The LODs with the triangles each draws, counted by hand (a part's triangles are the sum of its faces' n - 2):
    /// <list type="bullet">
    /// <item>Chassis, Mast: a box, 12. Cab at level 2: 12 + 16 (windscreen) + 16 + 16 (two windows) = 60; at level 0, 12.</item>
    /// <item>Lamp at level 1: 12 + 16 = 28 (level 0: 12).</item>
    /// <item>Wheel at level 2: caps 22 + 22, sides 48, boss ring 48, boss walls 48, lug ring 48, dish walls 48 = 284, and the floor
    /// is the cap (counted); so 22 + 48 + 48 + 48 + 48 + 48 + 22 = 284. At level 1 (16-sided): 14 + 14 + 32 * 3 = 124. At level 0
    /// (8-sided): 6 + 6 + 16 = 28.</item>
    /// <item>LOD 0: 12 + 60 + 12 + 28 + 4 * 284 = 1 248. LOD 1: wheels at level 1, 12 + 60 + 12 + 28 + 4 * 124 = 608.
    /// LOD 2: all level 0 and no Lamp, 12 + 12 + 12 + 4 * 28 = 148.</item>
    /// </list>
    /// </summary>
    public static readonly LodSpec[] LodList =
    [
        new(0, 1500, [], 1248),
        new(1, 700, [new("Axle_F", null, 1, false), new("Axle_R", null, 1, false)], 608),
        new(2, 200, [new(null, 0, 0, false), new("Lamp", null, null, true)], 148),
    ];

    /// <summary>The collision level: the blockout's boxes and 8-sided wheels, the Lamp included though LOD 2 drops it.</summary>
    public const int CollisionLevel = 0;

    public const int CollisionParts = 8, CollisionMostPoints = 16;
}
