using System.Numerics;

namespace Carve.Core;

/// <summary>
/// The atomic edits (M-39, T-251): one call per element says both what the edit makes and where it came from, so the
/// geometry (<see cref="PolygonMesh.Edit"/>) and its provenance (<see cref="EditProvenance"/>) are built as one list.
/// Make one on the mesh before the edit, call the atoms, then <see cref="Commit"/>.
/// </summary>
/// <remarks>
/// Ids are handed out in the order the atoms are called, appended after every slot of the source mesh, tombstones too, as
/// <see cref="PolygonMesh.Edit"/> hands them out: a new vertex (<see cref="Blend"/>, <see cref="Offset"/>, each vertex of a
/// <see cref="Split"/>'s chain) takes the next vertex id, a new face (<see cref="AddFace"/>) the next face id. An atom
/// refuses at once, with an <see cref="ArgumentException"/>, what it can know on its own (an unknown or removed id, a
/// vertex placed twice, a face rewritten twice, a split of a pair that is no edge): that is a bug in the edit, never an
/// agent's mistake. Everything else is <see cref="PolygonMesh.Edit"/>'s validation, run once by <see cref="Commit"/>.
/// </remarks>
public sealed class MeshEditor
{
    private readonly PolygonMesh _source;
    private readonly LayerRegistry _layers;
    private readonly EditProvenance _provenance = new();
    private readonly SortedDictionary<int, Vector3> _placed = [];
    private readonly SortedDictionary<int, Face> _reshaped = [];
    private readonly HashSet<int> _rewritten = [];
    private readonly List<Vector3> _addedVertices = [];
    private readonly List<Face> _addedFaces = [];
    private readonly SortedSet<int> _removedVertices = [];
    private readonly SortedSet<int> _removedFaces = [];
    // The live faces on each edge, kept from the first Split on so a split finds its faces without a scan of every face.
    private Dictionary<(int, int), HashSet<int>>? _edgeFaces;

