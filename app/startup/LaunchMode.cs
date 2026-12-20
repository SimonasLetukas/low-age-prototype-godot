using System;
using System.Diagnostics;
using Godot;

/// <summary>
/// How this process was started: as the server or the client, by its export's feature tag or (the server only) by the
/// command line of the game which started it.
/// </summary>
public static class LaunchMode
{
    private const string ServerFeature = "server";
    private const string ClientFeature = "client";
    private const string ServerArgument = "--server";
    private const string OwnerArgument = "--owner-pid=";

    /// <summary>Takes precedence over <see cref="IsClient"/>: an exported client can be started as a server.</summary>
    public static bool IsServer { get; } = OS.HasFeature(ServerFeature)
                                           || Array.IndexOf(OS.GetCmdlineUserArgs(), ServerArgument) >= 0;

    public static bool IsClient { get; } = IsServer is false && OS.HasFeature(ClientFeature);

    /// <summary>Whether the game runs from the project (Godot editor, Rider) instead of an export.</summary>
    public static bool IsFromProject { get; } = OS.HasFeature("template") is false;

    /// <summary>
    /// Starts this same game as a headless server which stops when the current process is gone.
    /// </summary>
    public static ProcessStartInfo CreateServerStartInfo()
    {
        var startInfo = new ProcessStartInfo { FileName = OS.GetExecutablePath(), UseShellExecute = false };
        startInfo.ArgumentList.Add("--headless");
        if (IsFromProject)
        {
            startInfo.ArgumentList.Add("--path");
            startInfo.ArgumentList.Add(ProjectSettings.GlobalizePath("res://"));
        }

        startInfo.ArgumentList.Add("--");
        startInfo.ArgumentList.Add(ServerArgument);
        startInfo.ArgumentList.Add($"{OwnerArgument}{System.Environment.ProcessId}");
        return startInfo;
    }

    /// <summary>The process id of the game which started this server for itself, if one did.</summary>
    public static int? GetOwnerProcessId()
    {
        foreach (var argument in OS.GetCmdlineUserArgs())
        {
            if (argument.StartsWith(OwnerArgument) && int.TryParse(argument[OwnerArgument.Length..], out var id))
                return id;
        }

        return null;
    }
}
