using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;

public partial class HoveringPanel : Control
{
    private Vector2 _mapSize;

    private AvailableActionsDisplay _availableActions = null!;
    private GridContainer _behaviours = null!;
    private InfoDisplay _infoDisplay = null!;

    public override void _Ready()
    {
        _availableActions = GetNode<AvailableActionsDisplay>($"{nameof(AvailableActionsDisplay)}");
        _behaviours = GetNode<GridContainer>("Behaviours");
        _infoDisplay = GetNode<InfoDisplay>($"{nameof(InfoDisplay)}");
        _infoDisplay.Reset();
        
        ClientState.Instance.NewTileFocused += OnNewTileFocused;
    }

    public override void _ExitTree()
    {
        ClientState.Instance.NewTileFocused -= OnNewTileFocused;
        base._ExitTree();
    }

    public void SetMapSize(Vector2 mapSize)
    {
        _mapSize = mapSize;
    }
    
    /// <summary>
    /// Names the tile and what is on it (those the local player sees) and shows the stats of the top one that can be
    /// hurt, or else those of the actor the top doodad stands for (<see cref="Core.Entity.AimedAt"/>, e.g. Pyre for its
    /// cargo), or else the doodad's behaviours. The one shown is named first, then the others (doodads, then actors).
    /// </summary>
    private void OnNewTileFocused(Vector2Int tileHovered, Terrain terrain, IList<EntityNode>? entities)
    {
        string coordinatesText;
        string terrainText;
        var onTileText = string.Empty;
        
        RemoveAllBehaviours();
        _infoDisplay.Reset();
        _availableActions.Reset();

        if (tileHovered.IsInBoundsOf(_mapSize.ToVector2()) is false)
        {
            coordinatesText = "-, -";
            terrainText = "Mountains";
        }
        else
        {
            coordinatesText = $"{tileHovered.X}, {tileHovered.Y}";
            terrainText = terrain.ToDisplayValue().Capitalize();
            var seen = entities?.Where(entity => entity.IsRevealed()).ToList() ?? [];
            var shown = seen.LastOrDefault(entity => entity.CanBeHurt) ?? StandsFor(seen.LastOrDefault());
            onTileText = string.Join(", ", (shown is null ? seen : seen.Where(entity => entity.Equals(shown) is false)
                .Prepend(shown)).Select(entity => entity.DisplayName));

            if (shown?.CanBeHurt is true)
            {
                _infoDisplay.SetEntityStats(shown);
                _infoDisplay.ShowView(shown.Entity.CountsAsStructure ? View.StructureStats : View.UnitStats, true);
            }
            if (shown is ActorNode actor)
                _availableActions.Populate(actor.ActionEconomy);
            if (shown is not null)
                AddBehaviours(shown);
        }

        GetNode<Label>("DebugPanel/Coordinates").Text = coordinatesText;
        GetNode<Label>("DebugPanel/TerrainType").Text = terrainText;
        GetNode<Label>("DebugPanel/EntityName").Text = onTileText;
    }
    
    private static EntityNode? StandsFor(EntityNode? entity) 
        => entity?.Entity.AimedAt is Core.Actor actor && actor.Equals(entity.Entity) is false ? actor.ToNode() : entity;

    private void RemoveAllBehaviours()
    {
        foreach (var behaviour in _behaviours.GetChildren())
        {
            behaviour.QueueFree();
        }
    }

    private void AddBehaviours(EntityNode entity)
    {
        foreach (var behaviours in entity.Behaviours
                     .GetAll()
                     .GroupBy(b => b.BlueprintId))
        {
            var behaviour = behaviours.OrderBy(b => b.CurrentDuration).First();
            BehaviourBox.InstantiateAsChild(behaviour, _behaviours);
        }
    }
}
