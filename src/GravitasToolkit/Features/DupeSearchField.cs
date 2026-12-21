using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// One <see cref="DuplicantListSearch"/> field: a copy of the storage filter's search row (input field and clear
    /// button) on a side screen. Typing calls the screen's filter; focus makes the details screen "editing" so it takes every
    /// key, as the game's own search fields do.
    /// </summary>
    internal sealed class DupeSearchField : MonoBehaviour
    {
        /// <summary>Space kept right of the input for the clear button (game layout: button 24 px, 5 px from the edge).</summary>
        private const float ClearButtonSpace = 33f;

        private const float LeftMargin = 4f;

        private KInputTextField input;
        private System.Action apply;
        private bool editing;
        private GameObject target;
        private bool closed;

        /// <summary>Sections' open state before a search opened them, put back when the search is cleared.</summary>
        private readonly Dictionary<GameObject, bool> openBefore = new Dictionary<GameObject, bool>();
        private bool sectionsOpened;

        public KScreen Screen { get; private set; }

        /// <summary>The text to match, trimmed; empty while the option is off.</summary>
        public string Filter { get; private set; } = string.Empty;

        public void Init(KScreen screen, System.Action applyFilter)
        {
            Screen = screen;
            apply = applyFilter;
            input = GetComponentInChildren<KInputTextField>(true);
            RectTransform box = input.rectTransform();
            box.anchorMin = new Vector2(0f, 0.5f);
            box.anchorMax = new Vector2(1f, 0.5f);
            box.offsetMin = new Vector2(LeftMargin, box.offsetMin.y);
            box.offsetMax = new Vector2(-ClearButtonSpace, box.offsetMax.y);
            input.text = string.Empty;
            if (input.placeholder is TMP_Text hint)
            {
                hint.text = STRINGS.UI.UISIDESCREENS.TREEFILTERABLESIDESCREEN.SEARCH_PLACEHOLDER;
            }
            input.onFocus += OnFocus;
            input.onEndEdit.AddListener(_ => SetEditing(false));
            input.onValueChanged.AddListener(OnValueChanged);
            KButton clear = GetComponentInChildren<KButton>(true);
            if (clear != null)
            {
                clear.onClick += Clear;
            }
        }

        /// <summary>Empties the field (and so shows every row again).</summary>
        public void Clear()
        {
            if (input != null && input.text.Length > 0)
            {
                input.text = string.Empty;
            }
            else
            {
                Filter = string.Empty;
            }
        }

        /// <summary>
        /// The screen shows <paramref name="newTarget"/>: the search starts empty, unless this only refreshes the target
        /// already shown (AssignableSideScreen sets its own target again when Duplicants change).
        /// </summary>
        public void OpenedFor(GameObject newTarget)
        {
            if (closed || target != newTarget)
            {
                Clear();
            }
            closed = false;
            target = newTarget;
        }

        private void OnFocus()
        {
            SetEditing(true);
            UISounds.PlaySound(UISounds.Sound.Find);
        }

        /// <summary>
        /// The details screen, which holds every side screen, takes every key while editing (as for a rename); the side
        /// screens themselves are not on the screen manager's stack, so their own editing state would not.
        /// </summary>
        private void SetEditing(bool value)
        {
            if (editing == value)
            {
                return;
            }
            editing = value;
            DetailsScreen details = DetailsScreen.Instance;
            if (details != null)
            {
                details.SetIsEditing(value);
            }
        }

        private void OnDisable()
        {
            // A screen closed while the field had focus would otherwise keep taking every key.
            SetEditing(false);
            closed = true;
        }

        private void OnValueChanged(string text)
        {
            try
            {
                Filter = DuplicantListSearch.On && text != null ? text.Trim() : string.Empty;
                apply?.Invoke();
            }
            catch (Exception e)
            {
                Log.WarnOnce("DuplicantListSearch.Filter", e);
            }
        }

        /// <summary>
        /// Door permission sections: while searching, a section with a matching row is opened and one without is closed;
        /// when the search is cleared, each goes back to how the player left it.
        /// </summary>
        public void ShowSections(GameObject[] headers, HashSet<GameObject> rows)
        {
            bool searching = Filter.Length > 0;
            if (!searching && !sectionsOpened)
            {
                return;
            }
            if (searching && !sectionsOpened)
            {
                openBefore.Clear();
            }
            foreach (GameObject header in headers)
            {
                if (header == null)
                {
                    continue;
                }
                HierarchyReferences refs = header.GetComponent<HierarchyReferences>();
                GameObject content = refs.GetReference<RectTransform>("Content").gameObject;
                MultiToggle collapse = refs.GetReference<MultiToggle>("CollapseToggle");
                bool open;
                if (searching)
                {
                    if (!sectionsOpened)
                    {
                        openBefore[content] = content.activeSelf;
                    }
                    open = AnyShownRow(content.transform, rows);
                }
                else
                {
                    open = !openBefore.TryGetValue(content, out bool before) || before;
                }
                content.SetActive(open);
                collapse.ChangeState(open ? 1 : 0);
            }
            sectionsOpened = searching;
        }

        /// <summary>A row of <paramref name="rows"/> (the screen's Duplicant and robot rows) shown in the section; its
        /// "None available" line, made like a row, does not count.</summary>
        private static bool AnyShownRow(Transform content, HashSet<GameObject> rows)
        {
            for (int i = 0; i < content.childCount; i++)
            {
                GameObject child = content.GetChild(i).gameObject;
                if (child.activeSelf && rows.Contains(child))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
