using Godot;

public static class Constants
{
    public static class Input
    {
        public const string MouseLeft = "mouse_left";
        public const string MouseRight = "mouse_right";
        public const string Rotate = "rotate";
        public const string Flatten = "flatten";
        public const string NextTurn = "next_turn";
        public const string MovementAttackToggle = "movement_attack_toggle";
        public const string FocusSelection = "focus_selection";
        public const string RepeatPlacement = "repeat_placement";
        public const string Menu = "ui_cancel";
    }
    
    public static class ENet
    {
        public const string ConnectedToServerEvent = "connected_to_server";
        public const string NetworkPeerConnectedEvent = "network_peer_connected";
        public const string NetworkPeerDisconnectedEvent = "network_peer_disconnected";
        
        public static string ServerIp { get; private set; }
        public const int ServerPort = 3000;
        public const int ServerId = 1;
        public const int MaxPlayers = 2;
        public const int TimeoutLimitMs = 20_000;
        public const int TimeoutMinimumMs = 30_000;
        public const int TimeoutMaximumMs = 60_000;

        public static void SetLocalServer()
        {
            ServerIp = "127.0.0.1";
        }

        public static void SetRemoteServer()
        {
            ServerIp = "35.217.57.31"; // TODO move to secrets or configs
        }
    }

    public static class Pathfinding
    {
        public const int MaxSizeForPathfinding = 3;
        /// <inheritdoc cref="Core.MovementRules.DiagonalCost"/>
        public const float DiagonalCost = Core.MovementRules.DiagonalCost;
        public const int ImpassableIndex = -1;
        public const int HighGroundIndex = -2;
        
        /// <inheritdoc cref="Core.MovementRules.SearchIncrement"/>
        public const float SearchIncrement = Core.MovementRules.SearchIncrement;
    }

    public static class Os
    {
        public const string Username = "USERNAME";
    }

    public static class Palette
    {
        public static class Highlight
        {
            public const string Green = "95e8b3";
            public const string Red = "a93403";
        }

        public static class Normal
        {
            
        }

        public static class Background
        {
            
        }
    }

    public const int TileWidth = 16;
    public const int TileHeight = 8;

    public const int FlattenedHighGroundHeight = 2;

    /// <summary>The z-index of what is drawn in front of every entity.</summary>
    public const int OnTopZIndex = 4000;

    /// <summary>
    /// The z-index of what lies on the ground: above the terrain (<c>Terrain</c> in Tiles.tscn, one lower), below the fog
    /// and everything else the map lays over it (0).
    /// </summary>
    public const int GroundZIndex = -1;

    public const int MaxTooltipCharCount = 40;
    
    public const long MaxIterationLengthMs = 40;
}
