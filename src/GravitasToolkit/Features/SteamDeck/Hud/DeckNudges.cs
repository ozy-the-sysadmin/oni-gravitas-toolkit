using System.Collections.Generic;
using GravitasToolkit.Core;
using PeterHan.PLib.Options;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// One-time tips (the one-time tips option): the first time the player takes the long way to something a shortcut
    /// does, a line rises at the cursor for 2 s, as the game's pop-up texts do. Each shows once per profile; the ids
    /// already shown are kept in the player's settings, not in the save.
    /// </summary>
    internal static class DeckNudges
    {
        public const string HoldB = "holdB";
        public const string TapR4 = "tapR4";
        public const string XCentre = "xcentre";

        private const float ThreeBSeconds = 1.5f;
        private static readonly Queue<float> backPresses = new Queue<float>();

        /// <summary>A B press (not a hold's): three within 1.5 s suggest holding B.</summary>
        public static void BackPressed()
        {
            float now = Time.unscaledTime;
            backPresses.Enqueue(now);
            while (backPresses.Count > 0 && now - backPresses.Peek() > ThreeBSeconds)
            {
                backPresses.Dequeue();
            }
            if (backPresses.Count >= 3)
            {
                backPresses.Clear();
                Show(HoldB, DeckText.NUDGE_HOLD_B);
            }
        }

        /// <summary>Shows a tip at the cursor unless the option is off or it was shown before.</summary>
        public static void Show(string id, string text)
        {
            Options options = Options.Instance;
            if (!options.SteamDeckNudges || !DeckHud.Shown || Seen(options.SteamDeckNudgesSeen, id))
            {
                return;
            }
            options.SteamDeckNudgesSeen = string.IsNullOrEmpty(options.SteamDeckNudgesSeen) ? id : options.SteamDeckNudgesSeen + "," + id;
            try
            {
                POptions.WriteSettings(options);
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("SteamDeck.Nudges.Save", e);
            }
            RectTransform root = DeckHud.Root;
            Rect area = root.rect;
            Vector2 local = UiKit.Local(root, KInputManager.GetMousePos());
            float x = Mathf.Clamp(local.x - area.xMin - 90f, 8f, area.width - 180f);
            float y = Mathf.Max(area.yMax - local.y - 56f, 56f);
            RectTransform box = DeckLook.Box(root, "Nudge", x, y, 420f, 24f);
            // The game's pop-up look: white bold text over a soft dark shadow, no plate.
            DeckLook.Text(DeckLook.Box(box, "Shadow", 1f, 1f, 420f, 24f), text, false, 16, new Color(0f, 0f, 0f, 0.85f), true);
            DeckLook.Text(DeckLook.Box(box, "Line", 0f, 0f, 420f, 24f), text, false, 16, Color.white, true);
            box.gameObject.AddComponent<NudgeRise>();
        }

        private static bool Seen(string list, string id)
        {
            if (string.IsNullOrEmpty(list))
            {
                return false;
            }
            foreach (string each in list.Split(','))
            {
                if (each == id)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Fades in rising 8 px over the first 10 %, holds, fades out rising 14 px over the last 20 % of 2 s.</summary>
        private sealed class NudgeRise : MonoBehaviour
        {
            private const float Seconds = 2f;
            private float start;
            private Vector2 origin;
            private CanvasGroup group;

            private void Start()
            {
                start = Time.unscaledTime;
                origin = ((RectTransform)transform).anchoredPosition;
                group = gameObject.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                Apply(0f);
            }

            private void Update()
            {
                float t = (Time.unscaledTime - start) / Seconds;
                if (t >= 1f)
                {
                    Destroy(gameObject);
                    return;
                }
                Apply(t);
            }

            private void Apply(float t)
            {
                float alpha, rise;
                if (t < 0.1f)
                {
                    alpha = t / 0.1f;
                    rise = 8f * alpha;
                }
                else if (t < 0.8f)
                {
                    alpha = 1f;
                    rise = 8f;
                }
                else
                {
                    float k = (t - 0.8f) / 0.2f;
                    alpha = 1f - k;
                    rise = 8f + 14f * k;
                }
                group.alpha = alpha;
                ((RectTransform)transform).anchoredPosition = origin + new Vector2(0f, rise);
            }
        }
    }
}
