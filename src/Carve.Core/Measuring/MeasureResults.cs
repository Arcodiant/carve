using System.Numerics;

namespace Carve.Core.Measuring;

/// <summary>
/// One face a ray of <see cref="Measure.Ray"/> meets (T-335), in the model's space.
/// </summary>
/// <param name="Part">The part the face belongs to.</param>
/// <param name="Mesh">The mesh the part shows (an instance's source).</param>
/// <param name="Face">The face's id in that mesh.</param>
/// <param name="Distance">Along the ray's unit direction, from its origin, in metres.</param>
/// <param name="Point">Where the ray meets the face.</param>
/// <param name="Normal">The unit normal of the face's triangle there, as placed (a part's scale is never mirroring).</param>
/// <param name="Front">True when the ray meets the face's front side (it runs against <paramref name="Normal"/>).</param>
public sealed record CastHit(string Part, string Mesh, int Face, float Distance, Vector3 Point, Vector3 Normal, bool Front);

/// <summary>A point on a placed part's surface: the part, the face of the mesh it shows, and the point in the model's space.</summary>
public sealed record SurfacePoint(string Part, int Face, Vector3 Point);

/// <summary>
/// The shortest distance between two placed surfaces (<see cref="Measure.Distance"/>, <see cref="Measure.Clearance"/>), in metres,
/// 0 when they touch or cross, with the nearest point on each.
/// </summary>
public sealed record PartDistance(float Distance, SurfacePoint A, SurfacePoint B);

/// <summary>
/// How far part A moves along an axis before it touches part B (<see cref="Measure.Gap(Model, string, string, Vector3)"/>), in
/// metres: 0 when they touch, negative when they already cross (by how far A must move against the axis until it meets B no
/// more). <see cref="A"/> is the contact point on A where A is now, <see cref="B"/> the one on B, so B.Point - A.Point is
/// <see cref="Gap"/> times the unit axis.
/// </summary>
public sealed record PartGap(float Gap, SurfacePoint A, SurfacePoint B);

/// <summary>
/// A face of A crossing a face of B (<see cref="Measure.Overlap"/>): A and B name the faces and one point where they cross (the
/// same point on both); <see cref="Depth"/> is how far each pierces the other's plane, the lesser of the two, in metres (over 1e-6).
/// </summary>
public sealed record Crossing(SurfacePoint A, SurfacePoint B, float Depth);

/// <summary>
/// Whether two placed parts cross or one lies inside the other (<see cref="Measure.Overlap"/>). <see cref="Crossings"/> counts the
/// crossing face pairs, <see cref="Pairs"/> lists the first 20 by A's face then B's, and <see cref="Deepest"/> is the deepest of all
/// (null when none). <see cref="AInsideB"/> is null when B is not closed (inside was not tested, open), never false for that;
/// likewise <see cref="BInsideA"/> for A. Touching (coplanar or along an edge) is not crossing. <see cref="Crosses"/> is true when a
/// face pair crosses or a point of one lies strictly inside the other where that one is closed (so also when one is wholly inside);
/// where the would-be container is open that point test is not run.
/// </summary>
public sealed record PartOverlap(int Crossings, IReadOnlyList<Crossing> Pairs, Crossing? Deepest, bool? AInsideB, bool? BInsideA, bool Crosses);
