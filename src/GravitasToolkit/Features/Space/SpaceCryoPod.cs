using System.Collections.Generic;
using GravitasToolkit.Core;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// The drifting cryo pod: a discovery whose reward is a Duplicant. A crew member who knows basic medicine wakes the
    /// sleeper, who joins the rocket's crew in its interior, next to the door: Ancient Knowledge, +5 to every attribute
    /// (between the cryo tank's Duplicant and the Hermit), 3 skill points and one space trait (cryo tank recipe,
    /// CryoTank.DropContents). Each sleeper has a personality of this mod that the Printing Pod never offers (Disabled,
    /// as the Hermit's). The personalities are registered at every start, whatever the options say, so a colony that has
    /// one loads unchanged; around every save the sleeper is written as a base-game stand-in (Core/ModPersonalitySaves),
    /// so without the mod he loads as a base-game Duplicant who keeps his name, stats, skills and vanilla traits.
    /// </summary>
    internal static class SpaceCryoPod
    {
        public const int AttributeBonus = 5;
        public const int SkillPoints = 3;
        private const string WakeTrait = "AncientKnowledge";

        /// <summary>One per pod (a colony has one, two with Many discoveries). Ids are saved by the game: never change them.</summary>
        public static readonly string[] Personalities = { "GRAVITASTOOLKIT_SLEEPER1", "GRAVITASTOOLKIT_SLEEPER2" };

        /// <summary>Base-game personalities whose parts make each sleeper's look: body and voice, then hair, then eyes and mouth.</summary>
        private static readonly string[][] Looks =
        {
            new[] { "OTTO", "RUBY", "HASSAN" },
            new[] { "CATALINA", "NISBET", "LINDSAY" },
        };

        private static readonly LocString[] Names = { SpaceCryoPodText.Sleeper1Name, SpaceCryoPodText.Sleeper2Name };
        private static readonly LocString[] Descriptions = { SpaceCryoPodText.Sleeper1Desc, SpaceCryoPodText.Sleeper2Desc };

        /// <summary>In Db.Initialize, at every start.</summary>
        public static void RegisterPersonalities()
        {
            Database.Personalities all = Db.Get().Personalities;
            for (int i = 0; i < Personalities.Length; i++)
            {
                string id = Personalities[i];
                ModPersonalitySaves.Register(id);
                if (all.TryGet(id) != null)
                {
                    continue;
                }
                Personality body = Base(all, Looks[i][0]);
                Personality hair = Base(all, Looks[i][1]) ?? body;
                Personality face = Base(all, Looks[i][2]) ?? body;
                if (body == null)
                {
                    Log.Warn("Space cryo pod: no base-game personality to build a sleeper from");
                    return;
                }
                Strings.Add("STRINGS.DUPLICANTS.PERSONALITIES." + id + ".NAME", Names[i]);
                Strings.Add("STRINGS.DUPLICANTS.PERSONALITIES." + id + ".DESC", Descriptions[i]);
                Personality sleeper = new Personality(id, Names[i], body.genderStringKey, body.personalityType, body.stresstrait, body.joyTrait,
                    body.stickerType, body.congenitaltrait, face.headShape, face.mouth, body.neck, face.eyes, hair.hair, body.body,
                    body.belt, body.cuff, body.foot, body.hand, body.pelvis, body.leg, body.arm_skin, body.leg_skin,
                    Descriptions[i], false, body.graveStone, body.model, body.speech_mouth)
                {
                    Disabled = true,
                };
                all.Add(sleeper);
            }
        }

        private static Personality Base(Database.Personalities all, string id)
        {
            Personality p = all.TryGet(id);
            return p != null && string.IsNullOrEmpty(p.requiredDlcId) && p.model == GameTags.Minions.Models.Standard ? p : null;
        }

        /// <summary>Spawns the sleeper in the rocket's interior and adds him to its crew; null if the rocket has no interior.</summary>
        public static GameObject Wake(DiscoveryRecord record, Clustercraft craft, MinionIdentity waker)
        {
            PassengerRocketModule passengers = craft.ModuleInterface.GetPassengerModule();
            ClustercraftInteriorDoor door = passengers != null ? passengers.GetComponent<ClustercraftExteriorDoor>()?.GetInteriorDoor() : null;
            Personality personality = Db.Get().Personalities.TryGet(Personalities[Mathf.Clamp(record.Look, 0, Personalities.Length - 1)]);
            if (door == null || personality == null)
            {
                return null;
            }
            MinionStartingStats stats = new MinionStartingStats(personality, null, WakeTrait);
            foreach (string attribute in DUPLICANTSTATS.ALL_ATTRIBUTES)
            {
                stats.StartingLevels.TryGetValue(attribute, out int level);
                stats.StartingLevels[attribute] = level + AttributeBonus;
            }
            Klei.AI.Trait trait = string.IsNullOrEmpty(record.TraitId) || !SpaceTraits.Offered ? null : Db.Get().traits.TryGet(record.TraitId);
            if (trait != null)
            {
                stats.Traits.Add(trait);
            }
            GameObject prefab = Assets.GetPrefab(BaseMinionConfig.GetMinionIDForModel(personality.model));
            GameObject go = Util.KInstantiate(prefab);
            go.name = prefab.name;
            Immigration.Instance.ApplyDefaultPersonalPriorities(go);
            int cell = Grid.PosToCell(door);
            go.transform.SetLocalPosition(Grid.CellToPosCBC(cell, Grid.SceneLayer.Move));
            go.SetActive(true);
            stats.Apply(go);
            MinionIdentity identity = go.GetComponent<MinionIdentity>();
            identity.arrivalTime = Random.Range(-2000, -1000);
            MinionResume resume = go.GetComponent<MinionResume>();
            for (int i = 0; i < SkillPoints; i++)
            {
                resume.ForceAddSkillPoint();
            }
            go.GetComponent<Navigator>()?.SetCurrentNavType(NavType.Floor);
            AssignmentGroupController group = passengers.GetComponent<AssignmentGroupController>();
            if (group != null && identity.assignableProxy != null && identity.assignableProxy.Get() != null)
            {
                group.SetMember(identity.assignableProxy.Get(), true);
            }
            return go;
        }

        public static void ShowWoken(MinionIdentity waker, GameObject sleeper)
        {
            string wakerName = waker != null ? waker.GetProperName() : "";
            EventInfoData data = new EventInfoData(SpaceDiscoveriesText.WokenTitle,
                string.Format(SpaceDiscoveriesText.WokenFormat, wakerName, sleeper.GetProperName()), "cryofriend_kanim");
            List<GameObject> shown = new List<GameObject> { sleeper };
            if (waker != null)
            {
                shown.Insert(0, waker.gameObject);
            }
            data.minions = shown.ToArray();
            data.clickFocus = sleeper.transform;
            EventInfoScreen.ShowPopup(data);
        }
    }

    /// <summary>Names and descriptions of the cryo pods' sleepers.</summary>
    internal static class SpaceCryoPodText
    {
        public static LocString Sleeper1Name = "Orrin";
        public static LocString Sleeper1Desc = "{0} was a Gravitas deep-space surveyor who went to sleep for one long trip. It was longer than planned.";
        public static LocString Sleeper2Name = "Vesna";
        public static LocString Sleeper2Desc = "{0} was a Gravitas flight engineer. She still checks every hatch twice.";
    }
}
