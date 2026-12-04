using System.Collections;
using System.Text;
using GravitasToolkit.Features.SteamDeck;
using UnityEngine;

namespace OniTests
{
    /// <summary>Main menu on a Deck with a too-long column (two extra buttons, 150 %): it is shrunk until the last button shows. Start with -MainMenu -Width 1280 -Height 800 -NoMinimize.
    /// The game's column only: the mod's own Deck menu (SteamDeckMainMenu) is off for this test.</summary>
    public static class SteamDeckMenuTest
    {
        private static float Bottom(MainMenu menu, out int count)
        {
            Canvas root = menu.buttonParent.GetComponentInParent<Canvas>().rootCanvas;
            Camera cam = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            Vector3[] c = new Vector3[4];
            float bottom = float.MaxValue;
            count = 0;
            foreach (Transform child in menu.buttonParent.transform)
            {
                if (child.gameObject.activeSelf && child is RectTransform rt)
                {
                    count++;
                    rt.GetWorldCorners(c);
                    bottom = Mathf.Min(bottom, RectTransformUtility.WorldToScreenPoint(cam, c[0]).y);
                }
            }
            return bottom;
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("SteamDeckMenuTest", output);
            MainMenu menu = MainMenu.Instance;
            KCanvasScaler scaler = menu.buttonParent.GetComponentInParent<Canvas>().rootCanvas.GetComponent<KCanvasScaler>();
            TestLab.SetOpt("SteamDeck=true", output);
            TestLab.SetOpt("SteamDeckMainMenu=false", output);
            SteamDeck.ForceDeck(false);
            for (int i = 0; i < 2; i++)
            {
                Object.Instantiate(menu.buttonParent.transform.GetChild(menu.buttonParent.transform.childCount - 1).gameObject, menu.buttonParent.transform);
            }
            scaler.SetUserScale(1.5f);
            yield return Kit.RealSeconds(1.2f);
            float before = Bottom(menu, out int n);
            output.AppendLine($"not a Deck, 150 %, {n} buttons: last bottom {before:F0} px, scale {scaler.GetUserScale():F2}");
            r.Check(before < 0f, "the column overflows (set-up)", before.ToString("F0"));
            SteamDeck.ForceDeck(true);
            yield return Kit.RealSeconds(2.5f);
            float after = Bottom(menu, out n);
            output.AppendLine($"Deck: last bottom {after:F0} px, scale {scaler.GetUserScale():F2}");
            r.AtLeast(0f, after, "Deck: last button on screen");
            r.AtMost(40f, after, "Deck: shrunk only as needed");
            TestLab.SetOpt("SteamDeckMainMenu=true", output);
            yield return Kit.Frames(3);
            float own = KPlayerPrefs.HasKey(KCanvasScaler.UIScalePrefKey) ? KPlayerPrefs.GetFloat(KCanvasScaler.UIScalePrefKey) / 100f : 1f;
            r.Check(DeckMainMenu.Shown, "the mod's Deck menu on: shown");
            r.Near(own, scaler.GetUserScale(), 0.01f, "the mod's Deck menu on: the player's own size back");
            r.Summary();
        }
    }
}
