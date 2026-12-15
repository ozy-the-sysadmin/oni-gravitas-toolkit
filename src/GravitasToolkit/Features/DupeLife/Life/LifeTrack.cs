namespace GravitasToolkit.Features.DupeLife.Life
{
    /// <summary>
    /// The six Fulfilment tracks, each a value rather than a job. Saved by number: append only.
    /// </summary>
    public enum LifeTrack
    {
        None = -1,
        /// <summary>Mastery: work in an interest, skills, level-ups.</summary>
        Craft = 0,
        /// <summary>Home life: good sleep, meals, rooms, showers.</summary>
        Comfort = 1,
        /// <summary>People: chats, meals and breaks with others, comforting a stressed friend.</summary>
        Company = 2,
        /// <summary>The new: research, first-time foods and pastimes, space, artifacts.</summary>
        Discovery = 3,
        /// <summary>Looking after living things: plants, critters, patients, cooking for the colony.</summary>
        Care = 4,
        /// <summary>Beauty: making art, high decor, parks, music.</summary>
        Expression = 5,
    }

    internal static class LifeTracks
    {
        public const int Count = 6;

        public static bool Valid(LifeTrack t) => (int)t >= 0 && (int)t < Count;

        public static string Name(LifeTrack t)
        {
            switch (t)
            {
                case LifeTrack.Craft: return LifeText.TrackCraft;
                case LifeTrack.Comfort: return LifeText.TrackComfort;
                case LifeTrack.Company: return LifeText.TrackCompany;
                case LifeTrack.Discovery: return LifeText.TrackDiscovery;
                case LifeTrack.Care: return LifeText.TrackCare;
                case LifeTrack.Expression: return LifeText.TrackExpression;
                default: return "";
            }
        }

        /// <summary>The track a skill group's interest points to (Comfort and Company have none), or None.</summary>
        public static LifeTrack OfSkillGroup(string group)
        {
            switch (group)
            {
                case "Mining":
                case "Building":
                case "Technicals":
                case "Hauling":
                case "Basekeeping":
                case "Suits":
                    return LifeTrack.Craft;
                case "Farming":
                case "Ranching":
                case "Cooking":
                case "MedicalAid":
                    return LifeTrack.Care;
                case "Research":
                case "Rocketry":
                    return LifeTrack.Discovery;
                case "Art":
                    return LifeTrack.Expression;
                default:
                    return LifeTrack.None;
            }
        }
    }
}
