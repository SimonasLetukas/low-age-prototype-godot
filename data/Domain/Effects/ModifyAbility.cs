namespace LowAgeData
{
    /// <summary>
    /// Turns the target actor's <see cref="AbilityToModify"/> into <see cref="ModifiedAbility"/>, which takes its place
    /// (by default on the inherited target: e.g. a passive's owner, from its on-birth effects).
    /// </summary>
    public class ModifyAbility : Effect
    {
        public ModifyAbility(
            EffectId id,
            AbilityId abilityToModify,
            AbilityId modifiedAbility,
            IList<Validator>? validators = null) 
            : base(
                id, 
                Location.Inherited, 
                validators ?? new List<Validator>())
        {
            AbilityToModify = abilityToModify;
            ModifiedAbility = modifiedAbility;
        }

        public AbilityId AbilityToModify { get; }
        public AbilityId ModifiedAbility { get; }
    }
}
