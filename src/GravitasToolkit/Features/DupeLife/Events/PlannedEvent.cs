using System.Collections.Generic;
using KSerialization;

namespace GravitasToolkit.Features.DupeLife.Events
{
    /// <summary>What a planned event is. Saved by number: append only.</summary>
    public enum EventKind
    {
        Party = 0,
        Celebration = 1,
        Dinner = 2,
        Memorial = 3,
    }

    /// <summary>One event on the colony's calendar, planned by the player or by a standing order.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class PlannedEvent
    {
        [Serialize] public int Id;
        [Serialize] public int KindValue;
        /// <summary>The game's cycle index of the event (the screen shows it plus one).</summary>
        [Serialize] public int Cycle;
        /// <summary>A cell in the chosen Recreation Room (party, celebration), or -1 for any; the grave's cell once found (memorial).</summary>
        [Serialize] public int Cell = -1;
        /// <summary>The celebrant, or the first diner (InstanceID).</summary>
        [Serialize] public int Who;
        /// <summary>The second diner (InstanceID).</summary>
        [Serialize] public int Other;
        /// <summary>The Duplicant who bakes the cake (InstanceID), or 0 for any cook.</summary>
        [Serialize] public int Baker;
        /// <summary>Made by a standing order (regular party, anniversary dinner, memorial), not by the player.</summary>
        [Serialize] public bool Standing;
        /// <summary>The one remembered (memorial); kept as text so it reads after the death.</summary>
        [Serialize] public string Name;
        /// <summary>Who is asked (memorial with the Friends order); empty with <see cref="Everyone"/>.</summary>
        [Serialize] public List<int> Guests = new List<int>();
        [Serialize] public bool Everyone;
        /// <summary>The event is under way (its spots are out, or the dinner is today).</summary>
        [Serialize] public bool Running;
        /// <summary>Who came (InstanceIDs).</summary>
        [Serialize] public List<int> Came = new List<int>();
        /// <summary>Cycles the event was put off (no cake, no room, nobody came, no grave yet).</summary>
        [Serialize] public int Waited;
        /// <summary>The kind of cake (<see cref="CakeVariant.Id"/>), or empty for any available.</summary>
        [Serialize] public string Cake = "";

        public EventKind Kind
        {
            get => (EventKind)KindValue;
            set => KindValue = (int)value;
        }

        /// <summary>A party or a celebration: both need a Recreation Room and a party cake.</summary>
        public bool NeedsCake => Kind == EventKind.Party || Kind == EventKind.Celebration;

        /// <summary>The cycle the cake is baked: the cycle before the event.</summary>
        public int BakeCycle => Cycle - 1;
    }
}
