using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Holds the mod's <see cref="MeterEntry"/> entries at the end of the colony meter row, laid out as the row lays out
    /// its own. Where the game's management buttons leave no room at the end of the row (large interface scale on a small
    /// screen, where they already cover the calories), the group moves to the end of the row below (speed controls, red
    /// alert) and back when there is room again, checked twice a second. Removes itself once empty; lives in the colony's
    /// interface, so leaving the colony takes it away.
    /// </summary>
    internal sealed class MeterGroup : MonoBehaviour
    {
        private const string GroupName = "GravitasToolkitMeters";
        private const float CheckSeconds = 0.5f;
        private const float Margin = 8f;

        private static readonly Vector3[] corners = new Vector3[4];

        private RectTransform row;
        private RectTransform spareRow;
        private ContentSizeFitter fitter;
        private float nextCheck;

        public bool InSpareRow => spareRow != null && transform.parent == spareRow;

        /// <summary>The group of the meter row <paramref name="row"/>, made the first time.</summary>
        internal static MeterGroup For(RectTransform row)
        {
            RectTransform spare = TopLeftControlScreen.Instance != null ? TopLeftControlScreen.Instance.secondaryRow : null;
            Transform found = row.Find(GroupName);
            if (found == null && spare != null)
            {
                found = spare.Find(GroupName);
            }
            if (found != null)
            {
                return found.GetComponent<MeterGroup>();
            }
            GameObject go = new GameObject(GroupName, typeof(RectTransform));
            go.layer = row.gameObject.layer;
            go.transform.SetParent(row, false);
            HorizontalLayoutGroup layout = go.AddComponent<HorizontalLayoutGroup>();
            HorizontalLayoutGroup rowLayout = row.GetComponent<HorizontalLayoutGroup>();
            if (rowLayout != null)
            {
                layout.spacing = rowLayout.spacing;
                layout.childAlignment = rowLayout.childAlignment;
            }
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            MeterGroup group = go.AddComponent<MeterGroup>();
            group.row = row;
            group.spareRow = spare;
            group.fitter = go.AddComponent<ContentSizeFitter>();
            group.fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            group.fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            group.fitter.enabled = false;
            go.transform.SetAsLastSibling();
            return group;
        }

        /// <summary>Puts <paramref name="entry"/> in its place by <see cref="MeterEntry.Order"/>.</summary>
        internal void Add(MeterEntry entry)
        {
            int index = 0;
            foreach (Transform child in transform)
            {
                MeterEntry other = child.GetComponent<MeterEntry>();
                if (other != null && other.Order <= entry.Order)
                {
                    index = child.GetSiblingIndex() + 1;
                }
            }
            entry.transform.SetParent(transform, false);
            entry.transform.SetSiblingIndex(index);
            nextCheck = 0f;
        }

        private void Update()
        {
            if (transform.childCount == 0)
            {
                Destroy(gameObject);
                return;
            }
            if (Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + CheckSeconds;
            KeepClear();
        }

        /// <summary>Moves the group to the row below when the management buttons would cover it, and back when not.</summary>
        private void KeepClear()
        {
            if (spareRow == null || row == null)
            {
                return;
            }
            float scale = row.lossyScale.x;
            float right = RowRight() + ((RectTransform)transform).rect.width * scale + Margin * scale;
            bool fits = right <= ButtonsLeft();
            if (fits != InSpareRow)
            {
                return;
            }
            fitter.enabled = !fits;
            transform.SetParent(fits ? row : spareRow, false);
            transform.SetAsLastSibling();
        }

        /// <summary>The right edge of the meter row's shown entries other than the group, in screen pixels.</summary>
        private float RowRight()
        {
            row.GetWorldCorners(corners);
            float right = corners[0].x;
            for (int i = 0; i < row.childCount; i++)
            {
                Transform child = row.GetChild(i);
                if (child == transform || !child.gameObject.activeSelf)
                {
                    continue;
                }
                ((RectTransform)child).GetWorldCorners(corners);
                right = Mathf.Max(right, corners[2].x);
            }
            return right;
        }

        /// <summary>The left edge of the game's management buttons (Vitals ... Starmap) in screen pixels.</summary>
        private static float ButtonsLeft()
        {
            ManagementMenu menu = ManagementMenu.Instance;
            float left = float.MaxValue;
            if (menu == null || menu.toggles == null)
            {
                return left;
            }
            foreach (KToggle toggle in menu.toggles)
            {
                if (toggle == null || !toggle.gameObject.activeInHierarchy)
                {
                    continue;
                }
                ((RectTransform)toggle.transform).GetWorldCorners(corners);
                left = Mathf.Min(left, corners[0].x);
            }
            return left;
        }
    }
}
