using System.Collections.Generic;
using GravitasToolkit.Features.Blueprints.Ui;
using UnityEngine;
using T = GravitasToolkit.Features.Dupes.Ui.DupeText;

namespace GravitasToolkit.Features.Dupes.Ui
{
    /// <summary>The editor's body: the left column (card, single choices) and the right column (interests, traits, Bionic systems).</summary>
    internal sealed partial class DupeEditor
    {
        public DupeCardView CardView { get; private set; }
        public DupeSlot OutfitSlot { get; private set; }
        public DupeSlot StressSlot { get; private set; }
        public DupeSlot JoySlot { get; private set; }
        public DupeSection InterestsSection { get; private set; }
        public DupeSection TraitsSection { get; private set; }
        public DupeSection BionicSection { get; private set; }
        public DupeAddRow AddInterestRow { get; private set; }
        public DupeAddRow AddTraitRow { get; private set; }
        public DupeBionicRow BoosterRow { get; private set; }
        public DupeBionicRow BugRow { get; private set; }
        private DupePool<DupeInterestRow> interestRows;
        private DupePool<DupeTraitRow> traitRows;
        private DupeScroll traitScroll;
        private DupeSection chosenSection;
        private DupeScroll chosenScroll;
        private DupePool<DupeChosenRow> chosenRows;

        /// <summary>The interest and trait rows currently shown (tests).</summary>
        public List<DupeInterestRow> InterestRows
        {
            get
            {
                var list = new List<DupeInterestRow>();
                for (int i = 0; interestRows != null && i < interestRows.Count; i++)
                {
                    list.Add(interestRows[i]);
                }
                return list;
            }
        }

        public List<DupeTraitRow> TraitRows
        {
            get
            {
                var list = new List<DupeTraitRow>();
                for (int i = 0; traitRows != null && i < traitRows.Count; i++)
                {
                    list.Add(traitRows[i]);
                }
                return list;
            }
        }

        private void ForgetViews()
        {
            CardView = null;
            OutfitSlot = StressSlot = JoySlot = null;
            InterestsSection = TraitsSection = BionicSection = null;
            AddInterestRow = AddTraitRow = null;
            BoosterRow = BugRow = null;
            interestRows = null;
            traitRows = null;
            traitScroll = null;
            chosenSection = null;
            chosenScroll = null;
            chosenRows = null;
            ForgetChooser();
        }

        private float BodyH => WinH - 4f - FootH - (BodyY - 2f);

        private void BindBody()
        {
            IDupeSession s = Session;
            bool picking = Chooser != null;
            float top = Pad;
            float h = BodyH - 2f * Pad;
            float colW = picking ? (ShortLayout ? ShortColW : DockColW) : ShortLayout ? ShortColW : ColW;
            float mainX = Pad + colW + Gap;
            float mainW = InnerW - mainX - Pad;
            // Only what this layout shows is bound; the rest is hidden afterwards (nothing is toggled off and on).
            used = 0;
            if (picking)
            {
                if (ShortLayout)
                {
                    BindChosenColumn(Pad, top, colW, h);
                    used |= UsedChosen;
                }
                else
                {
                    EnsureCard().Bind(Pad, top, colW, h, Chooser, false);
                    used |= UsedCard;
                }
                BindChooser(mainX, top, mainW, h);
                used |= UsedChooser;
                HideUnused();
                return;
            }
            if (s.Bionic)
            {
                float slotsH = SlotsHeight(colW);
                if (!ShortLayout)
                {
                    EnsureCard().Bind(Pad, top, colW, h - slotsH - 6f, null, false);
                    used |= UsedCard;
                }
                else if (h - slotsH - 6f - NameBarAndBorders >= 110f)
                {
                    EnsureCard().Bind(Pad, top, colW, h - slotsH - 6f, null, true);
                    used |= UsedCard;
                }
                BindSlots(Pad, top + h - slotsH, colW);
                BindBionic(mainX, top, mainW, h);
                used |= UsedSlots | UsedBionic;
                HideUnused();
                return;
            }
            if (ShortLayout)
            {
                // Short screens: interests under the portrait, traits get the right column; the portrait only with 110 units or more.
                float slotsH = SlotsHeight(colW);
                float interestsH = InterestsHeight(false);
                float free = h - slotsH - 6f - interestsH - 6f;
                float y = top;
                if (free - NameBarAndBorders >= 110f)
                {
                    EnsureCard().Bind(Pad, top, colW, free, null, true);
                    used |= UsedCard;
                    y += free + 6f;
                }
                else
                {
                    interestsH = h - slotsH - 6f;
                }
                BindInterests(Pad, y, colW, interestsH, false);
                BindSlots(Pad, top + h - slotsH, colW);
                BindTraits(mainX, top, mainW, h);
                used |= UsedSlots | UsedInterests | UsedTraits;
                HideUnused();
                return;
            }
            float slots = SlotsHeight(colW);
            EnsureCard().Bind(Pad, top, colW, h - slots - 6f, null, false);
            BindSlots(Pad, top + h - slots, colW);
            float ih = InterestsHeight(s.State.Interests.Count > 3);
            BindInterests(mainX, top, mainW, ih, s.State.Interests.Count > 3);
            BindTraits(mainX, top + ih + 8f, mainW, h - ih - 8f);
            used |= UsedCard | UsedSlots | UsedInterests | UsedTraits;
            HideUnused();
        }

