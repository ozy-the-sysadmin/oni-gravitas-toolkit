using System.Collections.Generic;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// A wheel's favourites while it is open: Y on the first ring takes one out and puts it back at the same place, Y in
    /// All adds one at the end or takes it out. At most <see cref="DeckFavourites.Max"/>.
    /// </summary>
    internal sealed class DeckFavouriteList<T>
    {
        private readonly List<T> list;
        private readonly Dictionary<T, int> removedAt = new Dictionary<T, int>();

        public DeckFavouriteList(List<T> ids)
        {
            list = ids;
        }

        public List<T> Ids => list;

        public bool Changed { get; private set; }

        public int Count => list.Count;

        public bool Full => list.Count >= DeckFavourites.Max;

        public bool Contains(T id) => list.Contains(id);

        /// <summary>Y on a slot (<paramref name="inPlace"/>: on the first ring, where a removed one goes back to its place); false when the list is full.</summary>
        public bool Toggle(T id, bool inPlace)
        {
            int index = list.IndexOf(id);
            if (index >= 0)
            {
                list.RemoveAt(index);
                removedAt[id] = index;
                Changed = true;
                return true;
            }
            if (Full)
            {
                return false;
            }
            if (inPlace && removedAt.TryGetValue(id, out int at))
            {
                list.Insert(System.Math.Min(at, list.Count), id);
                removedAt.Remove(id);
            }
            else
            {
                list.Add(id);
            }
            Changed = true;
            return true;
        }
    }
}
