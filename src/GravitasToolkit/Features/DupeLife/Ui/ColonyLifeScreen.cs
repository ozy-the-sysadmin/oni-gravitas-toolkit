using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.DupeLife.Life;
using GravitasToolkit.Features.DupeLife.Social;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.DupeLife.Ui
{
    /// <summary>
    /// The "Colony life" screen of the top-right menu: Overview (figures, tracks followed, the next 14 cycles, keep an
    /// eye on, standing orders, the latest chronicle), Chronicle (every logged tie change, print day and grief, by cycle)
    /// and Relationships (every tie). Built once per colony; while open it is refreshed once a second. Parts whose
    /// option is off are left out. Nothing here notifies: the player opens it.
    /// </summary>
    internal sealed partial class ColonyLifeScreen : KScreen
    {
        private const float MaxWidth = 1060f;
        private const float RefreshSeconds = 1f;
        private const float PortraitNative = 40f;
        private const float TopMargin = 60f;
        private const float BottomMargin = 90f;

        public static ColonyLifeScreen Instance { get; private set; }

        internal enum Page
        {
            Overview,
            Chronicle,
            Relationships,
        }

        internal Page page = Page.Overview;
        private RectTransform window;
        private readonly LocText[] tabLabels = new LocText[3];
        private readonly Image[] tabBoxes = new Image[3];
        private GameObject overview;
        private GameObject chronicle;
        private GameObject relationships;
        private KScrollRect scroll;
        private RectTransform titleBar;
        private RectTransform contentRect;
        private float nextRefresh;

        /// <summary>Makes the screen (inactive) under <paramref name="parent"/>; the menu shows and hides it.</summary>
        public static ColonyLifeScreen Create(Transform parent)
        {
            RectTransform rt = UiBits.Rect(parent, "DupeLifeColonyLife");
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rt.gameObject.SetActive(false);
            ColonyLifeScreen screen = rt.gameObject.AddComponent<ColonyLifeScreen>();
            screen.ConsumeMouseScroll = true;
            Instance = screen;
            return screen;
        }

        public override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Instance = this;
            try
            {
                Build();
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("ColonyLifeScreen.Build", e);
            }
        }

        protected override void OnCleanUp()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            base.OnCleanUp();
        }

        public override void OnShow(bool show)
        {
            base.OnShow(show);
            if (show)
            {
                Refresh();
            }
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextRefresh)
            {
                Refresh();
            }
        }

        private void Build()
        {
            VerticalLayoutGroup win = UiBits.Column(transform, "Window", 0f);
            window = win.rectTransform();
            window.anchorMin = window.anchorMax = new Vector2(0.5f, 1f);
            window.pivot = new Vector2(0.5f, 1f);
            window.anchoredPosition = new Vector2(0f, -TopMargin);
            window.sizeDelta = new Vector2(MaxWidth, 400f);
            win.childControlHeight = true;
            win.childForceExpandHeight = false;
            win.gameObject.AddComponent<CanvasRenderer>();
            win.gameObject.AddComponent<Image>().color = UiBits.DarkBack;
            Outline line = win.gameObject.AddComponent<Outline>();
            line.effectColor = UiBits.Hex(0x1a1c23);

            HorizontalLayoutGroup title = UiBits.Row(win.transform, "Title", 12f);
            titleBar = title.rectTransform();
            UiBits.Pad(title, 12, 12, 8, 8);
            title.gameObject.AddComponent<CanvasRenderer>();
            title.gameObject.AddComponent<Image>().color = UiBits.DarkHead;
            LocText name = UiBits.Label(title.transform, "Name", 1.2f, UiBits.DarkText, bold: true, head: true);
            UiBits.SetText(name, LifeText.ColonyTitle);
            HorizontalLayoutGroup tabs = UiBits.Row(title.transform, "Tabs", 2f);
            string[] names = { LifeText.ColonyOverview, LifeText.ColonyChronicle, LifeText.ColonyRelationships };
            for (int i = 0; i < names.Length; i++)
            {
                Page p = (Page)i;
                tabLabels[i] = UiBits.TextButton(tabs.transform, names[i], UiBits.DarkTab, UiBits.Hex(0xd3c7d8), 0.9f, () => ShowPage(p), out tabBoxes[i]);
                tabBoxes[i].GetComponent<LayoutGroup>().padding = new RectOffset(12, 12, 3, 4);
            }
            Image space = UiBits.Box(title.transform, "Space", Color.clear);
            UiBits.Size(space, flexWidth: 1f);
            LocText close = UiBits.TextButton(title.transform, "Close", Color.clear, UiBits.DarkDim, 1.1f, Close, out Image _);
            UiBits.SetText(close, "×");

            RectTransform view = UiBits.Rect(win.transform, "Scroll");
            UiBits.Size(view, flexWidth: 1f, flexHeight: 1f);
            view.gameObject.AddComponent<RectMask2D>();
            view.gameObject.AddComponent<CanvasRenderer>();
            view.gameObject.AddComponent<Image>().color = Color.clear;
            VerticalLayoutGroup content = UiBits.Column(view, "Content", 0f);
            RectTransform crt = content.rectTransform();
            contentRect = crt;
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.offsetMin = Vector2.zero;
            crt.offsetMax = Vector2.zero;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            view.gameObject.SetActive(false);
            scroll = view.gameObject.AddComponent<KScrollRect>();
            scroll.content = crt;
            scroll.viewport = view;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            view.gameObject.SetActive(true);

            overview = BuildOverview(content.transform);
            chronicle = BuildChronicle(content.transform);
            relationships = BuildRelationships(content.transform);
            ShowPage(Page.Overview);
            WindowMove.On(titleBar.gameObject, window, "ColonyLife");
        }

        internal void ShowPage(Page p)
        {
            page = p;
            for (int i = 0; i < tabBoxes.Length; i++)
            {
                bool on = (int)p == i;
                tabBoxes[i].color = on ? UiBits.DarkTabOn : UiBits.DarkTab;
                tabLabels[i].color = on ? Color.white : UiBits.Hex(0xd3c7d8);
            }
            overview.SetActive(p == Page.Overview);
            chronicle.SetActive(p == Page.Chronicle);
            relationships.SetActive(p == Page.Relationships);
            if (scroll != null)
            {
                scroll.verticalNormalizedPosition = 1f;
            }
            Refresh();
        }

        private static void Close()
        {
            if (ManagementMenu.Instance != null)
            {
                ManagementMenu.Instance.CloseAll();
            }
        }

        internal void Refresh()
        {
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            // The PC interface draws a window of its own in its place.
            if (!gameObject.activeInHierarchy || window == null || PcHud.PcWindows.Replaces(this))
            {
                return;
            }
            try
            {
                switch (page)
                {
                    case Page.Overview: FillOverview(); break;
                    case Page.Chronicle: FillChronicle(); break;
                    case Page.Relationships: FillRelationships(); break;
                }
                Fit();
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("ColonyLifeScreen.Refresh", e);
            }
        }

        /// <summary>
        /// The window takes up to <see cref="MaxWidth"/> of the screen's width less a margin, and the height of its
        /// content up to the space between the top menu and the bottom toolbar (the rest scrolls).
        /// </summary>
        private void Fit()
        {
            Rect area = ((RectTransform)transform).rect;
            float width = Mathf.Min(MaxWidth, area.width - 32f);
            window.sizeDelta = new Vector2(width, window.sizeDelta.y);
            // Under the top row of the PC interface, which is taller than the game's.
            float top = PcHud.PcHud.Serves ? (PcHud.PcLayout.TopRowBottom + PcHud.PcLayout.Gap) * area.width / PcHud.PcLayout.Width : TopMargin;
            window.anchoredPosition = new Vector2(0f, -top);
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
            float want = LayoutUtility.GetPreferredHeight(titleBar) + LayoutUtility.GetPreferredHeight(contentRect);
            float height = Mathf.Min(want, area.height - top - BottomMargin);
            window.sizeDelta = new Vector2(width, Mathf.Max(120f, height));
        }

        // ---- Shared bits ----

        /// <summary>A Duplicant's portrait from the game's table widget, in a box of the given size.</summary>
        internal static CrewPortrait Portrait(Transform parent, MinionIdentity who, float width, float height)
        {
            RectTransform holder = UiBits.Rect(parent, "Portrait");
            UiBits.Size(holder, width, height);
            GameObject prefab = Assets.UIPrefabs.TableScreenWidgets.MinionPortrait;
            if (prefab == null)
            {
                return null;
            }
            GameObject go = Util.KInstantiateUI(prefab, holder.gameObject, true);
            // The widget draws its head at a fixed anim scale (CrewPortrait: 0.25), about 40 units across: smaller boxes
            // scale the widget down.
            RectTransform rt = go.rectTransform();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            float scale = Mathf.Min(1f, Mathf.Min(width, height) / PortraitNative);
            rt.localScale = new Vector3(scale, scale, 1f);
            foreach (Graphic g in go.GetComponentsInChildren<Graphic>(true))
            {
                g.raycastTarget = false;
            }
            PortraitClip.Attach(go, holder);
            CrewPortrait portrait = go.GetComponent<CrewPortrait>();
            if (portrait != null)
            {
                portrait.useLabels = false;
                portrait.targetImage.enabled = true;
                if (who != null)
                {
                    portrait.SetIdentityObject(who, false);
                    portrait.ForceRefresh();
                }
            }
            return portrait;
        }

        internal static LocText SectionHead(Transform parent, string name, string text)
        {
            LocText head = UiBits.Label(parent, name, 0.8f, UiBits.DarkHeadText, bold: true);
            UiBits.SetText(head, text);
            head.characterSpacing = 6f;
            return head;
        }

        /// <summary>Pooled rows under a parent, after its <c>first</c> children: made on demand, the rest hidden by <see cref="UiBits.HideFrom"/>.</summary>
        internal sealed class Pool<T>
        {
            private readonly Transform parent;
            private readonly System.Func<Transform, int, T> make;
            private readonly System.Func<T, GameObject> root;
            private readonly int first;
            public readonly List<T> Items = new List<T>();

            public Pool(Transform parent, System.Func<Transform, int, T> make, System.Func<T, GameObject> root, int first = 0)
            {
                this.parent = parent;
                this.make = make;
                this.root = root;
                this.first = first;
            }

            public T Get(int index)
            {
                while (Items.Count <= index)
                {
                    Items.Add(make(parent, Items.Count));
                }
                GameObject go = root(Items[index]);
                go.transform.SetSiblingIndex(first + index);
                if (!go.activeSelf)
                {
                    go.SetActive(true);
                }
                return Items[index];
            }

            public void HideFrom(int index)
            {
                for (int i = index; i < Items.Count; i++)
                {
                    GameObject go = root(Items[i]);
                    if (go.activeSelf)
                    {
                        go.SetActive(false);
                    }
                }
            }
        }
    }
}
