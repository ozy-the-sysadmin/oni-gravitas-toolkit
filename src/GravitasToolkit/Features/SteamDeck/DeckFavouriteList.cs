using System.Collections.Generic;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// A wheel's favourites while it is open: Y on the first ring takes one out and puts it back at the same place, Y in
    /// All adds one at the end or takes it out. As many as the player likes: the wheel grows to fit.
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

        public bool Contains(T id) => list.Contains(id);

        /// <summary>Y on a slot (<paramref name="inPlace"/>: on the first ring, where a removed one goes back to its place).</summary>
        public void Toggle(T id, bool inPlace)
        {
            int index = list.IndexOf(id);
            if (index >= 0)
            {
                list.RemoveAt(index);
                removedAt[id] = index;
                Changed = true;
                return;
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
        }
    }
}
