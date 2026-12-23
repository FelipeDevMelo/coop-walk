using Godot;
using System.Collections.Generic;
using System.Linq;
using CoopWalk.Levels.Elements;

namespace CoopWalk.Bots;

/// <summary>
/// Walkable map for the bots, baked at runtime from the level's static geometry on the host (clients do
/// not simulate bots). Only nodes in the "nav_geometry" group are baked, so stones and hidden platforms
/// (which change at runtime) never end up in the map. Closed doors are cut out of it, and the map is
/// baked again whenever a door opens or closes. Static bodies are parsed through their
/// collision shapes and CSG blocks through their baked collision shape: both are CPU-side data, unlike
/// visual meshes, whose readback from the GPU stalls rendering (and returns nothing when headless). Bots ask it for a path and fall back to
/// straight-line steering when there is none, so a level without the group still plays as before.
/// </summary>
public partial class BotNavigation : Node3D
{
    public const string GeometryGroup = "nav_geometry";

    /// <summary>
    /// Extra collision layer a code-built static body needs to be baked. CSG blocks must not have it:
    /// the server would read their visual meshes back from the GPU, and they are added by hand anyway.
    /// </summary>
    public const uint BakedBodyLayer = 1u << 19;

    private NavigationRegion3D _region;
    private NavigationMeshSourceGeometryData3D _static; // the level without its doors, parsed once
    private NavigationMesh _settings;
    private readonly List<Door> _doors = new();
    private string _bakedDoors = "";
    private bool _rebaking;

    /// <summary>Number of walkable polygons in the current map (0: no map, bots steer straight).</summary>
    public int Polygons { get; private set; }

    /// <summary>
    /// Bakes the map for a newly loaded level. Call on the host only. The bake waits one frame: CSG blocks
    /// only build their shape after entering the tree, and a bake before that would see no geometry.
    /// </summary>
    public void Bake(Level level)
    {
        Polygons = 0;
        _static = null;
        if (_region != null)
        {
            _region.QueueFree();
            _region = null;
        }
        Callable.From(() => BakeNow(level)).CallDeferred();
    }

    private void BakeNow(Level level)
    {
        if (!IsInstanceValid(level) || !level.IsInsideTree()) return; // replaced by another level meanwhile
        if (_region != null)
        {
            _region.QueueFree();
            _region = null;
        }
        Polygons = 0;

        var mesh = new NavigationMesh
        {
            // Roughly a fairy's capsule: radius keeps bots off walls, max climb is one small step
            AgentRadius = 0.5f,
            AgentHeight = 2.0f,
            AgentMaxClimb = 0.5f,
            AgentMaxSlope = 50f,
            CellSize = 0.25f,
            CellHeight = 0.25f,
            GeometryParsedGeometryType = NavigationMesh.ParsedGeometryType.StaticColliders,
            GeometrySourceGeometryMode = NavigationMesh.SourceGeometryMode.GroupsWithChildren,
            GeometrySourceGroupName = GeometryGroup,
            GeometryCollisionMask = BakedBodyLayer,
        };

        var source = new NavigationMeshSourceGeometryData3D();
        NavigationServer3D.ParseSourceGeometryData(mesh, source, level);
        AddCsgBlocks(level, source, inGroup: false);
        if (!source.HasData()) return;
        _settings = (NavigationMesh)mesh.Duplicate();
        _static = source;
        _doors.Clear();
        _doors.AddRange(level.FindChildren("*", "", true, false).OfType<Door>());
        foreach (var door in _doors)
            if (door.WalkableWhenOpen is { Length: > 0 } faces) source.AddFaces(faces, door.ClosedTransform);
        _bakedDoors = DoorState();
        NavigationServer3D.BakeFromSourceGeometryData(mesh, WithClosedDoors());
        Polygons = mesh.GetPolygonCount();
        var v = mesh.GetVertices();
        var lo = new Vector3(1e9f, 1e9f, 1e9f); var hi = -lo;
        foreach (var p in v) { lo = lo.Min(p); hi = hi.Max(p); }
        GD.Print($"Bot navigation: {Polygons} polygons, bounds {lo} to {hi}");
        if (Polygons == 0) return;

        _region = new NavigationRegion3D { NavigationMesh = mesh };
        AddChild(_region);
    }

    private string DoorState() =>
        string.Concat(_doors.Select(d => IsInstanceValid(d) && !d.Open ? '1' : '0'));

    private NavigationMeshSourceGeometryData3D WithClosedDoors()
    {
        var source = new NavigationMeshSourceGeometryData3D();
        source.Merge(_static);
        foreach (var door in _doors.Where(d => IsInstanceValid(d) && !d.Open))
        {
            var box = door.ClosedTransform;
            var half = door.Size / 2;
            var corners = new[]
            {
                box * new Vector3(-half.X, 0, -half.Z), box * new Vector3(half.X, 0, -half.Z),
                box * new Vector3(half.X, 0, half.Z), box * new Vector3(-half.X, 0, half.Z),
            };
            source.AddProjectedObstruction(corners, corners[0].Y - 0.5f, door.Size.Y + 0.5f, false);
        }
        return source;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_static == null || _rebaking) return;
        string state = DoorState();
        if (state == _bakedDoors) return;
        _bakedDoors = state;
        _rebaking = true;
        // Off the main thread: a door opening must not freeze the game
        var mesh = (NavigationMesh)_settings.Duplicate();
        var from = _static;
        NavigationServer3D.BakeFromSourceGeometryDataAsync(mesh, WithClosedDoors(), Callable.From(() =>
        {
            _rebaking = false;
            if (_static != from) return; // another level was loaded meanwhile
            Polygons = mesh.GetPolygonCount();
            if (_region == null)
            {
                _region = new NavigationRegion3D();
                AddChild(_region);
            }
            _region.NavigationMesh = mesh;
        }));
    }

    /// <summary>Adds every CSG block under a "nav_geometry" node (code-built static bodies are parsed by the server).</summary>
    private static void AddCsgBlocks(Node node, NavigationMeshSourceGeometryData3D source, bool inGroup)
    {
        inGroup |= node.IsInGroup(GeometryGroup);
        if (inGroup && node is CsgShape3D { Visible: true } csg && csg.IsRootShape())
        {
            var faces = csg.BakeCollisionShape()?.GetFaces();
            if (faces is { Length: > 0 }) source.AddFaces(faces, csg.GlobalTransform);
        }
        foreach (var child in node.GetChildren()) AddCsgBlocks(child, source, inGroup);
    }

    /// <summary>A walkable route between two points, or an empty array when there is no map or no route.</summary>
    public Vector3[] FindPath(Vector3 from, Vector3 to)
    {
        if (_region == null || !_region.IsInsideTree()) return System.Array.Empty<Vector3>();
        return NavigationServer3D.MapGetPath(_region.GetNavigationMap(), from, to, true);
    }

    /// <summary>The place on the map nearest to a point, or null when there is no map.</summary>
    public Vector3? Nearest(Vector3 point) =>
        _region == null || !_region.IsInsideTree() ? null : NavigationServer3D.MapGetClosestPoint(_region.GetNavigationMap(), point);
}