    /// <summary>An editor of <paramref name="source"/>, which is never changed. <paramref name="layers"/> are the layers
    /// <see cref="Commit"/> carries, <see cref="LayerRegistry.Standard"/> unless given (a test registers its own).</summary>
    public MeshEditor(PolygonMesh source, LayerRegistry? layers = null)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _layers = layers ?? LayerRegistry.Standard;
    }

    private int VertexCount => _source.Vertices.Count + _addedVertices.Count;

    private int FaceCount => _source.Faces.Count + _addedFaces.Count;

    /// <summary>A new vertex at <paramref name="position"/>, a blend of <paramref name="sources"/> (<see cref="VertexOrigin.Blend"/>). Returns its id.</summary>
    public int Blend(Stencil sources, Vector3 position)
    {
        ArgumentNullException.ThrowIfNull(sources);
        foreach (var (v, _) in sources.Terms) LiveVertex(v, nameof(sources));
        return AddVertex(position, VertexOrigin.Blend(sources));
    }

    /// <summary>A new vertex at <paramref name="position"/>, <paramref name="source"/> offset in space (<see cref="VertexOrigin.Offset"/>: an extrude's ring). Returns its id.</summary>
    public int Offset(int source, Vector3 position)
    {
        LiveVertex(source, nameof(source));
        return AddVertex(position, VertexOrigin.Offset(source));
    }

    /// <summary>
    /// Existing vertex <paramref name="vertex"/> moved to <paramref name="position"/>: each layer's move rule runs on it.
    /// With <paramref name="remade"/> it is also re-made as that blend of live vertices, new ones included with their values as made
    /// (subdivide's vertex points), so a layer's move rule gets <see cref="VertexOrigin.Blend"/> of it. A vertex is placed once.
    /// </summary>
    public void Place(int vertex, Vector3 position, Stencil? remade = null)
    {
        SourceVertex(vertex, nameof(vertex));
        if (_placed.ContainsKey(vertex)) throw new ArgumentException($"vertices[{vertex}] is placed already", nameof(vertex));
        if (remade is not null)
        {
            foreach (var (v, _) in remade.Terms) LiveVertex(v, nameof(remade));
            _provenance.Vertex(vertex, VertexOrigin.Blend(remade));
        }
        _placed[vertex] = position;
    }

    /// <summary>A new face, <paramref name="face"/> (ids in the edited mesh, so it may use new vertices), from <paramref name="origin"/>. Returns its id.</summary>
    public int AddFace(Face face, FaceOrigin origin)
    {
        ArgumentNullException.ThrowIfNull(origin);
        CheckFace(face, origin);
        var id = FaceCount;
        _addedFaces.Add(face);
        IndexFace(id, face, add: true);
        _provenance.Face(id, origin);
        return id;
    }

    /// <summary>A new face from no face: it starts at the defaults (no colour, material, groups or corner values), as a
    /// plane cut's cap or a bridge's quad. Its ids are handed out as <see cref="AddFace(Face, FaceOrigin)"/> does.</summary>
    public int AddFace(Face face)
    {
        CheckFace(face, null);
        var id = FaceCount;
        _addedFaces.Add(face);
        IndexFace(id, face, add: true);
        return id;
    }

    /// <summary>Face <paramref name="face"/>'s loops rewritten as <paramref name="loop"/>, its corners from <paramref name="origin"/>; the face keeps its id. A face is rewritten once.</summary>
    public void Rewrite(int face, Face loop, FaceOrigin origin)
    {
        ArgumentNullException.ThrowIfNull(origin);
        RewriteCore(face, loop, origin);
    }

    /// <summary>A live face's loops replaced with no origin said: it keeps its id and what the layers' reshape rules keep
    /// for an id that is no one's copy (decimate's collapsed triangles).</summary>
    public void Rewrite(int face, Face loop) => RewriteCore(face, loop, null);

    private void RewriteCore(int face, Face loop, FaceOrigin? origin)
    {
        LiveFace(face, nameof(face));
        CheckFace(loop, origin);
        if (!_rewritten.Add(face)) throw new ArgumentException($"faces[{face}] is rewritten already", nameof(face));
        SetFace(face, loop);
        if (origin is not null) _provenance.Face(face, origin);
    }

    /// <summary>
    /// Edge <paramref name="a"/>-<paramref name="b"/> of the mesh before the edit split by a chain of new vertices, given
    /// from <paramref name="a"/> toward <paramref name="b"/>, each a blend of its stencil at its position. The chain goes
    /// into every live face that has the edge, after the edge's first end in that loop's own order (so a loop keeps its
    /// first corner), and the split is recorded (<see cref="EditProvenance.Split"/>). A face of the mesh before the edit
    /// that the edit has not given an origin takes its corners by vertex from itself. Returns the chain's ids, from
    /// <paramref name="a"/>.
    /// </summary>
    public IReadOnlyList<int> Split(int a, int b, IReadOnlyList<(Stencil Sources, Vector3 Position)> chain)
    {
        ArgumentNullException.ThrowIfNull(chain);
        SourceVertex(a, nameof(a));
        SourceVertex(b, nameof(b));
        if (chain.Count == 0) throw new ArgumentException($"the split of {a}-{b} has no vertex", nameof(chain));
        var key = (Math.Min(a, b), Math.Max(a, b));
        EdgeFaces();
        var faces = _edgeFaces!.GetValueOrDefault(key)?.Order().ToArray() ?? [];
        if (faces.Length == 0)
            throw new ArgumentException($"{a}-{b} is not an edge of a live face", nameof(b));

        var ids = SplitVertices(a, b, chain);
        var fromLo = a < b ? ids.ToList() : Enumerable.Reverse(ids).ToList();
        var chains = new Dictionary<(int Lo, int Hi), List<int>> { [key] = fromLo };
        foreach (var f in faces)
        {
            var face = Current(f);
            var changed = false;
            SetFace(f, new Face(FaceSplit.Insert(face.Loop, chains, ref changed), face.Holes.Select(h => FaceSplit.Insert(h, chains, ref changed))));
            if (f < _source.Faces.Count && !_provenance.Faces.ContainsKey(f)) _provenance.Face(f, new FaceOrigin(f, CornerOriginKind.Vertex));
        }
        return ids;
    }

    /// <summary>
    /// <see cref="Split"/>'s vertices and record without its faces: for an edit that rewrites every face on the edge itself
    /// (subdivide), so the chain is not put into a loop only to be rewritten. The edge is not checked.
    /// </summary>
    internal IReadOnlyList<int> SplitVertices(int a, int b, IReadOnlyList<(Stencil Sources, Vector3 Position)> chain)
    {
        SourceVertex(a, nameof(a));
        SourceVertex(b, nameof(b));
        var ids = chain.Select(c => Blend(c.Sources, c.Position)).ToArray();
        _provenance.Split(a, b, ids);
        return ids;
    }

    /// <summary>Face <paramref name="face"/> of the mesh before the edit made a tombstone: exactly it (what a delete takes with it is <see cref="MeshDelete.Closure"/>'s rule).</summary>
    public void RemoveFace(int face)
    {
        if (face >= _source.Faces.Count) throw new ArgumentException($"faces[{face}] is not a face of the mesh before the edit", nameof(face));
        LiveFace(face, nameof(face));
        IndexFace(face, Current(face), add: false);
        _removedFaces.Add(face);
    }

    /// <summary>Vertex <paramref name="vertex"/> of the mesh before the edit made a tombstone: exactly it. A live face left using it is refused at <see cref="Commit"/>.</summary>
    public void RemoveVertex(int vertex)
    {
        SourceVertex(vertex, nameof(vertex));
        _removedVertices.Add(vertex);
    }

    /// <summary>
    /// Edge <paramref name="a"/>-<paramref name="b"/> of the edited mesh made from <paramref name="sources"/>, edges of the
    /// mesh before the edit (T-255: a bevel's rim, a corner patch's edge): each edge layer's create rule gives its value
    /// from theirs (<see cref="EditProvenance.EdgeFrom"/>). Said again, the later sources stand.
    /// </summary>
    public void EdgeFrom(int a, int b, IReadOnlyList<(int A, int B)> sources, bool hard = true)
    {
        ArgumentNullException.ThrowIfNull(sources);
        LiveVertex(a, nameof(a));
        LiveVertex(b, nameof(b));
        if (a == b) throw new ArgumentException($"{a}-{b} is no edge", nameof(b));
        if (sources.Count == 0) throw new ArgumentException($"the edge {a}-{b} has no source", nameof(sources));
        foreach (var (p, q) in sources)
            if (!_source.Topology.TryGetEdge(p, q, out _))
                throw new ArgumentException($"{p}-{q} is not an edge of the mesh before the edit", nameof(sources));
        _provenance.EdgeFrom(a, b, sources, hard);
    }

    /// <summary>Edge <paramref name="a"/>-<paramref name="b"/> of the edited mesh is marked (T-313: a solidify's rim lip,
    /// hard whatever it was): each edge layer with a marked value gives it, after its other rules (<see cref="EditProvenance.Mark"/>).</summary>
    public void MarkEdge(int a, int b)
    {
        LiveVertex(a, nameof(a));
        LiveVertex(b, nameof(b));
        if (a == b) throw new ArgumentException($"{a}-{b} is no edge", nameof(b));
        _provenance.Mark(a, b);
    }

    /// <summary>
    /// The edit: <see cref="PolygonMesh.Edit"/> run once on everything the atoms said, and every layer carried from their
    /// provenance. <c>MovedVertices</c>, <c>NewVertices</c>, <c>NewFaces</c> and <c>Deleted</c> come from the atoms,
    /// ascending; <paramref name="extruded"/> and <paramref name="split"/> are the edit's own extras. On refusal each
    /// error is passed through <paramref name="remap"/>, when given, to name it by what the edit was asked (as an
    /// extrude names a wall by its source face).
    /// </summary>
    public EditResult Commit(IReadOnlyList<ExtrudedFace>? extruded = null, IReadOnlyList<SplitFace>? split = null,
        Func<MeshError, MeshError>? remap = null) => Commit(extruded, split, remap, validate: true);

    /// <summary>As above; with <paramref name="validate"/> false the mesh is joined unchecked (<see cref="PolygonMesh.Assemble"/>),
    /// for a level of subdivide that the next level, or the last commit, checks. A removal is refused in that case.</summary>
    internal EditResult Commit(IReadOnlyList<ExtrudedFace>? extruded, IReadOnlyList<SplitFace>? split,
        Func<MeshError, MeshError>? remap, bool validate)
    {
        MeshResult result;
        if (validate) result = _source.Edit(_placed, _reshaped, _addedVertices, _addedFaces, _removedVertices, _removedFaces);
        else
        {
            // This path joins no tombstones, so a removal here would be reported in Deleted and not made (RV-164).
            if (_removedVertices.Count > 0 || _removedFaces.Count > 0)
                throw new InvalidOperationException("an unchecked commit takes no removals");
            var verts = _source.Vertices.ToArray();
            foreach (var (v, p) in _placed) verts[v] = p;
            var faces = _source.Faces.ToArray();
            foreach (var (f, face) in _reshaped) faces[f] = face;
            var was = Enumerable.Range(0, verts.Length).Select(_source.IsVertexDeleted).ToArray();
            result = new MeshResult(PolygonMesh.Assemble([.. verts, .. _addedVertices], [.. faces, .. _addedFaces],
                deletedVertices: [.. was, .. new bool[_addedVertices.Count]]), []);
        }
        if (!result.Succeeded) return EditResult.Refused(remap is null ? result.Errors : result.Errors.Select(remap).ToArray());
        var deleted = _removedVertices.Count == 0 && _removedFaces.Count == 0
            ? DeletedElements.None
            : new DeletedElements(_removedVertices.ToArray(), _removedFaces.ToArray());
        return EditResult.Made(_layers.Carry(_source, result.Mesh!, _provenance), _placed.Keys.ToArray(),
            Enumerable.Range(_source.Vertices.Count, _addedVertices.Count).ToArray(),
            Enumerable.Range(_source.Faces.Count, _addedFaces.Count).ToArray(), deleted, split, extruded);
    }

    private int AddVertex(Vector3 position, VertexOrigin origin)
    {
        var id = VertexCount;
        _addedVertices.Add(position);
        _provenance.Vertex(id, origin);
        return id;
    }

    private void LiveVertex(int v, string param)
    {
        if (v < 0 || v >= VertexCount) throw new ArgumentException($"there is no vertex {v}: ids run 0..{VertexCount - 1}", param);
        if (_removedVertices.Contains(v) || (v < _source.Vertices.Count && _source.IsVertexDeleted(v)))
            throw new ArgumentException($"vertices[{v}] is removed", param);
    }

    private void SourceVertex(int v, string param)
    {
        if (v >= _source.Vertices.Count) throw new ArgumentException($"vertices[{v}] is not a vertex of the mesh before the edit", param);
        LiveVertex(v, param);
    }

    private void LiveFace(int f, string param)
    {
        if (f < 0 || f >= FaceCount) throw new ArgumentException($"there is no face {f}: ids run 0..{FaceCount - 1}", param);
        if (_removedFaces.Contains(f) || (f < _source.Faces.Count && _source.Faces[f].IsDeleted))
            throw new ArgumentException($"faces[{f}] is removed", param);
    }

    /// <summary>A face's ids are live vertices now, and its origin's faces live faces of the mesh before the edit.</summary>
    private void CheckFace(Face face, FaceOrigin? origin)
    {
        ArgumentNullException.ThrowIfNull(face);
        if (face.IsDeleted) throw new ArgumentException("a face of no corners", nameof(face));
        foreach (var v in face.Corners) LiveVertex(v, nameof(face));
        foreach (var f in origin is null ? [] : (origin.Joined ?? []).Prepend(origin.Face))
            if (_source.FaceProblem(f) is { } problem) throw new ArgumentException($"faces[{f}]: {problem}", nameof(origin));
    }

    private IEnumerable<int> LiveFaceIds() =>
        Enumerable.Range(0, FaceCount).Where(f => !_removedFaces.Contains(f) && !Current(f).IsDeleted);

    private Face Current(int f) =>
        f >= _source.Faces.Count ? _addedFaces[f - _source.Faces.Count] : _reshaped.GetValueOrDefault(f) ?? _source.Faces[f];

    private void SetFace(int f, Face face)
    {
        IndexFace(f, Current(f), add: false);
        IndexFace(f, face, add: true);
        if (f >= _source.Faces.Count) _addedFaces[f - _source.Faces.Count] = face;
        else _reshaped[f] = face;
    }

    private Dictionary<(int, int), HashSet<int>> EdgeFaces()
    {
        if (_edgeFaces is not null) return _edgeFaces;
        _edgeFaces = [];
        foreach (var f in LiveFaceIds()) IndexFace(f, Current(f), add: true);
        return _edgeFaces;
    }

    /// <summary>Puts face <paramref name="f"/> (as <paramref name="face"/>) on, or takes it off, every edge it has, once the index is made.</summary>
    private void IndexFace(int f, Face face, bool add)
    {
        if (_edgeFaces is null) return;
        foreach (var loop in face.Holes.Prepend(face.Loop))
            for (var i = 0; i < loop.Count; i++)
            {
                var key = (Math.Min(loop[i], loop[(i + 1) % loop.Count]), Math.Max(loop[i], loop[(i + 1) % loop.Count]));
                if (add) { if (!_edgeFaces.TryGetValue(key, out var on)) _edgeFaces[key] = on = []; on.Add(f); }
                else if (_edgeFaces.TryGetValue(key, out var on)) on.Remove(f);
            }
    }
}
