using Godot;

namespace CoopWalk;

/// <summary>Something that can open a door: a pressure plate, a pollinated flower, ...</summary>
public interface ITrigger
{
    bool IsActive { get; }
}

/// <summary>Networking helpers shared by level objects.</summary>
public static class Net
{
    /// <summary>
    /// Set by the host: whether a peer has finished loading the level. Level objects only
    /// replicate to ready peers, so nobody receives data for nodes they have not created yet.
    /// </summary>
    public static System.Func<long, bool> IsPeerReady { get; set; } = _ => true;

    /// <summary>Creates a synchronizer for a host-owned level object, gated on <see cref="IsPeerReady"/>.</summary>
    public static MultiplayerSynchronizer LevelSync(SceneReplicationConfig.ReplicationMode mode, params string[] properties)
    {
        var config = new SceneReplicationConfig();
        foreach (var path in properties)
        {
            config.AddProperty(path);
            config.PropertySetReplicationMode(path, mode);
        }
        var sync = new MultiplayerSynchronizer { Name = "Sync", ReplicationConfig = config };
        sync.AddVisibilityFilter(Callable.From((long peer) => IsPeerReady(peer)));
        return sync;
    }

    /// <summary>A floating text sign, used for greybox hints.</summary>
    public static Label3D Sign(string text, int fontSize = 64) => new()
    {
        Text = text,
        FontSize = fontSize,
        PixelSize = 0.01f,
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
    };
}
