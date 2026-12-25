using Godot;
using System.Collections.Generic;

namespace CoopWalk.Fairies;

/// <summary>
/// The long spines Jaru grows from the old mandacaru's fruit, over the short ones painted on her model:
/// spread over the surface of her body and head, each following its bone. They show whether she can cling.
/// </summary>
public sealed class JaruSpines
{
    private const float Apart = 0.2f, Length = 0.2f; // in the model's own units
    private const double GrowSeconds = 1.6;

    private readonly List<Node3D> _spines = new();
    private float _grown = -1;

    public JaruSpines(Skeleton3D skeleton)
    {
        var mesh = new CylinderMesh { TopRadius = 0, BottomRadius = 0.017f, Height = Length, RadialSegments = 5, Rings = 0 };
        var pale = new StandardMaterial3D { AlbedoColor = new Color("FFF3D2"), EmissionEnabled = true, Emission = new Color("C9B27A"), EmissionEnergyMultiplier = 0.25f };
        var taken = new List<Vector3>();
        var holders = new Dictionary<int, BoneAttachment3D>();
        foreach (var child in skeleton.GetChildren())
        {
            if (child is not MeshInstance3D { Mesh: { } body } instance) continue;
            for (int s = 0; s < body.GetSurfaceCount(); s++)
            {
                if (body.SurfaceGetMaterial(s)?.ResourceName is not { } name || !name.Contains("Cactus")) continue;
                using var arrays = body.SurfaceGetArrays(s);
                var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                var bones = arrays[(int)Mesh.ArrayType.Bones].AsInt32Array();
                if (bones.Length == 0) continue;
                int per = bones.Length / points.Length;
                for (int i = 0; i < points.Length; i++)
                {
                    if (taken.Exists(t => t.DistanceTo(points[i]) < Apart)) continue;
                    taken.Add(points[i]);
                    int bone = instance.Skin is { } skin ? BoneOf(skeleton, skin, bones[i * per]) : bones[i * per];
                    if (!holders.TryGetValue(bone, out var holder))
                    {
                        holders[bone] = holder = new BoneAttachment3D { BoneName = skeleton.GetBoneName(bone) };
                        skeleton.AddChild(holder);
                    }
                    var spine = new Node3D
                    {
                        Transform = skeleton.GetBoneGlobalRest(bone).AffineInverse() * new Transform3D(new Basis(new Quaternion(Vector3.Up, normals[i].Normalized())), points[i]),
                    };
                    spine.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = pale, Position = Vector3.Up * Length * 0.45f });
                    holder.AddChild(spine);
                    _spines.Add(spine);
                }
            }
        }
    }

    private static int BoneOf(Skeleton3D skeleton, Skin skin, int bind)
    {
        int bone = skin.GetBindBone(bind);
        return bone >= 0 ? bone : skeleton.FindBone(skin.GetBindName(bind));
    }

    /// <summary>Grows or hides them, easing; the first call sets them at once.</summary>
    public void Step(bool grown, float dt)
    {
        float to = grown ? 1 : 0;
        if (Mathf.IsEqualApprox(_grown, to)) return;
        _grown = _grown < 0 ? to : Mathf.MoveToward(_grown, to, dt / (float)GrowSeconds);
        foreach (var spine in _spines)
        {
            spine.Visible = _grown > 0.01f;
            spine.Scale = Vector3.One * Mathf.Max(0.01f, _grown);
        }
    }
}
