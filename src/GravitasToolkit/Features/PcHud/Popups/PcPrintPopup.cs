using System;
using System.Collections.Generic;
using Database;
using GravitasToolkit.Features.DupeGeneration;
using GravitasToolkit.Features.DupeGeneration.Ui;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The Printing Pod's choice: a card for each offer, whole without scrolling where the screen has the room, a click picks
    /// it and the button names it. "Reject all" asks in the same place. The game's cards stay under it and do the work; their
    /// moving pictures are lent to ours. The tools on a picture (edit, choose another package, reroll and what to reroll for)
    /// are there when the game's card has them.
    /// </summary>
    internal sealed class PcPrintPopup : PcPopup
    {
        private const float CardWidth = 330f, CardGap = 12f, Inset = 16f, MinCard = 420f, Tool = 34f;

        /// <summary>The size of the game's picture of an offer.</summary>
        private static readonly Vector2 PictureSize = new Vector2(292f, 172f);

        private static readonly Color ToolBack = new Color(0.04f, 0.055f, 0.1f, 0.82f), ToolOver = new Color(0.22f, 0.26f, 0.38f, 0.95f);

        /// <summary>One of the game's cards, its picture lent to ours.</summary>
        private sealed class Lent
        {
            public RectTransform Picture;
            public Transform Home;
            public int Place;
            public Sprite Shape;
            public Image.Type ShapeType;
        }

        private readonly List<Lent> lent = new List<Lent>();
        private readonly List<MonoBehaviour> offers = new List<MonoBehaviour>();

        /// <summary>The offer being renamed, and the one whose list of what to reroll for is open (kinds, else interests).</summary>
        private MonoBehaviour naming, choosing;
        private bool choosingKind;
        private DupeKeyGuard guard;

        private static ImmigrantScreen Pod => ImmigrantScreen.instance;

        public override KScreen Screen => Pod;

        private static bool Asking => Pod.rejectConfirmationScreen.activeSelf;

        protected override void Clear(Action<Component> clear)
        {
            Transform panel = Pod.proceedButton.transform;
            while (panel.parent != Pod.transform)
            {
                panel = panel.parent;
            }
            clear(panel);
            clear(Pod.rejectConfirmationScreen.transform);
        }

        protected override int State()
        {
            int state = Asking ? 1 : 0;
            if (Pod.containers == null)
            {
                return state;
            }
            foreach (ITelepadDeliverableContainer offer in Pod.containers)
            {
                if (offer is CharacterContainer who && who != null)
                {
                    // The game writes the card's lines again at each change.
                    state = state * 31 + (who.expectationLabels != null && who.expectationLabels.Count > 0 ? who.expectationLabels[0].GetInstanceID() : 0);
                    state = state * 31 + (who.stats != null && Pod.IsSelected(who.stats) ? 1 : 0) + (DupeCustomiser.CanEdit(who) ? 2 : 0) + (who.reshuffleButton.gameObject.activeSelf ? 4 : 0);
                }
                else if (offer is CarePackageContainer package && package != null)
                {
                    state = state * 31 + (package.carePackageInstanceData?.GetHashCode() ?? 0);
                    state = state * 31 + (package.info != null && Pod.IsSelected(package.carePackageInstanceData) ? 1 : 0) + (DupeCustomiser.CanChooseCarePackage(package) ? 2 : 0)
                        + (package.reshuffleButton.gameObject.activeSelf ? 4 : 0);
                }
            }
            return state;
        }

        protected override void Emptied()
        {
            guard?.EndSoon();
            guard = null;
            foreach (Lent one in lent)
            {
                if (one.Picture != null && one.Home != null)
                {
                    one.Picture.SetParent(one.Home, false);
                    one.Picture.SetSiblingIndex(one.Place);
                    one.Picture.localScale = Vector3.one;
                    if (one.Picture.TryGetComponent(out Image shape))
                    {
                        shape.sprite = one.Shape;
                        shape.type = one.ShapeType;
                    }
                }
            }
            lent.Clear();
        }

        protected override void Fill()
        {
            offers.Clear();
            foreach (ITelepadDeliverableContainer offer in Pod.containers)
            {
                if (offer is CharacterContainer who && who != null && who.stats != null || offer is CarePackageContainer package && package != null && package.info != null)
                {
                    offers.Add((MonoBehaviour)offer);
                }
            }
            offers.Sort((a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
            if (!offers.Contains(naming))
            {
                naming = null;
            }
            if (!offers.Contains(choosing))
            {
                choosing = null;
            }
            int n = Mathf.Max(offers.Count, 1);
            float cardW = Mathf.Min(CardWidth, (Room.x - 40f - 2f * Side + CardGap) / n - CardGap);
            float w = Mathf.Max(n * (cardW + CardGap) - CardGap + 2f * Side, 760f);
            Make(w, UiText.Plain(Pod.title.text), () => Pod.closeButton.SignalClick(KKeyCode.Mouse0), PcPopupsText.DecideLater);
            float x = (w - (n * (cardW + CardGap) - CardGap)) / 2f, top = HeadHeight, pictureH = Mathf.Round(PictureSize.y * cardW / PictureSize.x);
            var facts = new List<(RectTransform Card, RectTransform Body, float Height)>();
            float tallest = MinCard;
            foreach (MonoBehaviour offer in offers)
            {
                RectTransform card = DrawCard(offer, x, top, cardW, pictureH);
                RectTransform body = PcKit.Rect(card, "Facts", Inset, pictureH + 10f, cardW - 2f * Inset, 10f);
                float h = offer == choosing ? DrawChoices(body, (CharacterContainer)offer, cardW - 2f * Inset)
                    : offer is CharacterContainer who ? DrawDuplicant(body, who, cardW - 2f * Inset) : DrawPackage(body, (CarePackageContainer)offer, cardW - 2f * Inset);
                facts.Add((card, body, h));
                tallest = Mathf.Max(tallest, pictureH + 10f + h + 14f);
                x += cardW + CardGap;
            }
            tallest = Mathf.Min(tallest, Room.y - 24f - top - ButtonHeight - 38f);
            foreach ((RectTransform card, RectTransform body, float h) in facts)
            {
                card.sizeDelta = new Vector2(cardW, tallest);
                float room = tallest - pictureH - 10f - 8f;
                if (h > room)
                {
                    UiScroll scroll = UiScroll.Create(card, "Scroll", Inset, pictureH + 10f, cardW - Inset - 4f, room);
                    PcKit.ThemeScrollbar(scroll);
                    body.SetParent(scroll.Content, false);
                    UiKit.Place(body, 0f, 0f, cardW - 2f * Inset, h);
                    scroll.ContentHeight = h + 6f;
                }
            }
            DrawFoot(top + tallest + 18f, w);
            Size(top + tallest + 18f + ButtonHeight + 20f);
            Movable();
        }

        // ---- A card ----

        private static ITelepadDeliverable Of(MonoBehaviour offer) => offer is CharacterContainer who ? who.stats : (ITelepadDeliverable)((CarePackageContainer)offer).carePackageInstanceData;

        private RectTransform DrawCard(MonoBehaviour offer, float x, float y, float w, float pictureH)
        {
            bool picked = Pod.IsSelected(Of(offer));
            RectTransform card = PcKit.Rect(Window, "Offer", x, y, w, MinCard);
            PcButton button = PcWindow.Clickable(card, PcTheme.A(T.Ink, 0.045f), PcTheme.A(T.Ink, 0.09f), T.RadiusS, () => Pick(offer));
            if (picked)
            {
                button.RestColour = button.HoverColour = T.Chosen;
            }
            button.Refresh();
            Lend(offer, card, w);
            UiKit.Image(UiKit.Fill(card, "Ring"), picked ? T.ChosenRing : PcTheme.A(T.Ink, 0.1f), PcShapes.Outline(T.RadiusS, 0f, picked ? 3f : 1f));
            DrawTools(offer, card, w);
            return card;
        }

        /// <summary>The game's picture of the offer, moving, in our card.</summary>
        private void Lend(MonoBehaviour offer, RectTransform card, float w)
        {
            Transform picture = offer is CharacterContainer who ? who.contentBody.transform : ((CarePackageContainer)offer).contentBody.transform;
            while (picture != null && !picture.TryGetComponent(out Mask _) && picture != offer.transform)
            {
                picture = picture.parent;
            }
            if (picture == null || picture == offer.transform)
            {
                return;
            }
            RectTransform rt = (RectTransform)picture;
            Lent one = new Lent { Picture = rt, Home = rt.parent, Place = rt.GetSiblingIndex() };
            if (rt.TryGetComponent(out Image shape))
            {
                one.Shape = shape.sprite;
                one.ShapeType = shape.type;
                shape.sprite = PcShapes.Fill(T.RadiusS, 0f);
                shape.type = Image.Type.Sliced;
            }
            lent.Add(one);
            rt.SetParent(card, false);
            UiKit.Place(rt, 0f, 0f, PictureSize.x, PictureSize.y);
            rt.localScale = Vector3.one * (w / PictureSize.x);
        }

        /// <summary>As a click on the game's card.</summary>
        private void Pick(MonoBehaviour offer)
        {
            choosing = null;
            bool picked = Pod.IsSelected(Of(offer));
            if (!picked && Pod.selectedDeliverables.Count >= Pod.selectableCount)
            {
                Pod.RemoveLast();
            }
            if (offer is CharacterContainer who)
            {
                if (picked)
                {
                    who.DeselectDeliverable();
                }
                else
                {
                    who.SelectDeliverable();
                }
            }
            else if (offer is CarePackageContainer package)
            {
                if (picked)
                {
                    package.DeselectDeliverable();
                }
                else
                {
                    package.SelectDeliverable();
                }
            }
            if (Asking)
            {
                Pod.OnRejectionCancelled();
            }
            Draw();
        }

        // ---- Its tools ----

        private void DrawTools(MonoBehaviour offer, RectTransform card, float w)
        {
            float right = w - 8f;
            if (offer is CharacterContainer who)
            {
                // The game's own button for the outfit stands in the picture's corner.
                right -= 40f * w / PictureSize.x;
                if (who.reshuffleButton.gameObject.activeSelf)
                {
                    Reroll(card, ref right, who.reshuffleButton);
                }
                if (DupeCustomiser.CanEdit(who))
                {
                    AddTool(card, ref right, DupeArt.Gear, PcPopupsText.EditDuplicant, () => DupeEditor.Open(who));
                }
                float left = 8f;
                if (who.archetypeDropDown.gameObject.activeSelf)
                {
                    string interest = who.guaranteedAptitudeID != null ? Db.Get().SkillGroups.TryGet(who.guaranteedAptitudeID)?.Name : null;
                    string named = interest ?? STRINGS.UI.CHARACTERCONTAINER_NOARCHETYPESELECTED.text;
                    AddFilter(card, ref left, who, false, interest != null ? who.selectedArchetypeIcon.sprite : PcGlyphs.Chevron, string.Format(PcPopupsText.RerollInterest, named));
                }
                if (who.modelDropDown.transform.parent.gameObject.activeSelf)
                {
                    AddFilter(card, ref left, who, true, who.selectedModelIcon.sprite, string.Format(PcPopupsText.RerollKind, KindName(who)));
                }
            }
            else if (offer is CarePackageContainer package)
            {
                if (package.reshuffleButton.gameObject.activeSelf)
                {
                    Reroll(card, ref right, package.reshuffleButton);
                }
                if (DupeCustomiser.CanChooseCarePackage(package))
                {
                    AddTool(card, ref right, PcGlyphs.Chevron, PcPopupsText.OtherPackage, () => DupeCarePackageWindow.Open(package));
                }
            }
        }

        private static string KindName(CharacterContainer who) => who.permittedModels.Count != 1 ? STRINGS.UI.CHARACTERCONTAINER_ALL_MODELS.text
            : who.permittedModels[0] == GameTags.Minions.Models.Bionic ? STRINGS.DUPLICANTS.MODEL.BIONIC.NAME.text : STRINGS.DUPLICANTS.MODEL.STANDARD.NAME.text;

        private void Reroll(RectTransform card, ref float right, KButton game)
        {
            AddTool(card, ref right, UiGlyphs.Roll, PcPopupsText.Reroll, () =>
            {
                choosing = null;
                game.SignalClick(KKeyCode.Mouse0);
                Draw();
            });
        }

        private static void AddTool(RectTransform card, ref float right, Sprite icon, string tip, System.Action click)
        {
            right -= Tool;
            DrawTool(card, right, icon, tip, click);
            right -= 6f;
        }

        private void AddFilter(RectTransform card, ref float left, CharacterContainer who, bool kind, Sprite icon, string tip)
        {
            DrawTool(card, left, icon, tip, () =>
            {
                bool open = choosing == who && choosingKind == kind;
                choosing = open ? null : who;
                choosingKind = kind;
                naming = null;
                Draw();
            });
            left += Tool + 6f;
        }

        /// <summary>On the picture, whatever the theme: dark with a light sign.</summary>
        private static void DrawTool(RectTransform card, float x, Sprite icon, string tip, System.Action click)
        {
            RectTransform rt = PcKit.Rect(card, "Tool", x, 8f, Tool, Tool);
            PcWindow.Clickable(rt, ToolBack, ToolOver, T.RadiusS, click).Refresh();
            // A shade off white, which the theme would turn dark.
            PcKit.Icon(rt, "Icon", icon, 7f, 7f, Tool - 14f, Tool - 14f, new Color(0.99f, 0.99f, 0.99f));
            PcKit.Tip(rt.gameObject, tip);
        }

        /// <summary>What the card rolls for, in place of its facts: a pick rolls at once, as in the game.</summary>
        private float DrawChoices(RectTransform body, CharacterContainer who, float w)
        {
            float y = 4f;
            Choice(body, ref y, w, choosingKind ? who.permittedModels.Count != 1 : who.guaranteedAptitudeID == null,
                choosingKind ? STRINGS.UI.CHARACTERCONTAINER_ALL_MODELS.text : STRINGS.UI.CHARACTERCONTAINER_NOARCHETYPESELECTED.text, null, () => Rolled(who, null));
            DropDown list = choosingKind ? who.modelDropDown : who.archetypeDropDown;
            var entries = new List<IListableOption>(list.Entries);
            entries.Sort((a, b) => string.Compare(a.GetProperName(), b.GetProperName(), StringComparison.CurrentCulture));
            foreach (IListableOption entry in entries)
            {
                Sprite icon = entry is SkillGroup group ? Assets.GetSprite(group.archetypeIcon) : (entry as CharacterContainer.MinionModelOption)?.sprite;
                bool on = entry is SkillGroup skill ? skill.Id == who.guaranteedAptitudeID
                    : entry is CharacterContainer.MinionModelOption model && who.permittedModels.Count == 1 && model.permittedModels[0] == who.permittedModels[0];
                Choice(body, ref y, w, on, entry.GetProperName(), icon, () => Rolled(who, entry));
            }
            return y;
        }

        private void Rolled(CharacterContainer who, IListableOption entry)
        {
            choosing = null;
            if (choosingKind)
            {
                who.OnModelEntryClick(entry, null);
            }
            else
            {
                who.OnArchetypeEntryClick(entry, null);
            }
            Draw();
        }

        private static void Choice(RectTransform body, ref float y, float w, bool on, string name, Sprite icon, System.Action click)
        {
            const float Row = 34f;
            RectTransform row = PcKit.Rect(body, "Choice", -8f, y, w + 16f, Row);
            PcWindow.Clickable(row, on ? T.Chosen : Color.clear, on ? T.Chosen : T.Over, T.RadiusS, click).Refresh();
            PcKit.Icon(row, "Icon", icon, 8f, 5f, 24f, 24f);
            PcKit.SetLines(PcKit.Label(row, "Name", string.Empty, 42f, 0f, w - 34f, Row, 16.5f, T.T0, true), UiText.Plain(name));
            y += Row;
        }

        // ---- What it is ----

        private float DrawDuplicant(RectTransform body, CharacterContainer who, float w)
        {
            float y = DrawName(body, who, w) + 12f;
            if (who.aptitudeContainer.activeSelf)
            {
                y = Heading(body, STRINGS.UI.CHARACTERCONTAINER_APTITUDES_TITLE, STRINGS.UI.CHARACTERCONTAINER_APTITUDES_TITLE_TOOLTIP, y, w);
                foreach (GameObject entry in who.aptitudeEntries)
                {
                    LocText[] texts = entry.GetComponentsInChildren<LocText>();
                    if (texts.Length > 0)
                    {
                        y = Pair(body, texts[0].text, TipOf(texts[0]), texts.Length > 1 ? texts[1].text : string.Empty, texts.Length > 1 ? TipOf(texts[1]) : null, y, w);
                    }
                }
                y += 13f;
            }
            if (who.traitEntries.Count > 0)
            {
                y = Heading(body, who.traitHeaderLabel.text, null, y, w);
                y = DrawTraits(body, who, true, y, w);
                y = DrawTraits(body, who, false, y, w) + 10f;
            }
            Klei.AI.Trait stress = who.stats.stressTrait, joy = who.stats.joyTrait;
            if (stress != null || joy != null)
            {
                y = Heading(body, PcPopupsText.Reactions, null, y, w);
                if (stress != null)
                {
                    y = Pair(body, PcPopupsText.Stressed, stress.GetTooltip(), stress.GetName(), stress.GetTooltip(), y, w);
                }
                if (joy != null)
                {
                    y = Pair(body, PcPopupsText.Overjoyed, joy.GetTooltip(), joy.GetName(), joy.GetTooltip(), y, w);
                }
            }
            return y;
        }

        /// <summary>The name, which a click changes; what the game says of the Duplicant is its tooltip.</summary>
        private float DrawName(RectTransform body, CharacterContainer who, float w)
        {
            string name = UiText.Plain(who.stats.Name);
            if (naming == who)
            {
                RectTransform box = PcKit.Rect(body, "Rename", -8f, 0f, w + 16f, 36f);
                UiKit.Image(box, T.FieldBack(0.4f), PcShapes.Fill(8f, 0f), true);
                UiKit.Image(UiKit.Fill(box, "Edge"), T.Focus, PcShapes.Outline(8f, 0f, 1.5f));
                TMP_InputField field = PcPage.Field(box, name, string.Empty, 40, 8f, w, 36f, TextAlignmentOptions.Left);
                field.onEndEdit.Listen(typed =>
                {
                    if (naming == who)
                    {
                        naming = null;
                        Rename(who, field.wasCanceled ? name : typed.Trim());
                    }
                });
                // The game's card would close the screen on Esc.
                guard = DupeKeyGuard.Start(who, () => field.DeactivateInputField());
                UiKit.Focus(field, true);
                return 36f;
            }
            RectTransform hit = PcKit.Rect(body, "Name", -8f, 0f, w + 16f, 36f);
            PcWindow.Clickable(hit, Color.clear, T.Over, T.RadiusS, () =>
            {
                naming = who;
                choosing = null;
                Draw();
            }).Refresh();
            LocText label = PcKit.Label(hit, "Text", string.Empty, 8f, 0f, w, 36f, 27f, T.T0, false, true);
            PcKit.SetFitted(label, name, w, 27f, 21f, 40f);
            string about = who.stats.personality.description;
            PcKit.Tip(hit.gameObject, string.IsNullOrEmpty(about) ? PcPopupsText.ClickToRename.text : about + "\n\n" + PcPopupsText.ClickToRename);
            return 36f;
        }

        private void Rename(CharacterContainer who, string name)
        {
            guard?.EndSoon();
            guard = null;
            if (name.Length > 0 && name != who.stats.Name && !DupeCustomiser.Rename(who, name))
            {
                who.characterNameTitle.SetTitle(name);
                who.OnNameChanged(name);
            }
            // The field is still ending its edit.
            redraw = true;
        }

        private float DrawTraits(RectTransform body, CharacterContainer who, bool good, float y, float w)
        {
            // The game lists what a trait does before its name.
            var does = new List<LocText>();
            foreach (GameObject entry in who.traitEntries)
            {
                if (!entry.TryGetComponent(out LocText name))
                {
                    does.Add(entry.GetComponentInChildren<LocText>(true));
                    continue;
                }
                if (name.transform.parent == who.goodTrait.transform.parent == good)
                {
                    PcKit.Icon(body, "Sign", PcGlyphs.Dot, 1f, y + 8f, 9f, 9f, good ? T.Good : T.Bad);
                    y += Line(body, name, 18f, y, w - 18f, 16.5f, T.T0, true);
                    foreach (LocText line in does)
                    {
                        y += Line(body, line, 18f, y, w - 18f, 14.5f, T.T2, false);
                    }
                    y += 6f;
                }
                does.Clear();
            }
            return y;
        }

        private static float Line(RectTransform body, LocText from, float x, float y, float w, float size, Color colour, bool bold)
        {
            float h = Wrapped(body, "Line", UiText.Plain(from.text), x, y, w, size, colour, out LocText label, bold);
            Explain(label, TipOf(from));
            return h + 1f;
        }

        private static void Explain(LocText label, string tip)
        {
            if (!string.IsNullOrEmpty(tip))
            {
                label.raycastTarget = true;
                PcKit.Tip(label.gameObject, tip);
            }
        }

        private static float Heading(RectTransform body, string text, string tip, float y, float w)
        {
            Explain(PcKit.Caption(body, UiText.Plain(text), 0f, y, w, false), tip);
            return y + 22f;
        }

        private static float Pair(RectTransform body, string name, string nameTip, string value, string valueTip, float y, float w)
        {
            const float Row = 28f;
            value = UiText.Plain(value);
            float valueW = Mathf.Min(UiText.Width(value, UiText.Body(16, T.T1, true)) + 6f, w * 0.6f);
            LocText left = PcKit.Label(body, "Name", string.Empty, 0f, y, w - valueW - 8f, Row, 16.5f, T.T0, true);
            PcKit.SetFitted(left, UiText.Plain(name), w - valueW - 8f, 16.5f, 13f, Row + 6f);
            Explain(left, nameTip);
            if (value.Length > 0)
            {
                LocText right = PcKit.Label(body, "Value", string.Empty, w - valueW, y, valueW, Row, 16f, T.T1, true, false, TextAlignmentOptions.Right);
                PcKit.SetFitted(right, value, valueW, 16f, 13f, Row + 6f);
                Explain(right, valueTip);
            }
            return y + Row;
        }

        private static float DrawPackage(RectTransform body, CarePackageContainer package, float w)
        {
            CarePackageInfo info = package.info;
            LocText name = PcKit.Label(body, "Name", string.Empty, 0f, 0f, w, 36f, 27f, T.T0, false, true);
            PcKit.SetFitted(name, UiText.Plain(package.GetSpawnableName()), w, 27f, 21f, 50f);
            WorldInventory stock = ClusterManager.Instance.activeWorld.worldInventory;
            EdiblesManager.FoodInfo food = EdiblesManager.GetFoodInfo(info.id);
            bool eaten = food != null && food.CaloriesPerUnit > 0f, weighed = ElementLoader.GetElement(info.id.ToTag()) != null;
            // As the game counts them, on the asteroid shown.
            float have = eaten && !weighed ? WorldResourceAmountTracker<RationTracker>.Get().CountAmountForItemWithID(info.id, stock) : stock.GetAmount(info.id.ToTag(), false);
            string amount = weighed ? GameUtil.GetFormattedMass(info.quantity) : eaten ? GameUtil.GetFormattedCaloriesForItem(info.id, info.quantity) : info.quantity.ToString();
            string owned = have <= 0f ? PcPopupsText.YouHaveNone.text
                : string.Format(PcPopupsText.YouHave, weighed ? GameUtil.GetFormattedMass(have) : eaten ? GameUtil.GetFormattedCalories(have) : have.ToString());
            const float Row = 28f;
            float amountW = UiText.Width(amount, UiText.Body(17, T.T1, true)) + 4f;
            PcKit.Label(body, "Amount", amount, 0f, 38f, amountW, Row, 17f, T.T1, true);
            LocText has = PcKit.Label(body, "Owned", string.Empty, amountW, 38f, w - amountW, Row, 17f, have <= 0f ? T.Att : T.T2, have <= 0f);
            PcKit.SetFitted(has, "· " + owned, w - amountW, 17f, 13f, Row + 8f);
            float y = 38f + Row + 8f;
            string effects = UiText.Plain(package.GetSpawnableEffects()).Trim();
            if (effects.Length > 0)
            {
                y += Wrapped(body, "Effects", effects, 0f, y, w, 15.5f, T.T1, out _) + 10f;
            }
            y += Wrapped(body, "About", UiText.Plain(package.GetSpawnableDescription()).Trim(), 0f, y, w, 15.5f, T.T2, out _);
            return y;
        }

        // ---- Below the cards ----

        private void DrawFoot(float y, float w)
        {
            string reject = Calm(STRINGS.UI.IMMIGRANTSCREEN.REJECTALL);
            float rejectW = TextWidth(reject) + 44f, right = w - Side;
            if (Asking)
            {
                float keepW = TextWidth(PcPopupsText.KeepThem) + 44f;
                Press(Window, reject, right - rejectW, y, rejectW, Look.Loses, Pod.OnRejectionConfirmed);
                Press(Window, PcPopupsText.KeepThem, right - rejectW - 9f - keepW, y, keepW, Look.Plain, () =>
                {
                    Pod.OnRejectionCancelled();
                    Draw();
                });
                float room = right - rejectW - keepW - 9f - 20f - Side;
                PcKit.SetFitted(PcKit.Label(Window, "Question", string.Empty, Side, y - 2f, room, 24f, 17f, T.T0, true),
                    UiText.Plain(STRINGS.UI.IMMIGRANTSCREEN.CONFIRMATIONTITLE), room, 17f, 14f, 24f);
                PcKit.SetFitted(PcKit.Label(Window, "Means", string.Empty, Side, y + 23f, room, 24f, 16f, T.T1),
                    PrintRefund.Sooner() ?? UiText.Plain(STRINGS.UI.IMMIGRANTSCREEN.CONFIRMATIONBODY), room, 16f, 13f, 34f);
                return;
            }
            Press(Window, reject, Side, y, rejectW, Look.Plain, () =>
            {
                Pod.OnRejectAll();
                Draw();
            });
            MonoBehaviour picked = offers.Find(offer => Pod.IsSelected(Of(offer)));
            string print = picked == null ? PcPopupsText.PickOne.text
                : string.Format(PcPopupsText.PrintIt, UiText.Plain(picked is CharacterContainer who ? who.stats.Name : ((CarePackageContainer)picked).GetSpawnableName()));
            float printW = Mathf.Clamp(TextWidth(print) + 60f, 230f, w - 2f * Side - rejectW - 20f);
            Press(Window, print, right - printW, y, printW, picked != null ? Look.Main : Look.Waits, () => Pod.proceedButton.SignalClick(KKeyCode.Mouse0));
        }
    }
}
