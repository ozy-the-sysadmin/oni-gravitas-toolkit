using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The Room Overlay colours a room by its category, so a Kitchen or a Pantry looks like a Mess Hall. Here a room
    /// series (a room and its upgrades: Mess Hall, Great Hall, Banquet Hall) keeps the game's colour, and every other
    /// room of a category gets its own shade of that category's colour. Only the overlay (SimDebugView.GetRoomsColour)
    /// and its legend change; room types and categories stay as they are.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:overlay_rooms")]
    internal sealed class RoomSeriesColours : Feature
    {
        private static RoomSeriesColours instance;

        /// <summary>Room type id to colour; types not listed keep their category's.</summary>
        private static readonly Dictionary<string, Color> Shades = new Dictionary<string, Color>
        {
            { "Kitchen", Hex(0xff9f5a) },
            { "GravitasToolkit_Pantry", Hex(0xd9c79a) },
            { "GravitasToolkit_MudRoom", Hex(0x3fa99e) },
            { "GravitasToolkit_Bathhouse", Hex(0xc6fffa) },
            { "MassageClinic", Hex(0xffb3c8) },
            { "GravitasToolkit_Substation", Hex(0xc9b458) },
            { "GravitasToolkit_Workshop", Hex(0xb98b5e) },
            { "GravitasToolkit_LockerRoom", Hex(0x9c8f6a) },
            { "CreaturePen", Hex(0x9dba3a) },
            { "GravitasToolkit_Gym", Hex(0x2e74c9) },
            { "GravitasToolkit_Gallery", Hex(0x8c8cff) },
            { "GravitasToolkit_Museum", Hex(0x8c8cff) },
        };

        private static readonly Dictionary<string, Color> byLegendName = new Dictionary<string, Color>();

        public RoomSeriesColours()
        {
            instance = this;
        }

        public override string Id => "RoomSeriesColours";

        public override bool IsWanted(Options options) => options.RoomSeriesColours;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(SimDebugView), nameof(SimDebugView.GetRoomsColour)),
                nameof(GetRoomsColour_Postfix), "SimDebugView.GetRoomsColour");
            Postfix(AccessTools.Method(typeof(OverlayModes.Rooms), nameof(OverlayModes.Rooms.GetCustomLegendData)),
                nameof(GetCustomLegendData_Postfix), "OverlayModes.Rooms.GetCustomLegendData");
        }

        private static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        // Per painted cell while the overlay is shown: one dictionary lookup.
        private static void GetRoomsColour_Postfix(int cell, ref Color __result)
        {
            if (!instance.Active)
            {
                return;
            }
            try
            {
                CavityInfo cavity = Game.Instance.roomProber.GetCavityForCell(cell);
                RoomType type = cavity?.room?.roomType;
                if (type != null && Shades.TryGetValue(type.Id, out Color shade))
                {
                    shade.a = __result.a;
                    __result = shade;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RoomSeriesColours.Cell", e);
            }
        }

        // The legend's entries are named as the game names them (name, a line break, the effect).
        private static void GetCustomLegendData_Postfix(List<LegendEntry> __result)
        {
            if (!instance.Active || __result == null)
            {
                return;
            }
            try
            {
                byLegendName.Clear();
                foreach (RoomType type in Db.Get().RoomTypes.resources)
                {
                    if (Shades.TryGetValue(type.Id, out Color shade))
                    {
                        byLegendName[type.Name + "\n" + type.effect] = shade;
                    }
                }
                foreach (LegendEntry entry in __result)
                {
                    if (entry != null && entry.name != null && byLegendName.TryGetValue(entry.name, out Color shade))
                    {
                        entry.colour = shade;
                    }
                }
                byLegendName.Clear();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RoomSeriesColours.Legend", e);
            }
        }
    }
}
