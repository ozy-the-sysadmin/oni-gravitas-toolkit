using System;
using System.Collections.Generic;
using Database;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Keeps a colony loadable when a Duplicant uses content that is no longer there (the content mod was disabled
    /// or uninstalled, or a hairstyle was renamed). What the base game does with such a Duplicant:
    ///  - A saved accessory is a ResourceRef by guid; ResourceRef.OnDeserialized leaves it null when the guid is
    ///    gone, and the next save writes it as null, so the reference is lost for good either way.
    ///  - MinionIdentity.OnSpawn reads GetAccessory(Hair).symbol and GetAccessory(Mouth).symbol with no null check:
    ///    a missing hairstyle or mouth throws there, on load.
    ///  - Accessorizer.OnSpawn, SpeechMonitor, SkillsScreen and others call Personalities.Get(personalityResourceId),
    ///    which logs an error (shown as a crash) and returns null when the personality is gone.
    /// So the base game cannot load such a colony. Here, when the colony loads, a missing personality is replaced by
    /// a game one (not from a content mod) of the same model and gender, picked by a hash of the saved personality id so that several
    /// orphaned Duplicants do not all get the same face (name, traits, skills and everything else are kept), and
    /// missing head and body parts are filled from that personality. Nothing is changed for a Duplicant whose
    /// personality and head parts all resolve, which is every Duplicant of a colony that never used content mods.
    /// </summary>
    internal static class HairstyleContentRepair
    {
        private static readonly Predicate<ResourceRef<Accessory>> IsDangling = r => r == null || r.Get() == null;

        /// <summary>
        /// The personality to use for this Duplicant: the saved one when it exists (null when the save names none
        /// the game can resolve otherwise), or a base-game replacement (<paramref name="replaced"/> true).
        /// </summary>
        internal static Personality RepairPersonality(HashedString savedId, string nameKey, Tag model, string gender, out bool replaced)
        {
            replaced = false;
            Database.Personalities all = Db.Get().Personalities;
            Personality saved;
            if (savedId.IsValid)
            {
                saved = all.TryGet(savedId);
            }
            else
            {
                // Older saves have no id; MinionIdentity.OnSpawn then looks the personality up by name key.
                if (string.IsNullOrEmpty(nameKey))
                {
                    return null;
                }
                saved = all.GetPersonalityFromNameStringKey(nameKey);
            }
            if (saved != null)
            {
                return saved;
            }
            Personality fallback = Fallback(all, model.IsValid ? model : GameTags.Minions.Models.Standard, gender,
                savedId.IsValid ? (uint)savedId.HashValue : (uint)new HashedString(nameKey).HashValue);
            if (fallback != null)
            {
                replaced = true;
                Log.Info("Duplicant '" + nameKey + "': personality '" + (savedId.IsValid ? savedId.ToString() : nameKey)
                    + "' is not loaded (content mod removed?), using '" + fallback.Id + "' instead");
            }
            return fallback;
        }

        /// <summary>
        /// An enabled game personality of the model and gender, varied by <paramref name="hash"/> (the stand-ins of Extra
        /// Duplicants); else the first enabled one of the model, else any game one.
        /// </summary>
        private static Personality Fallback(Database.Personalities all, Tag model, string gender, uint hash)
        {
            Personality standIn = ModPersonalitySaves.StandIn(model, gender, hash, withDlc: true);
            if (standIn != null)
            {
                return standIn;
            }
            Personality any = null;
            foreach (Personality p in all.resources)
            {
                if (HairstyleContentLoader.IsContentPersonality(p))
                {
                    continue;
                }
                if (p.model == model && !p.Disabled)
                {
                    return p;
                }
                any = any ?? p;
            }
            return any;
        }

        /// <summary>
        /// Fills missing head parts (hair, head shape, mouth, eyes) and the torso from <paramref name="personality"/>,
        /// drops references that no longer resolve, and puts back the hat version of the hair. Only acts when a head
        /// part is missing or <paramref name="force"/> is set (the personality was replaced). Returns whether it
        /// changed the list.
        /// </summary>
        internal static bool RepairAccessories(List<ResourceRef<Accessory>> accessories, Personality personality, bool force, string who)
        {
            if (accessories == null)
            {
                return false;
            }
            AccessorySlots slots = Db.Get().AccessorySlots;
            if (!force && Has(accessories, slots.Hair) && Has(accessories, slots.HeadShape)
                && Has(accessories, slots.Mouth) && Has(accessories, slots.Eyes))
            {
                return false;
            }
            accessories.RemoveAll(IsDangling);
            KCompBuilder.BodyData body = personality != null ? MinionStartingStats.CreateBodyData(personality) : default;
            int filled = 0;
            filled += Fill(accessories, slots.Hair, body.hair);
            filled += Fill(accessories, slots.HeadShape, body.headShape);
            filled += Fill(accessories, slots.Mouth, body.mouth);
            filled += Fill(accessories, slots.Eyes, body.eyes);
            filled += Fill(accessories, slots.Body, body.body);
            MatchHatHair(accessories, slots);
            if (filled > 0)
            {
                Log.Info("Duplicant '" + who + "': " + filled + " missing appearance part(s) replaced with base-game ones");
            }
            return true;
        }

        private static bool Has(List<ResourceRef<Accessory>> accessories, AccessorySlot slot)
        {
            return Find(accessories, slot) != null;
        }

        private static Accessory Find(List<ResourceRef<Accessory>> accessories, AccessorySlot slot)
        {
            for (int i = 0; i < accessories.Count; i++)
            {
                Accessory accessory = accessories[i]?.Get();
                if (accessory != null && accessory.slot == slot)
                {
                    return accessory;
                }
            }
            return null;
        }

        private static int Fill(List<ResourceRef<Accessory>> accessories, AccessorySlot slot, HashedString wanted)
        {
            if (Has(accessories, slot))
            {
                return 0;
            }
            Accessory accessory = slot.Lookup(wanted);
            if (accessory == null && slot.accessories.Count > 0)
            {
                accessory = slot.accessories[0];
            }
            if (accessory == null)
            {
                return 0;
            }
            accessories.Add(new ResourceRef<Accessory>(accessory));
            return 1;
        }

        /// <summary>The game derives the hat hair from the hair's symbol name ("hat_" + name); keep the saved one in step.</summary>
        private static void MatchHatHair(List<ResourceRef<Accessory>> accessories, AccessorySlots slots)
        {
            Accessory hair = Find(accessories, slots.Hair);
            if (hair == null)
            {
                return;
            }
            Accessory hat = slots.HatHair.Lookup(HairstyleContentLoader.HatPrefix + hair.Id);
            Accessory current = Find(accessories, slots.HatHair);
            if (hat == null || current == hat)
            {
                return;
            }
            accessories.RemoveAll(r => r.Get()?.slot == slots.HatHair);
            accessories.Add(new ResourceRef<Accessory>(hat));
        }
    }
}