        private const int UsedCard = 1;
        private const int UsedSlots = 2;
        private const int UsedInterests = 4;
        private const int UsedTraits = 8;
        private const int UsedBionic = 16;
        private const int UsedChosen = 32;
        private const int UsedChooser = 64;
        private int used;

        private void HideUnused()
        {
            if ((used & UsedCard) == 0)
            {
                CardView?.Hide();
            }
            if ((used & UsedSlots) == 0)
            {
                DupeUi.Show(OutfitSlot, false);
                DupeUi.Show(StressSlot, false);
                DupeUi.Show(JoySlot, false);
            }
            if ((used & UsedInterests) == 0)
            {
                DupeUi.Show(InterestsSection, false);
            }
            if ((used & UsedTraits) == 0)
            {
                DupeUi.Show(TraitsSection, false);
            }
            if ((used & UsedBionic) == 0)
            {
                DupeUi.Show(BionicSection, false);
            }
            if ((used & UsedChosen) == 0)
            {
                DupeUi.Show(chosenSection, false);
            }
            if ((used & UsedChooser) == 0)
            {
                HideChooser();
            }
        }

        private const float NameBarAndBorders = 2f + 28f + 2f + 2f + 2f;

        private DupeCardView EnsureCard()
        {
            if (CardView == null)
            {
                CardView = new DupeCardView(body, this);
            }
            return CardView;
        }

        // ------------------------------------------------------------------------------------------------ single choices

        private float SlotsHeight(float w)
        {
            EnsureSlots();
            // Measured by binding (a long name wraps a slot onto two lines); the real place is set right after.
            return BindSlots(0f, 0f, w);
        }

        private void EnsureSlots()
        {
            if (OutfitSlot != null)
            {
                return;
            }
            OutfitSlot = DupeSlot.Create(body, T.Outfit, () => TogglePopover(DupePopoverKind.Outfit, (RectTransform)OutfitSlot.transform, true),
                () => Act(Session.RerollOutfit()), T.RandomOutfit);
            StressSlot = DupeSlot.Create(body, T.StressReaction, () => TogglePopover(DupePopoverKind.Stress, (RectTransform)StressSlot.transform, true),
                () => Act(Session.RerollStress()), T.RerollOne);
            JoySlot = DupeSlot.Create(body, T.OverjoyedResponse, () => TogglePopover(DupePopoverKind.Joy, (RectTransform)JoySlot.transform, true),
                () => Act(Session.RerollJoy()), T.RerollOne);
        }

