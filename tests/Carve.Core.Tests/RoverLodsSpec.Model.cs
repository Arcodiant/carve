using Carve.Core;

namespace Carve.Rover;

/// <summary>M-12's rover built from <see cref="Model"/> calls, from <see cref="RoverLodsSpec"/>'s data alone. Core-side only.</summary>
internal static class RoverLodsModel
{
    public static Model Build()
    {
        var model = RoverSpec.Build().With("Wheel_FL", RoverSpec.Mesh(RoverLodsSpec.Wheel24));
        foreach (var cut in RoverLodsSpec.Edits)
        {
            var done = MeshEdits.Extrude(model.Find(cut.Part)!, [cut.Face], cut.Distance, cut.Inset);
            model = model.With(cut.Part, done.Mesh ?? throw new InvalidOperationException(string.Join("; ", done.Errors)));
        }
        foreach (var paint in RoverLodsSpec.Paint)
        {
            var mesh = model.Find(paint.Part)!;
            model = model.With(paint.Part, mesh.WithStyle((mesh.Style ?? FaceStyle.None).WithColour(paint.Faces, paint.Colour)));
        }
        foreach (var name in RoverLodsSpec.RefinedParts) model = model.WithLevel(name, 2);
        foreach (var lod in RoverLodsSpec.LodList)
            model = model.WithLod(new Lod(lod.Lod)
            {
                Budget = lod.Budget,
                Cuts = [.. lod.Cuts.Select(c => new LodCut { Part = c.Part, Depth = c.Depth, Level = c.Level, Drop = c.Drop })],
            });
        return model.WithCollisionLevel(RoverLodsSpec.CollisionLevel, out var problem) ?? throw new InvalidOperationException(problem);
    }
}
