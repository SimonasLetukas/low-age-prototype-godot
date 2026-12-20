using Godot;

/// <summary>
/// Determine whether application is started as client or server (or locally) and then route to the appropriate scenes.
/// </summary>
public partial class Startup : Node
{
	public override void _Ready()
	{
		GD.Print("Application started.");
		
		if (LaunchMode.IsClient)
		{
			GD.Print($"Starting as {nameof(Client)}.");
            Callable.From(() => GetTree().ChangeSceneToFile(ClientStartup.ScenePath)).CallDeferred();
			return;
		}

		if (LaunchMode.IsServer)
		{
			GD.Print($"Starting as {nameof(Server)}.");
            Callable.From(() => GetTree().ChangeSceneToFile(ServerStartup.ScenePath)).CallDeferred();
			return;
		}
		
		GD.Print($"Unidentified startup, starting as {nameof(DebugQuickStart)}.");
        Callable.From(() => GetTree().ChangeSceneToFile(DebugQuickStart.ScenePath)).CallDeferred();
	}
}
