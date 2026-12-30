using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Long hair seen from behind. The game's back-view frames draw the torso over the hair, which its own short
    /// hairstyles never show, but a ponytail was cut off at the collar. A separate anim in front of the body would cover
    /// the Duplicants standing in front of it too (<see cref="HairLayer"/>), so the order is made inside the Duplicant's
    /// own frames: before the Duplicants' anim data goes to the graphics card, every back-view frame gets, just above
    /// the shoulders and the torso, a second place for the hair and for what the game draws over the hair (neck gear,
    /// hat, goggles). These places are empty pictures; only a Duplicant wearing one of our hairstyles fills them, with
    /// what its own symbols show (<see cref="Follow"/>). Everybody else is drawn as before.
    /// </summary>
    internal static class HairBackOrder
    {
        /// <summary>The symbols that get a second place, topmost first (the game's own order), and the second places.</summary>
        private static readonly KAnimHashedString[] Originals = { "snapto_neck", "snapto_hat", "snapto_goggles", "snapto_hat_hair", "snapto_hair" };
        private static readonly string[] CopyNames = { "gt_back_neck", "gt_back_hat", "gt_back_goggles", "gt_back_hat_hair", "gt_back_hair" };
        private static readonly KAnimHashedString[] Copies = System.Array.ConvertAll(CopyNames, n => new KAnimHashedString(n));

        /// <summary>What long hair falls over: the second places go before the first of these in a frame.</summary>
        private static readonly HashSet<KAnimHashedString> Under = new HashSet<KAnimHashedString>
        {
            "arm_sleeve", "arm_upper", "belt", "skirt", "torso", "pelvis", "leg", "leg_skin", "foot", "necklace", "neck",
        };
        private static readonly KAnimHashedString Torso = "torso", Hair = "snapto_hair";
        private const int BackFrame = 1;

        /// <summary>Adds the second places to the anim data of the Duplicants' group; any other group is left alone.</summary>
        internal static void AddTo(KBatchGroupData data)
        {
            if (data?.frameElements == null || data.GetSymbol(Torso) == null || data.GetSymbol(Copies[0]) != null
                || System.Array.Exists(Originals, o => data.GetSymbol(o) == null))
            {
                return;
            }
            var frames = data.animFrames;
            var elements = data.frameElements;
            var places = new int[frames.Count];
            int added = 0;
            for (int f = 0; f < places.Length; f++)
            {
                places[f] = PlaceIn(elements, frames[f]);
                if (places[f] >= 0)
                {
                    added += Copies.Length;
                }
            }
            if (added == 0)
            {
                return;
            }
            for (int i = 0; i < Copies.Length; i++)
            {
                AddEmptySymbol(data, data.GetSymbol(Originals[i]), CopyNames[i], Copies[i]);
            }

            // Every frame's elements follow the previous frame's in one list: rebuilt with the new ones in their place.
            var all = new List<KAnim.Anim.FrameElement>(elements.Count + added);
            var found = new KAnim.Anim.FrameElement?[Originals.Length];
            for (int f = 0; f < places.Length; f++)
            {
                KAnim.Anim.Frame frame = frames[f];
                int first = all.Count;
                if (places[f] >= 0)
                {
                    System.Array.Clear(found, 0, found.Length);
                }
                for (int e = 0; e < frame.numElements; e++)
                {
                    if (e == places[f])
                    {
                        AddCopies(all, elements, frame, e, found);
                    }
                    all.Add(elements[frame.firstElementIdx + e]);
                }
                frame.firstElementIdx = first;
                frame.numElements = all.Count - first;
                frames[f] = frame;
                data.UpdateMaxVisibleSymbols(frame.numElements);
            }
            elements.Clear();
            elements.AddRange(all);
        }

        /// <summary>Where in a frame the second places go: -1 when it is not a back view or its hair is over the torso already.</summary>
        private static int PlaceIn(List<KAnim.Anim.FrameElement> elements, KAnim.Anim.Frame frame)
        {
            int place = -1;
            bool torso = false;
            for (int e = 0; e < frame.numElements; e++)
            {
                KAnim.Anim.FrameElement element = elements[frame.firstElementIdx + e];
                if (element.symbol == Hair)
                {
                    return torso && element.frame == BackFrame ? place : -1;
                }
                torso |= element.symbol == Torso;
                if (place < 0 && Under.Contains(element.symbol))
                {
                    place = e;
                }
            }
            return -1;
        }

        private static void AddCopies(List<KAnim.Anim.FrameElement> all, List<KAnim.Anim.FrameElement> elements, KAnim.Anim.Frame frame, int from,
            KAnim.Anim.FrameElement?[] found)
        {
            for (int e = from; e < frame.numElements; e++)
            {
                KAnim.Anim.FrameElement element = elements[frame.firstElementIdx + e];
                int i = System.Array.IndexOf(Originals, element.symbol);
                if (i >= 0 && found[i] == null)
                {
                    element.symbol = Copies[i];
                    found[i] = element;
                }
            }
            foreach (KAnim.Anim.FrameElement? copy in found)
            {
                if (copy != null)
                {
                    all.Add(copy.Value);
                }
            }
        }

        /// <summary>A symbol with as many frames as <paramref name="like"/>, each a picture of no size.</summary>
        private static void AddEmptySymbol(KBatchGroupData data, KAnim.Build.Symbol like, string name, KAnimHashedString hash)
        {
            HashCache.Get().Add(name);
            int first = data.symbolFrameInstances.Count;
            var symbol = new KAnim.Build.Symbol
            {
                build = like.build,
                hash = hash,
                path = like.path,
                folder = like.folder,
                colourChannel = like.colourChannel,
                flags = like.flags,
                firstFrameIdx = first,
                numFrames = like.numFrames,
                numLookupFrames = like.numLookupFrames,
                frameLookup = System.Array.ConvertAll(like.frameLookup, idx => idx < 0 ? idx : idx - like.firstFrameIdx + first),
                symbolIndexInSourceBuild = data.frameElementSymbols.Count,
            };
            for (int i = 0; i < like.numFrames; i++)
            {
                KAnim.Build.SymbolFrameInstance picture = data.symbolFrameInstances[like.firstFrameIdx + i];
                picture.symbolIdx = data.frameElementSymbols.Count;
                picture.bboxMin = picture.bboxMax = Vector2.zero;
                data.symbolFrameInstances.Add(picture);
            }
            data.AddBuildSymbol(symbol);
        }

        /// <summary>
        /// Fills the second places of a Duplicant with what its own symbols show now, or hides them when it does not
        /// wear one of our hairstyles. A removed symbol override keeps its picture until another one replaces it, so
        /// they are hidden, as the game does.
        /// </summary>
        internal static void Follow(KBatchedAnimController body, SymbolOverrideController overrides, bool ours)
        {
            for (int i = 0; i < Copies.Length; i++)
            {
                KAnim.Build.Symbol picture = null;
                if (ours && body.GetSymbolVisiblity(Originals[i]))
                {
                    int priority = int.MinValue;
                    foreach (SymbolOverrideController.SymbolEntry entry in overrides.symbolOverrides)
                    {
                        if (entry.targetSymbol.HashValue == Originals[i].HashValue && entry.priority > priority)
                        {
                            picture = entry.sourceSymbol;
                            priority = entry.priority;
                        }
                    }
                }
                if (picture != null)
                {
                    overrides.AddSymbolOverride(new HashedString(Copies[i].HashValue), picture);
                }
                if (body.GetSymbolVisiblity(Copies[i]) != (picture != null))
                {
                    body.SetSymbolVisiblity(Copies[i], picture != null);
                }
            }
        }

        /// <summary>Which of the symbols with a second place are shown, as bits: with the overrides' version, what <see cref="Follow"/> depends on.</summary>
        internal static int Shown(KBatchedAnimController body)
        {
            int bits = 0;
            for (int i = 0; i < Originals.Length; i++)
            {
                bits |= body.GetSymbolVisiblity(Originals[i]) ? 1 << i : 0;
            }
            return bits;
        }
    }
}