        private float BindSlots(float x, float y, float w)
        {
            EnsureSlots();
            IDupeSession s = Session;
            IReadOnlyList<DupeOutfitInfo> outfits = s.OutfitChoices();
            DupeOutfitInfo outfit = CurrentOutfit();
            IReadOnlyList<DupeTraitInfo> stress = s.StressChoices();
            IReadOnlyList<DupeTraitInfo> joy = s.JoyChoices();
            float h = 0f;
            DupeUi.Show(OutfitSlot, true);
            DupeUi.Show(StressSlot, true);
            DupeUi.Show(JoySlot, true);
            h += OutfitSlot.Bind(x, y + h, w, DupeArt.Outfit(outfit, s.Personality), outfit != null ? outfit.Name : string.Empty, outfits.Count <= 1, true,
                PopoverIs(DupePopoverKind.Outfit)) + 6f;
            h += StressSlot.Bind(x, y + h, w, DupeArt.Reaction(s.State.Stress, false), s.State.Stress != null ? s.State.Stress.Name : string.Empty, stress.Count <= 1,
                s.CanReroll, PopoverIs(DupePopoverKind.Stress)) + 6f;
            h += JoySlot.Bind(x, y + h, w, DupeArt.Reaction(s.State.Joy, true), s.State.Joy != null ? s.State.Joy.Name : string.Empty, joy.Count <= 1,
                s.CanReroll, PopoverIs(DupePopoverKind.Joy));
            return h;
        }

        /// <summary>The outfit the session has, as an entry of the card's list (or the "no outfit" entry).</summary>
        public DupeOutfitInfo CurrentOutfit()
        {
            IReadOnlyList<DupeOutfitInfo> list = Session.OutfitChoices();
            string id = Session.State.Outfit;
            foreach (DupeOutfitInfo o in list)
            {
                if (o.Id == id)
                {
                    return o;
                }
            }
            return list.Count > 0 ? list[0] : null;
        }

        // ------------------------------------------------------------------------------------------------ interests

        private float InterestsHeight(bool two)
        {
            int n = Session.State.Interests.Count;
            int rows = two ? (n + 1) / 2 : n;
            return DupeSection.HeadH + 4f + rows * DupeInterestRow.Height + 4f + 4f + DupeAddRow.Height + 6f;
        }

        private void BindInterests(float x, float y, float w, float h, bool two)
        {
            IDupeSession s = Session;
            if (InterestsSection == null)
            {
                InterestsSection = DupeSection.Create(body, "Interests", T.Interests, () => Act(Session.RerollInterests()), T.RerollInterests);
                RectTransform rowsParent = InterestsSection.Body;
                interestRows = new DupePool<DupeInterestRow>(() => DupeInterestRow.Create(rowsParent, this));
                AddInterestRow = DupeAddRow.Create(rowsParent, T.AddInterest, () => OpenChooser(InterestsChooser));
            }
            DupeUi.Show(InterestsSection, true);
            List<DupeInterestInfo> list = s.State.Interests;
            InterestsSection.Bind(x, y, w, h, string.Format(T.Count, list.Count, DupeRules.MaxInterests), null, null, s.CanReroll);
            float inner = w - 12f;
            float colW = two ? (inner - 14f) / 2f : inner;
            var owners = new Dictionary<int, DupeInterestInfo>();
            interestRows.Begin();
            for (int i = 0; i < list.Count; i++)
            {
                DupeInterestInfo info = list[i];
                int a = info.MainAttribute;
                bool first = !owners.TryGetValue(a, out DupeInterestInfo owner);
                if (first)
                {
                    owners[a] = info;
                }
                int col = two ? i % 2 : 0;
                int row = two ? i / 2 : i;
                interestRows.Next().Bind(info, first, owner, 6f + col * (colW + 14f), 4f + row * DupeInterestRow.Height, colW, two || ShortLayout);
            }
            interestRows.End();
            int rows = two ? (list.Count + 1) / 2 : list.Count;
            DupeReason why = s.AddInterestReason;
            string pill = s.CommonInterestChange(out int change) ? T.PillText(change) : null;
            AddInterestRow.Bind(6f, 4f + rows * DupeInterestRow.Height + 4f + 4f, inner, pill, why.IsNone ? null : why.ToString(), Chooser == InterestsChooser);
        }

        // ------------------------------------------------------------------------------------------------ traits

