using Newtonsoft.Json.Serialization;

namespace LowAgeData
{
    public class KnownTypesBinder : ISerializationBinder
    {
        private IEnumerable<Type> KnownTypes { get; } = new List<Type>
        {
            // Abilities:
            typeof(AttackOverride), typeof(Build), typeof(Instant), typeof(Passive), typeof(Produce), typeof(Research), typeof(Target), 
            typeof(Toggle), 
            
            // Behaviours:
            typeof(Ammunition), typeof(Ascendable), typeof(Buff), typeof(Buildable), typeof(Counter), 
            typeof(ExtraAttack), typeof(HighGround), typeof(Income), typeof(InterceptDamage), typeof(MaskProvider), 
            typeof(MovementBlock), typeof(Tether), typeof(Wait),
            
            // Filters:
            typeof(FilterGroup), typeof(SpecificCombatAttribute), typeof(SpecificEntity), typeof(SpecificFaction), 
            typeof(SpecificFlag), 
            
            // Modifications:
            typeof(AttackModification), typeof(ClimbingModification), typeof(DurationModification), typeof(ResourceModification), 
            typeof(SizeModification), typeof(StatCopyModification), typeof(StatModification), 
            
            // Shapes:
            typeof(AttackReach), typeof(Circle), typeof(Custom), typeof(Line), typeof(Map), typeof(SideLines), 

            // Stats:
            typeof(AttackStat), typeof(CombatStat),

            // Effects:
            typeof(ApplyBehaviour), typeof(CreateEntity), typeof(Damage), typeof(Destroy), typeof(ExecuteAbility), 
            typeof(Force), typeof(Heal), typeof(ModifyAbility), typeof(ModifyCounter), typeof(ModifyPlayer), 
            typeof(ModifyResearch), typeof(Reload), typeof(RemoveBehaviour), typeof(Search), typeof(Teleport), 

            // Entities:
            typeof(Structure), typeof(Unit), typeof(Doodad), 
            
            // Factions:
            typeof(Faction),
            
            // Logic:
            typeof(AttackDistanceCondition), typeof(BehaviourCondition), typeof(EntityCondition), typeof(MaskCondition), typeof(ResearchCondition), 
            typeof(ResourceCondition), typeof(ResultValidator), typeof(TargetedAbilityCondition), typeof(TileCondition), 
            
            // EnumValueObjects:
            typeof(ActorAttribute), typeof(Alignment), typeof(AmountMultiplyOfFlag), typeof(AttackAttribute), 
            typeof(AttackModificationFlag), typeof(AttackType), typeof(Change), typeof(ConditionFlag), 
            typeof(DamageType), typeof(EndsAt), typeof(Event), typeof(FilterFlag), typeof(Location), 
            typeof(EntityModificationFlag), typeof(PlayerModificationFlag), typeof(SearchHeight), 
            typeof(SearchTriggerFlag), typeof(StatType), typeof(Terrain), typeof(TurnPhase),
        };

        public Type BindToType(string? assemblyName, string typeName)
        {
            return KnownTypes.SingleOrDefault(t => t.Name == typeName)
                   ?? throw new UnknownTypeException($"Type '{typeName}' was not found in the collection of " +
                                                     "known blueprint types.");
        }

        public void BindToName(Type serializedType, out string? assemblyName, out string typeName)
        {
            assemblyName = null;
            typeName = serializedType.Name;
        }
    }
    
    [Serializable]
    public class UnknownTypeException : Exception
    {
        public UnknownTypeException()
        {
        }

        public UnknownTypeException(string message)
            : base(message)
        {
        }

        public UnknownTypeException(string message, Exception inner)
            : base(message, inner)
        {
        }
    }
}
