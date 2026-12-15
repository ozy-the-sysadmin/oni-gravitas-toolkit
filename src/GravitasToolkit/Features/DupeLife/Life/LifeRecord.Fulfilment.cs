using System;
using System.Collections.Generic;
using GravitasToolkit.Features.DupeLife.Social;
using Klei.AI;
using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Life
{
    /// <summary>
    /// Fulfilment as six tracks (<see cref="LifeTrack"/>), each 0 to 100. A Duplicant follows two: one led by work and
    /// one led by lifestyle (<see cref="TrackPicker"/>), picked when Fulfilment first meets the record and then only at a
    /// review every <see cref="ReviewCycles"/> cycles, where a new track must beat the one it replaces by
    /// <see cref="ReplaceMargin"/>. Records picked by the first rule are picked again once. At each day end a good event feeds only its own track, a like feeds both a little,
    /// a bad event takes half its value off the lifestyle track only (the pet peeve counts double: work satisfaction
    /// comes only from work they like), and a track nothing fed loses
    /// <see cref="DecayPerIdleDay"/>; a track moves at most <see cref="LifeRecord.DailyCap"/> a day.
    /// At 33, 66 and 100 a track offers one perk card of three from its list (<see cref="LifePerks"/>). The card chosen
    /// is remembered; the perk is held while the track stays at the level, lost <see cref="PerkMargin"/> below it, back
    /// when it climbs again. Thriving is the average of the two tracks, on at <see cref="ThrivingOn"/>, lost below
    /// <see cref="ThrivingOff"/>. Nothing here touches morale. With the colony's "I choose" order cards wait as a
    /// pending choice for the Life tab; "Choose for me" takes the first card. A record from before the tracks (the M4
    /// meter) gets its tracks on first load with Fulfilment on, both seeded from the old meter.
    /// </summary>
    public sealed partial class LifeRecord
    {
        public const float ThrivingOn = 50f;
        public const float ThrivingOff = 40f;
        public static readonly int[] Milestones = { 33, 66, 100 };
        public const int CardsPerChoice = 3;
        public const float TrackMax = 100f;
        /// <summary>A followed track that nothing fed during the day loses this much (66 to 33 in 33 idle cycles).</summary>
        public const float DecayPerIdleDay = 1f;
        /// <summary>A perk is lost when its track falls this far below the perk's level.</summary>
        public const float PerkMargin = 5f;
        /// <summary>Share of a like's value given to each followed track.</summary>
        public const float LikeShare = 0.5f;
        /// <summary>Share of a bad event's value taken off the lifestyle track (never the work track).</summary>
        public const float BadShare = 0.5f;
        public const int ReviewCycles = 25;
        /// <summary>Track score per point of daily activity (0 to 3).</summary>
        public const float ActivityWeight = TrackPicker.ActivityWeight;
        /// <summary>Activity is an average of the daily good points over about this many days.</summary>
        public const float ActivityDays = 25f;
        /// <summary>At a review an outside track replaces the weaker followed one only when it scores this much more.</summary>
        public const float ReplaceMargin = 4f;
        /// <summary>1: the first rule (two best scores); 2: one work track and one lifestyle track.</summary>
        private const int TracksVersion = 2;

        /// <summary>0: a record from before the tracks (or a fresh one); otherwise the rule its tracks were picked by.</summary>
        [Serialize] private int tracksVersion;
        [Serialize] private List<TrackState> tracks = new List<TrackState>();
        [Serialize] private int trackA = -1;
        [Serialize] private int trackB = -1;
        /// <summary>The cycle of the next review of the followed tracks.</summary>
        [Serialize] private int nextReview = -1;
        /// <summary>Every track's value at each closed day, <see cref="LifeTracks.Count"/> values a day, oldest first.</summary>
        [Serialize] private List<float> trackLog = new List<float>();
        [Serialize] private bool thriving;
        /// <summary>M4 only: milestones the single meter reached; read once by the move to tracks.</summary>
        [Serialize] private int milestonesReached;
        /// <summary>Cards waiting for a choice, <see cref="CardsPerChoice"/> or fewer per track level, oldest first.</summary>
        [Serialize] private List<LifeCard> pending = new List<LifeCard>();
        /// <summary>Perks chosen, in order (before the tracks: the M4 life traits, read once by the move to tracks).</summary>
        [Serialize] private List<LifeTraitRecord> lifeTraits = new List<LifeTraitRecord>();
        /// <summary>Days each skill group was worked (once a day).</summary>
        [Serialize] private List<Tally> workDays = new List<Tally>();
        [Serialize] private List<string> todayWork = new List<string>();

        private static readonly float[] goodScratch = new float[LifeTracks.Count];

        public bool Thriving => thriving;

        /// <summary>The followed tracks (None until assigned; assigned on first use while Fulfilment is on).</summary>
        public LifeTrack TrackA
        {
            get
            {
                EnsureTracks();
                return (LifeTrack)trackA;
            }
        }

        public LifeTrack TrackB
        {
            get
            {
                EnsureTracks();
                return (LifeTrack)trackB;
            }
        }

        public bool Follows(LifeTrack t) => t != LifeTrack.None && ((int)t == trackA || (int)t == trackB);

        public float TrackValue(LifeTrack t) => LifeTracks.Valid(t) && (int)t < tracks.Count ? tracks[(int)t].Value : 0f;

        /// <summary>Average daily good points of the track lately (0 to 3), followed or not.</summary>
        public float TrackActivity(LifeTrack t) => LifeTracks.Valid(t) && (int)t < tracks.Count ? tracks[(int)t].Activity : 0f;

        /// <summary>The perk chosen at a track's level (0: 33, 1: 66, 2: 100), or null.</summary>
        public string ChosenPerk(LifeTrack t, int level) => LifeTracks.Valid(t) && (int)t < tracks.Count ? tracks[(int)t].ChosenAt(level) : null;

        /// <summary>True while the perk chosen at that level is held (the track followed and at the level, with hysteresis).</summary>
        public bool HoldsPerk(LifeTrack t, int level) => Follows(t) && ChosenPerk(t, level) != null && tracks[(int)t].IsHeld(level);

        /// <summary>True while the track holds level <paramref name="level"/> (0: 33, 1: 66, 2: 100), with hysteresis, chosen or not.</summary>
        public bool LevelHeld(LifeTrack t, int level) => LifeTracks.Valid(t) && (int)t < tracks.Count && tracks[(int)t].IsHeld(level);

        /// <summary>Every track's value at each closed day, <see cref="LifeTracks.Count"/> values a day, oldest first.</summary>
        public IReadOnlyList<float> TrackLog => trackLog;

        public int NextReview => nextReview;

        /// <summary>Perks chosen, in order.</summary>
        public IReadOnlyList<LifeTraitRecord> EarnedPerks => lifeTraits;

        public int MilestonesReached => milestonesReached;

        /// <summary>Track levels waiting for a choice.</summary>
        public int PendingCount
        {
            get
            {
                int n = 0, lastTrack = -2, lastLevel = -1;
                foreach (LifeCard c in pending)
                {
                    if (c.Track != lastTrack || c.Milestone != lastLevel)
                    {
                        n++;
                        lastTrack = c.Track;
                        lastLevel = c.Milestone;
                    }
                }
                return n;
            }
        }

        /// <summary>The track of the oldest waiting choice, or None.</summary>
        public LifeTrack PendingTrack => pending.Count > 0 ? (LifeTrack)pending[0].Track : LifeTrack.None;

        /// <summary>The level of the oldest waiting choice (33, 66 or 100), or 0.</summary>
        public int PendingMilestone => pending.Count > 0 ? pending[0].Milestone : 0;

        /// <summary>The cards of the oldest waiting choice, first card first (empty when nothing waits).</summary>
        public List<LifeCard> PendingCards
        {
            get
            {
                List<LifeCard> cards = new List<LifeCard>(CardsPerChoice);
                if (pending.Count == 0)
                {
                    return cards;
                }
                int track = pending[0].Track, level = pending[0].Milestone;
                foreach (LifeCard c in pending)
                {
                    if (c.Track == track && c.Milestone == level)
                    {
                        cards.Add(c);
                    }
                }
                return cards;
            }
        }

        public IReadOnlyList<Tally> WorkDays => workDays;

        private void SpawnFulfilment()
        {
            tracks ??= new List<TrackState>();
            trackLog ??= new List<float>();
            pending ??= new List<LifeCard>();
            lifeTraits ??= new List<LifeTraitRecord>();
            workDays ??= new List<Tally>();
            todayWork ??= new List<string>();
            pending.RemoveAll(c => c == null || string.IsNullOrEmpty(c.TraitId));
            workDays.RemoveAll(t => t == null || string.IsNullOrEmpty(t.Id));
            if (!LifeOptions.Fulfilment)
            {
                return;
            }
            // A Duplicant just printed gets its interests after it spawns: a fresh record picks its tracks on first use.
            if (tracksVersion >= TracksVersion || history.Count > 0 || fulfilment > 0f || lifeTraits.Count > 0)
            {
                EnsureTracks();
            }
            UpdateThrivingEffect();
            SyncPerks();
        }

        /// <summary>A work of this skill group was finished today.</summary>
        public void NoteWorkGroup(string skillGroup)
        {
            if (!string.IsNullOrEmpty(skillGroup) && !todayWork.Contains(skillGroup))
            {
                todayWork.Add(skillGroup);
            }
        }

        private void CloseWorkDay()
        {
            foreach (string g in todayWork)
            {
                Count(workDays, g);
            }
        }

        // ---- Tracks: assignment ----

        /// <summary>Gives the record its six tracks and two followed ones, moving an M4 meter over, while Fulfilment is on.</summary>
        private void EnsureTracks()
        {
            if (!LifeOptions.Fulfilment)
            {
                return;
            }
            while (tracks.Count < LifeTracks.Count)
            {
                tracks.Add(new TrackState());
            }
            if (tracksVersion >= TracksVersion && LifeTracks.Valid((LifeTrack)trackA) && LifeTracks.Valid((LifeTrack)trackB))
            {
                return;
            }
            bool fromMeter = tracksVersion == 0;
            tracksVersion = TracksVersion;
            if (fromMeter)
            {
                MoveFromMeter();
            }
            else
            {
                AssignTracks();
            }
            nextReview = SocialLedger.Cycle + ReviewCycles;
            UpdateRewards();
        }

        /// <summary>
        /// The move from the M4 meter: work days seed the activity, the two tracks are picked, both start at the old meter,
        /// an M4 life trait that is now a perk of a followed track is remembered at the level it was earned at, and the old
        /// trait ids leave the Duplicant (the morale ones are gone).
        /// </summary>
        private void MoveFromMeter()
        {
            foreach (Tally w in workDays)
            {
                LifeTrack t = LifeTracks.OfSkillGroup(w.Id);
                if (t != LifeTrack.None)
                {
                    tracks[(int)t].Activity = Mathf.Min(DailyCap, tracks[(int)t].Activity + Mathf.Min(1f, w.Count / ActivityDays));
                }
            }
            AssignTracks();
            float seed = Mathf.Clamp(fulfilment, 0f, TrackMax);
            tracks[trackA].Value = seed;
            tracks[trackB].Value = seed;
            List<LifeTraitRecord> kept = new List<LifeTraitRecord>();
            foreach (LifeTraitRecord old in lifeTraits)
            {
                LifePerks.Perk perk = old != null ? LifePerks.Find(old.Id) : null;
                if (perk == null || !Follows(perk.Track))
                {
                    continue;
                }
                TrackState ts = tracks[(int)perk.Track];
                int at = System.Array.IndexOf(Milestones, old.Milestone);
                for (int k = 0; k < Milestones.Length; k++)
                {
                    int level = (Mathf.Max(0, at) + k) % Milestones.Length;
                    if (ts.ChosenAt(level) == null)
                    {
                        ts.SetChosen(level, perk.Id);
                        kept.Add(new LifeTraitRecord { Id = perk.Id, Milestone = Milestones[level], Cycle = old.Cycle });
                        break;
                    }
                }
            }
            lifeTraits = kept;
            pending.Clear();
            milestonesReached = 0;
            if (TryGetComponent(out Traits traits))
            {
                traits.GetTraitIds().RemoveAll(id => id != null && id.StartsWith("DupeLife_", StringComparison.Ordinal));
            }
        }

        /// <summary>What the tracks are picked from, for this Duplicant now.</summary>
        public TrackProfile Profile()
        {
            TrackProfile p = new TrackProfile { Id = SocialLedger.IdOf(this) };
            if (TryGetComponent(out MinionResume resume) && resume.AptitudeBySkillGroup != null)
            {
                foreach (Database.SkillGroup g in Db.Get().SkillGroups.resources)
                {
                    if (resume.AptitudeBySkillGroup.TryGetValue(g.IdHash, out float aptitude) && aptitude > 0f)
                    {
                        p.AddInterest(g.Id);
                    }
                }
            }
            if (TryGetComponent(out Traits traits))
            {
                foreach (Trait t in traits.TraitList)
                {
                    p.AddTrait(t.Id);
                }
            }
            int others = 0;
            foreach (LifeRecord r in live)
            {
                if (r != null && r.tracks.Count == LifeTracks.Count)
                {
                    others++;
                    for (int t = 0; t < LifeTracks.Count; t++)
                    {
                        p.ColonyActivity[t] += r.tracks[t].Activity;
                    }
                }
            }
            for (int t = 0; t < LifeTracks.Count; t++)
            {
                p.Activity[t] = t < tracks.Count ? tracks[t].Activity : 0f;
                p.ColonyActivity[t] = others > 0 ? p.ColonyActivity[t] / others : p.Activity[t];
            }
            return p;
        }

        /// <summary>Follows a work track (A) and a lifestyle track (B) by <see cref="TrackPicker"/>; a track dropped here stops its perks and cards.</summary>
        private void AssignTracks()
        {
            int oldA = trackA, oldB = trackB;
            TrackPicker.Pick(Profile(), out LifeTrack work, out LifeTrack lifestyle);
            trackA = (int)work;
            trackB = (int)lifestyle;
            Drop(oldA);
            Drop(oldB);
        }

        private void Drop(int t)
        {
            if (t >= 0 && t < tracks.Count && t != trackA && t != trackB)
            {
                tracks[t].Held = 0;
                pending.RemoveAll(c => c.Track == t);
            }
        }

        /// <summary>The track's score in its role here: work for track A, lifestyle for B, the better of the two otherwise.</summary>
        public float Score(LifeTrack t)
        {
            if (!LifeTracks.Valid(t))
            {
                return 0f;
            }
            TrackProfile p = Profile();
            if ((int)t == trackA)
            {
                return TrackPicker.WorkScore(p, t);
            }
            if ((int)t == trackB)
            {
                return TrackPicker.LifestyleScore(p, t);
            }
            return Mathf.Max(System.Array.IndexOf(TrackPicker.WorkTracks, t) >= 0 ? TrackPicker.WorkScore(p, t) : float.MinValue,
                System.Array.IndexOf(TrackPicker.LifestyleTracks, t) >= 0 ? TrackPicker.LifestyleScore(p, t) : float.MinValue);
        }

        /// <summary>
        /// The review every <see cref="ReviewCycles"/> cycles: the best work track replaces track A, and the best lifestyle
        /// track replaces B, only when it scores <see cref="ReplaceMargin"/> more in that role. A dropped track keeps its
        /// value and chosen perks for later; its perks stop and its waiting cards go.
        /// </summary>
        private void Review()
        {
            nextReview = SocialLedger.Cycle + ReviewCycles;
            TrackProfile p = Profile();
            LifeTrack a = (LifeTrack)trackA, b = (LifeTrack)trackB;
            LifeTrack work = TrackPicker.BestWork(p, b);
            if (work != a && TrackPicker.WorkScore(p, work) >= TrackPicker.WorkScore(p, a) + ReplaceMargin)
            {
                trackA = (int)work;
                Drop((int)a);
            }
            LifeTrack lifestyle = TrackPicker.BestLifestyle(p, (LifeTrack)trackA);
            if (lifestyle != b && TrackPicker.LifestyleScore(p, lifestyle) >= TrackPicker.LifestyleScore(p, b) + ReplaceMargin)
            {
                trackB = (int)lifestyle;
                Drop((int)b);
            }
        }

        // ---- Tracks: the day ----

        /// <summary>Sums a day's events: good points per track, likes, and bad points (the pet peeve doubled).</summary>
        private void SumDay(List<int> events, float[] good, out float like, out float bad)
        {
            int peeve = PetPeeveIndex();
            like = 0f;
            bad = 0f;
            for (int t = 0; t < good.Length; t++)
            {
                good[t] = 0f;
            }
            foreach (int k in events)
            {
                LifeEvent e = (LifeEvent)k;
                float v = LifeEvents.Value(e);
                if (v < 0f)
                {
                    bad += k == peeve ? 2f * v : v;
                }
                else if (LifeEvents.IsLike(e))
                {
                    like += v;
                }
                else
                {
                    LifeTrack t = TrackFed(e);
                    if (LifeTracks.Valid(t))
                    {
                        good[(int)t] += v;
                    }
                }
            }
        }

        /// <summary>
        /// The track a good event feeds. Work in an interest feeds the followed work track, which is picked from the
        /// interests: an artist painting feeds Expression, not Craft.
        /// </summary>
        public LifeTrack TrackFed(LifeEvent e) =>
            e == LifeEvent.WorkedInInterest && LifeTracks.Valid((LifeTrack)trackA) ? (LifeTrack)trackA : LifeEvents.TrackOf(e);

        private float Gain(int track, float good, float like, float bad)
        {
            float fed = good + like * LikeShare;
            float gain = fed + (track == trackB ? bad * BadShare : 0f) - (fed > 0f ? 0f : DecayPerIdleDay);
            return Mathf.Clamp(gain, -DailyCap, DailyCap);
        }

        /// <summary>What today's events so far would add to a followed track at day end (0 for a track not followed).</summary>
        public float TodayGain(LifeTrack t)
        {
            if (!Follows(t))
            {
                return 0f;
            }
            SumDay(today, goodScratch, out float like, out float bad);
            return Gain((int)t, goodScratch[(int)t], like, bad);
        }

        /// <summary>Day end, Fulfilment on: moves the followed tracks and every track's activity, then the rewards.</summary>
        private void CloseTracks()
        {
            EnsureTracks();
            if (!LifeTracks.Valid((LifeTrack)trackA))
            {
                return;
            }
            SumDay(today, goodScratch, out float like, out float bad);
            for (int t = 0; t < LifeTracks.Count; t++)
            {
                TrackState ts = tracks[t];
                ts.Activity += (Mathf.Min(goodScratch[t], DailyCap) - ts.Activity) / ActivityDays;
                if (t == trackA || t == trackB)
                {
                    ts.Value = Mathf.Clamp(ts.Value + Gain(t, goodScratch[t], like, bad), 0f, TrackMax);
                }
                trackLog.Add(ts.Value);
            }
            if (trackLog.Count > HistoryDays * LifeTracks.Count)
            {
                trackLog.RemoveRange(0, trackLog.Count - HistoryDays * LifeTracks.Count);
            }
            if (SocialLedger.Cycle >= nextReview)
            {
                Review();
            }
            UpdateRewards();
        }

        // ---- Rewards ----

        /// <summary>After the tracks moved: Thriving, which perks are held, and new cards at a level reached with no card chosen.</summary>
        private void UpdateRewards()
        {
            if (!LifeTracks.Valid((LifeTrack)trackA) || !LifeTracks.Valid((LifeTrack)trackB))
            {
                return;
            }
            fulfilment = (tracks[trackA].Value + tracks[trackB].Value) / 2f;
            if (!thriving && fulfilment >= ThrivingOn)
            {
                thriving = true;
            }
            else if (thriving && fulfilment < ThrivingOff)
            {
                thriving = false;
            }
            UpdateThrivingEffect();
            UpdateLevels(trackA);
            UpdateLevels(trackB);
            SyncPerks();
        }

        private void UpdateLevels(int t)
        {
            TrackState ts = tracks[t];
            for (int i = 0; i < Milestones.Length; i++)
            {
                int level = Milestones[i];
                if (ts.Value >= level)
                {
                    ts.SetHeld(i, true);
                }
                else if (ts.Value < level - PerkMargin)
                {
                    ts.SetHeld(i, false);
                }
                if (ts.Value >= level && ts.ChosenAt(i) == null && !pending.Exists(c => c.Track == t && c.Milestone == level))
                {
                    Offer(t, i);
                }
            }
        }

        private void UpdateThrivingEffect()
        {
            if (TryGetComponent(out Effects effects) && Db.Get().effects.TryGet(LifePerks.ThrivingEffect) != null)
            {
                Set(effects, LifePerks.ThrivingEffect, thriving);
            }
        }

        private static void Set(Effects effects, string id, bool on)
        {
            bool has = effects.HasEffect(id);
            if (on && !has)
            {
                effects.Add(id, true);
            }
            else if (!on && has)
            {
                effects.Remove(id);
            }
        }

        /// <summary>Adds the perk traits (and their tags) the record holds and removes the others. Fulfilment on only (the traits exist then).</summary>
        private void SyncPerks()
        {
            if (!LifeOptions.Fulfilment || !TryGetComponent(out Traits traits))
            {
                return;
            }
            foreach (LifePerks.Perk p in LifePerks.All)
            {
                Trait trait = Db.Get().traits.TryGet(p.Id);
                if (trait == null)
                {
                    continue;
                }
                bool want = Holds(p);
                bool has = traits.HasTrait(trait);
                if (want && !has)
                {
                    traits.Add(trait);
                }
                else if (!want && has)
                {
                    traits.Remove(trait);
                }
                if (p.Tag.IsValid)
                {
                    if (want)
                    {
                        gameObject.AddTag(p.Tag);
                    }
                    else
                    {
                        gameObject.RemoveTag(p.Tag);
                    }
                }
            }
        }

        private bool Holds(LifePerks.Perk p)
        {
            if (!Follows(p.Track))
            {
                return false;
            }
            TrackState ts = tracks[(int)p.Track];
            for (int i = 0; i < Milestones.Length; i++)
            {
                if (ts.ChosenAt(i) == p.Id)
                {
                    return ts.IsHeld(i);
                }
            }
            return false;
        }

        private void Offer(int track, int levelIndex)
        {
            List<LifeCard> cards = DrawCards((LifeTrack)track, levelIndex);
            if (cards.Count == 0)
            {
                return;
            }
            if (LifeColony.ChooseForMe)
            {
                Grant(cards[0]);
            }
            else
            {
                pending.AddRange(cards);
            }
        }

        /// <summary>Takes card <paramref name="index"/> of the oldest waiting choice. False when nothing waits or the index is out of range.</summary>
        public bool Choose(int index)
        {
            List<LifeCard> cards = PendingCards;
            if (index < 0 || index >= cards.Count)
            {
                return false;
            }
            int track = cards[0].Track, level = cards[0].Milestone;
            pending.RemoveAll(c => c.Track == track && c.Milestone == level);
            return Grant(cards[index]);
        }

        /// <summary>"Choose for me": every waiting choice takes its first card.</summary>
        public void ChooseAllFirst()
        {
            while (pending.Count > 0)
            {
                Choose(0);
            }
        }

        private bool Grant(LifeCard card)
        {
            int level = System.Array.IndexOf(Milestones, card.Milestone);
            if (level < 0 || card.Track < 0 || card.Track >= tracks.Count || tracks[card.Track].ChosenAt(level) != null)
            {
                return false;
            }
            tracks[card.Track].SetChosen(level, card.TraitId);
            lifeTraits.Add(new LifeTraitRecord { Id = card.TraitId, Milestone = card.Milestone, Cycle = SocialLedger.Cycle });
            SyncPerks();
            return true;
        }

        // ---- Drawing the cards ----

        /// <summary>
        /// Up to three cards for a track's level: that track's perks not chosen at another level and of use to this
        /// Duplicant, the one their record points to most first (work days in its skill groups plus days its events were
        /// met), then the catalogue's order.
        /// </summary>
        public List<LifeCard> DrawCards(LifeTrack track, int levelIndex)
        {
            List<LifeCard> cards = new List<LifeCard>();
            if (!LifeTracks.Valid(track) || levelIndex < 0 || levelIndex >= Milestones.Length)
            {
                return cards;
            }
            EnsureTracks();
            TrackState ts = (int)track < tracks.Count ? tracks[(int)track] : null;
            List<KeyValuePair<int, LifeCard>> ranked = new List<KeyValuePair<int, LifeCard>>();
            for (int i = 0; i < LifePerks.All.Length; i++)
            {
                LifePerks.Perk p = LifePerks.All[i];
                if (p.Track != track || (ts != null && ts.HasChosen(p.Id)) || !LifePerks.Suits(p, gameObject))
                {
                    continue;
                }
                LifeCard card = Reason(p);
                card.Track = (int)track;
                card.Milestone = Milestones[levelIndex];
                ranked.Add(new KeyValuePair<int, LifeCard>(i, card));
            }
            ranked.Sort((a, b) => a.Value.Times != b.Value.Times ? b.Value.Times.CompareTo(a.Value.Times) : a.Key.CompareTo(b.Key));
            for (int i = 0; i < ranked.Count && cards.Count < CardsPerChoice; i++)
            {
                cards.Add(ranked[i].Value);
            }
            return cards;
        }

        /// <summary>A card for the perk with its reason: the work or event of the record behind it most, and the days in all.</summary>
        private LifeCard Reason(LifePerks.Perk p)
        {
            LifeCard card = new LifeCard { TraitId = p.Id, KindValue = (int)LifeCardKind.Other, Subject = "" };
            int top = 0;
            foreach (string g in p.Groups)
            {
                int days = 0;
                foreach (Tally w in workDays)
                {
                    if (w.Id == g)
                    {
                        days = w.Count;
                    }
                }
                card.Times += days;
                if (days > top)
                {
                    top = days;
                    card.KindValue = (int)LifeCardKind.Work;
                    card.Subject = g;
                }
            }
            foreach (LifeEvent e in p.Events)
            {
                int days = DaysMet(e);
                card.Times += days;
                if (days > top)
                {
                    top = days;
                    card.KindValue = (int)LifeCardKind.Event;
                    card.Subject = ((int)e).ToString();
                }
            }
            return card;
        }

        // ---- Tests ----

        /// <summary>Tests: puts a track at <paramref name="value"/> and applies the rewards, as a closed day would.</summary>
        public void SetTrackForTest(LifeTrack t, float value)
        {
            EnsureTracks();
            tracks[(int)t].Value = Mathf.Clamp(value, 0f, TrackMax);
            UpdateRewards();
        }

        /// <summary>Tests: follows these two tracks.</summary>
        public void FollowForTest(LifeTrack a, LifeTrack b)
        {
            EnsureTracks();
            trackA = (int)a;
            trackB = (int)b;
            UpdateRewards();
        }

        public void SetActivityForTest(LifeTrack t, float activity)
        {
            EnsureTracks();
            tracks[(int)t].Activity = activity;
        }

        /// <summary>Tests: makes the record one picked by the first rule (these two tracks) and lets it be picked again.</summary>
        public void RepickForTest(LifeTrack a, LifeTrack b)
        {
            EnsureTracks();
            tracksVersion = 1;
            trackA = (int)a;
            trackB = (int)b;
            EnsureTracks();
        }

        /// <summary>Tests: runs the review now, as if its cycle had come.</summary>
        public void ReviewForTest()
        {
            EnsureTracks();
            Review();
            UpdateRewards();
        }

        /// <summary>Tests: makes the record an M4 one (the single meter, these life traits earned at these milestones) and moves it to tracks.</summary>
        public void MoveFromMeterForTest(float meter, string[] traitIds, int[] atMilestones)
        {
            tracksVersion = 0;
            trackA = trackB = -1;
            tracks.Clear();
            pending.Clear();
            fulfilment = meter;
            milestonesReached = atMilestones.Length;
            lifeTraits = new List<LifeTraitRecord>();
            for (int i = 0; i < traitIds.Length; i++)
            {
                lifeTraits.Add(new LifeTraitRecord { Id = traitIds[i], Milestone = atMilestones[i], Cycle = SocialLedger.Cycle });
            }
            EnsureTracks();
        }

        private void CopyFulfilmentFrom(LifeRecord other)
        {
            tracksVersion = other.tracksVersion;
            tracks = new List<TrackState>();
            foreach (TrackState t in other.tracks ?? tracks)
            {
                tracks.Add(t.Copy());
            }
            trackA = other.trackA;
            trackB = other.trackB;
            nextReview = other.nextReview;
            trackLog = Copy(other.trackLog);
            thriving = other.thriving;
            milestonesReached = other.milestonesReached;
            pending = new List<LifeCard>();
            foreach (LifeCard c in other.pending ?? pending)
            {
                pending.Add(c.Copy());
            }
            lifeTraits = new List<LifeTraitRecord>();
            foreach (LifeTraitRecord t in other.lifeTraits ?? lifeTraits)
            {
                lifeTraits.Add(new LifeTraitRecord { Id = t.Id, Milestone = t.Milestone, Cycle = t.Cycle });
            }
            workDays = Tally.CopyAll(other.workDays);
            todayWork = Copy(other.todayWork);
        }

        private void ResetFulfilmentForTest()
        {
            tracksVersion = 0;
            tracks.Clear();
            trackA = trackB = -1;
            trackLog.Clear();
            thriving = false;
            milestonesReached = 0;
            pending.Clear();
            lifeTraits.Clear();
            workDays.Clear();
            todayWork.Clear();
            UpdateThrivingEffect();
            SyncPerks();
        }
    }

    /// <summary>One track of a record: its value, its recent activity, the perk chosen at each level and the levels held.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class TrackState
    {
        [Serialize] public float Value;
        /// <summary>Average daily good points lately (0 to 3).</summary>
        [Serialize] public float Activity;
        /// <summary>The perk id chosen at each level (33, 66, 100); empty when none.</summary>
        [Serialize] public List<string> Chosen = new List<string>();
        /// <summary>Levels held, one bit per level.</summary>
        [Serialize] public int Held;

        public string ChosenAt(int level) => Chosen != null && level >= 0 && level < Chosen.Count && !string.IsNullOrEmpty(Chosen[level]) ? Chosen[level] : null;

        public bool HasChosen(string id) => Chosen != null && Chosen.Contains(id);

        public void SetChosen(int level, string id)
        {
            Chosen ??= new List<string>();
            while (Chosen.Count <= level)
            {
                Chosen.Add("");
            }
            Chosen[level] = id;
        }

        public bool IsHeld(int level) => (Held & (1 << level)) != 0;

        public void SetHeld(int level, bool on) => Held = on ? Held | (1 << level) : Held & ~(1 << level);

        public TrackState Copy() => new TrackState { Value = Value, Activity = Activity, Chosen = Chosen == null ? new List<string>() : new List<string>(Chosen), Held = Held };
    }

    /// <summary>What a perk card's reason is drawn from.</summary>
    public enum LifeCardKind
    {
        /// <summary>Work days in a skill group (Subject: the group id).</summary>
        Work = 0,
        /// <summary>M4 only: a like.</summary>
        Like = 1,
        /// <summary>Days an event was met (Subject: the event's number).</summary>
        Event = 2,
        /// <summary>Nothing in the record yet.</summary>
        Other = 3,
    }

    /// <summary>One card of a perk choice and why it was drawn ("Mined on 96 days", "Woken by the light on 9 days").</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class LifeCard
    {
        [Serialize] public string TraitId;
        [Serialize] public int KindValue;
        /// <summary>Work: the skill group id; event: the event's number.</summary>
        [Serialize] public string Subject;
        /// <summary>Days behind the card.</summary>
        [Serialize] public int Times;
        /// <summary>The level (33, 66 or 100).</summary>
        [Serialize] public int Milestone;
        /// <summary>The track (<see cref="LifeTrack"/>).</summary>
        [Serialize] public int Track;

        public LifeCardKind Kind => (LifeCardKind)KindValue;

        public LifeCard Copy() => new LifeCard { TraitId = TraitId, KindValue = KindValue, Subject = Subject, Times = Times, Milestone = Milestone, Track = Track };
    }

    /// <summary>A perk chosen: which, at which level, on which cycle.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class LifeTraitRecord
    {
        [Serialize] public string Id;
        [Serialize] public int Milestone;
        [Serialize] public int Cycle;
    }
}
