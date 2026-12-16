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
