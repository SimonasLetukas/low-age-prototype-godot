using LowAgeCommon;

namespace LowAgeData
{
    /// <summary>
    /// Can be added to an <see cref="Actor"/> to create and specify an entry point of going up to the <see cref="HighGround"/>.
    /// </summary>
    public class Ascendable : Behaviour
    {
        public Ascendable(
            BehaviourId id,
            string displayName, 
            string description,
            IList<Area> path,
            bool closingEnabled) 
            : base(
                id, 
                displayName, 
                description, 
                EndsAt.Death,
                Alignment.Neutral)
        {
            Path = path.Count == 0
                ? throw new ArgumentOutOfRangeException(nameof(path), 
                    $"Must contain at least one {nameof(path)} element")
                : path;
            ClosingEnabled = closingEnabled;
        }
        
        /// <summary>
        /// Configures a path from low to high ground, this path has to be inside the area (size) of the
        /// <see cref="Actor"/>. The first path element connects to all adjacent high ground <see cref="Tile"/>s;
        /// the last element in the list connects to all adjacent low ground <see cref="Tile"/>s; the path elements
        /// between the first and the last connect to each other in sequence, and also to any adjacent high-ground
        /// within ascension tolerance. 
        /// </summary>
        public IList<Area> Path { get; }
        
        /// <summary>
        /// If true, the path has a lock (decided). Locked (as it starts), only the owner's allies (the owner included)
        /// come onto the path from the low ground; open, everyone does. Who stands on the owner's whole footprint
        /// decides it (any of its tiles, at any level: the path and the owner's high ground): only units of the
        /// owner's enemies open it, only units of the owner's side lock it again, both or nobody change nothing.
        /// Anyone comes onto the path from the high ground.
        /// <p></p>
        /// If false, the path is always open: everyone comes onto it from the low ground.
        /// </summary>
        public bool ClosingEnabled { get; }
    }
}