        private void BindTraits(float x, float y, float w, float maxH)
        {
            IDupeSession s = Session;
            if (TraitsSection == null)
            {
                TraitsSection = DupeSection.Create(body, "Traits", T.Traits, () => Act(Session.RerollTraits()), T.RerollTraits);
                traitScroll = DupeScroll.Create(TraitsSection.Body, "Rows", 0f, 0f, 10f, 10f);
                RectTransform content = traitScroll.Content;
                traitRows = new DupePool<DupeTraitRow>(() => DupeTraitRow.Create(content, this));
                AddTraitRow = DupeAddRow.Create(TraitsSection.Body, T.AddTrait, () => OpenChooser(TraitsChooser));
            }
            DupeUi.Show(TraitsSection, true);
            List<DupeTraitInfo> list = s.State.Traits;
            float rowsH = list.Count * DupeTraitRow.Height;
            // The section hugs its rows; when they do not fit, the rows scroll (bar shown) and "+ Add trait" stays under them.
            float fixedH = DupeSection.HeadH + 4f + 4f + DupeAddRow.Height + 6f;
            float viewH = Mathf.Min(rowsH, Mathf.Max(DupeTraitRow.Height, maxH - fixedH));
            float h = fixedH + viewH;
            string surcharge = s.TraitSurcharge > 0 ? T.PillText(-s.TraitSurcharge) : null;
            TraitsSection.Bind(x, y, w, h, string.Format(T.Count, list.Count, DupeRules.MaxTraits), surcharge,
                surcharge != null ? string.Format(T.Surcharge, DupeRules.GameMaxTraits) : null, s.CanReroll);
            traitScroll.Resize(6f, 4f, w - 10f, viewH);
            bool bar = rowsH > viewH + 0.5f;
            float rowW = w - 10f - (bar ? DupeScroll.BarWidth + 4f : 0f);
            traitRows.Begin();
            for (int i = 0; i < list.Count; i++)
            {
                traitRows.Next().Bind(list[i], 0f, i * DupeTraitRow.Height, rowW);
            }
            traitRows.End();
            traitScroll.ContentHeight = rowsH;
            DupeReason why = s.AddTraitReason;
            AddTraitRow.Bind(6f, 4f + viewH + 4f, w - 12f, null, why.IsNone ? null : why.ToString(), Chooser == TraitsChooser);
        }

        // ------------------------------------------------------------------------------------------------ Bionic systems

        private void BindBionic(float x, float y, float w, float maxH)
        {
            IDupeSession s = Session;
            if (BionicSection == null)
            {
                BionicSection = DupeSection.Create(body, "Bionic", T.BionicSystems, null, null);
                RectTransform rows = BionicSection.Body;
                BoosterRow = DupeBionicRow.Create(rows, T.StartingBooster, () => TogglePopover(DupePopoverKind.Booster, (RectTransform)BoosterRow.transform, true),
                    () => Act(Session.RerollBooster()), T.RerollBooster);
                BugRow = DupeBionicRow.Create(rows, T.BionicBug, () => TogglePopover(DupePopoverKind.Bug, (RectTransform)BugRow.transform, true),
                    () => Act(Session.RerollBug()), T.RerollBug);
            }
            DupeUi.Show(BionicSection, true);
            float inner = w - 12f;
            float yy = 6f;
            DupeTraitInfo booster = s.Booster;
            DupeTraitInfo bug = s.Bug;
            // The booster and the bug can be changed exactly where the card's own Reroll exists.
            DupeUi.Show(BoosterRow, booster != null);
            DupeUi.Show(BugRow, bug != null);
            if (booster != null)
            {
                yy += BoosterRow.Bind(booster, 6f, yy, inner, s.CanReroll, PopoverIs(DupePopoverKind.Booster)) + 6f;
            }
            if (bug != null)
            {
                yy += BugRow.Bind(bug, 6f, yy, inner, s.CanReroll, PopoverIs(DupePopoverKind.Bug)) + 6f;
            }
            BionicSection.Bind(x, y, w, Mathf.Min(maxH, DupeSection.HeadH + yy), null);
        }

        // ------------------------------------------------------------------------------------------------ chosen column (short screens)

        private void BindChosenColumn(float x, float y, float w, float h)
        {
            IDupeSession s = Session;
            if (chosenSection == null)
            {
                chosenSection = DupeSection.Create(body, "Chosen", T.Traits, null, null);
                chosenScroll = DupeScroll.Create(chosenSection.Body, "Rows", 0f, 0f, 10f, 10f);
                RectTransform content = chosenScroll.Content;
                chosenRows = new DupePool<DupeChosenRow>(() => DupeChosenRow.Create(content, this));
            }
            DupeUi.Show(chosenSection, true);
            bool traits = Chooser == TraitsChooser;
            string count = traits ? string.Format(T.Count, s.State.Traits.Count, DupeRules.MaxTraits) : string.Format(T.Count, s.State.Interests.Count, DupeRules.MaxInterests);
            string surcharge = traits && s.TraitSurcharge > 0 ? T.PillText(-s.TraitSurcharge) : null;
            chosenSection.SetTitle(traits ? T.Traits : T.Interests);
            chosenSection.Bind(x, y, w, h, count, surcharge, surcharge != null ? string.Format(T.Surcharge, DupeRules.GameMaxTraits) : null, false);
            float viewH = h - DupeSection.HeadH - 8f;
            chosenScroll.Resize(6f, 4f, w - 10f, viewH);
            int n = traits ? s.State.Traits.Count : s.State.Interests.Count;
            float rowH = 32f;
            bool bar = n * rowH > viewH + 0.5f;
            float rowW = w - 10f - (bar ? DupeScroll.BarWidth + 4f : 0f);
            chosenRows.Begin();
            for (int i = 0; i < n; i++)
            {
                DupeChosenRow row = chosenRows.Next();
                if (traits)
                {
                    row.BindTrait(s.State.Traits[i], 0f, i * rowH, rowW, rowH);
                }
                else
                {
                    row.BindInterest(s.State.Interests[i], 0f, i * rowH, rowW, rowH);
                }
            }
            chosenRows.End();
            chosenScroll.ContentHeight = n * rowH;
        }

        // ------------------------------------------------------------------------------------------------ actions on the body

        /// <summary>After an action the session raises Changed (a redraw); a refused or empty action leaves the window as it was.</summary>
        private bool Act(bool changed)
        {
            if (!changed)
            {
                Refresh();
            }
            return changed;
        }

        public bool Step(int attribute, int delta)
        {
            EndAllEdits();
            return Session.Step(attribute, delta);
        }

        public bool TypeLevel(int attribute, int value) => Act(Session.SetLevel(attribute, value));

        public bool RemoveInterest(DupeInterestInfo interest) => interest != null && Act(Session.RemoveInterest(interest));

        public bool RemoveTrait(DupeTraitInfo trait) => trait != null && Act(Session.RemoveTrait(trait));

        public bool Rename(string name) => Act(Session.Rename(name));

        /// <summary>Ends every in-place edit (keeping nothing typed): another control was used.</summary>
        public void EndAllEdits()
        {
            EndEdits();
        }

        private bool EndCardEdits(bool keep)
        {
            if (CardView != null && CardView.NameField.Active)
            {
                CardView.NameField.Finish(keep);
                return true;
            }
            return false;
        }

        private readonly int[] shownLevels = InitLevels();
        private object shownSource;
        private int shownLeft = int.MinValue;

        private static int[] InitLevels()
        {
            var a = new int[DupeCatalog.AttributeCount];
            for (int i = 0; i < a.Length; i++)
            {
                a[i] = -1;
            }
            return a;
        }

        /// <summary>
        /// For the flash of changed values: true when the level shown for <paramref name="attribute"/> differs from the one
        /// shown before, on the same Duplicant (a whole reroll or the first draw never flashes).
        /// </summary>
        internal bool LevelChanged(int attribute, int level)
        {
            SyncShownSource();
            bool changed = shownLevels[attribute] >= 0 && shownLevels[attribute] != level;
            shownLevels[attribute] = level;
            return changed;
        }

        /// <summary>The same for the toolbar's "n left".</summary>
        internal bool LeftChanged(int left)
        {
            SyncShownSource();
            bool changed = shownLeft != int.MinValue && shownLeft != left;
            shownLeft = left;
            return changed;
        }

        private void SyncShownSource()
        {
            object source = Session.State.Source;
            if (!ReferenceEquals(source, shownSource))
            {
                shownSource = source;
                shownLeft = int.MinValue;
                for (int i = 0; i < shownLevels.Length; i++)
                {
                    shownLevels[i] = -1;
                }
            }
        }

        private bool EndLevelEdits(bool keep)
        {
            bool any = false;
            for (int i = 0; interestRows != null && i < interestRows.Count; i++)
            {
                if (interestRows[i].Field.Active)
                {
                    interestRows[i].Field.Finish(keep);
                    any = true;
                }
            }
            return any;
        }
    }
}
