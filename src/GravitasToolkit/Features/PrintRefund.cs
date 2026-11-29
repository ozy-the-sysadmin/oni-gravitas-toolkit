using System;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Rejecting every Printable at the Printing Pod keeps part of the pod's charge: the next offer comes
    /// after (100 - refund)% of the normal wait instead of the full wait.
    ///
    /// How the game times prints: one Immigration singleton holds a single countdown shared by every
    /// Printing Pod on every asteroid. Its spawnInterval (set on the Game prefab: 1500 s for the first
    /// offer of a colony, 1800 s for every later one) is indexed by spawnIdx. Accepting
    /// (Telepad.OnAcceptDelivery) and rejecting (Telepad.RejectAll) both call EndImmigration, which bumps
    /// spawnIdx and resets the countdown to the next interval in full. The refund is applied right after
    /// that reset, and only from the Reject All confirmation (ImmigrantScreen.OnRejectionConfirmed), not
    /// from the Printerceptor (HijackedHeadquarters.Intercept, which reaches RejectAll through
    /// ClearRejectedShuffleState) nor from an accepted print.
    ///
    /// Once per offer: the refund is only given when an offer was waiting before the click and is gone
    /// after it. A new offer only appears when the countdown reaches zero, so rejects cannot stack, and
    /// the countdown is only ever lowered to (interval * (1 - refund)), never below.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "building:Headquarters", Tags = FeatureTags.ChangesBalance, IdeaBy = "Skyrunner", IdeaMod = "Raincheck")]
    internal sealed class PrintRefund : Feature
    {
        // Player-facing text, appended to the game's "Reject All Printables?" confirmation body.
        // Short enough for one line: the dialog's text box has room for three lines, and a fourth runs under the
        // Reject All button.
        private static LocString RefundLine = "New Printables will be ready {0} sooner.";

        // The LocText key of the confirmation body in the ImmigrantScreen prefab (read from sharedassets2).
        private const string BodyKey = "STRINGS.UI.IMMIGRANTSCREEN.CONFIRMATIONBODY";

        // Balance: a modest refund. 30% turns the usual 3-cycle wait into 2.1 cycles after a
        // reject, so rejecting is no longer a pure loss but still clearly costs more than half a wait. The cap
        // of 50% keeps a reject from ever being worth more than half an interval: printing stays the better
        // choice whenever an offer is usable.
        internal const int DefaultPercent = 30;
        internal const int MaxPercent = 50;

        private static PrintRefund instance;

        // Set in the OnRejectionConfirmed prefix, read in its postfix (main thread only).
        private static bool offerWasWaiting;

        // The confirmation body text and its unmodified (localised) text, found on first use.
        private static LocText bodyText;
        private static string bodyOriginal;
        private static bool bodyMissingLogged;

        // The body's own sizing, kept while the refund line is shown.
        private static bool bodyAutoSizeSaved;
        private static bool bodyAutoSize;
        private static float bodyFontSize;
        private static float bodyFontMin;
        private static float bodyFontMax;

        public PrintRefund()
        {
            instance = this;
        }

        public override string Id => "PrintRefund";

        public override bool IsWanted(Options options) => options.PrintRefund;

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(ImmigrantScreen), nameof(ImmigrantScreen.OnRejectionConfirmed)),
                nameof(OnRejectionConfirmed_Prefix), "ImmigrantScreen.OnRejectionConfirmed");
            Postfix(AccessTools.Method(typeof(ImmigrantScreen), nameof(ImmigrantScreen.OnRejectionConfirmed)),
                nameof(OnRejectionConfirmed_Postfix), "ImmigrantScreen.OnRejectionConfirmed");
            Postfix(AccessTools.Method(typeof(ImmigrantScreen), nameof(ImmigrantScreen.OnRejectAll)),
                nameof(OnRejectAll_Postfix), "ImmigrantScreen.OnRejectAll");
        }

        private static float Fraction()
        {
            int percent = Options.Instance != null ? Options.Instance.PrintRefundPercent : DefaultPercent;
            return Mathf.Clamp(percent, 0, MaxPercent) / 100f;
        }

        private static void OnRejectionConfirmed_Prefix()
        {
            try
            {
                offerWasWaiting = Immigration.Instance != null && Immigration.Instance.ImmigrantsAvailable;
            }
            catch (Exception e)
            {
                offerWasWaiting = false;
                Log.WarnOnce("PrintRefund.Prefix", e);
            }
        }

        private static void OnRejectionConfirmed_Postfix()
        {
            bool wasWaiting = offerWasWaiting;
            offerWasWaiting = false;
            try
            {
                Immigration immigration = Immigration.Instance;
                if (!wasWaiting || !instance.Active || immigration == null || immigration.ImmigrantsAvailable)
                {
                    return;
                }
                // EndImmigration has just reset the countdown to the full new interval.
                float target = immigration.GetTotalWaitTime() * (1f - Fraction());
                if (target < immigration.timeBeforeSpawn)
                {
                    immigration.timeBeforeSpawn = target;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PrintRefund.Postfix", e);
            }
        }

        // The confirmation dialog has just been shown: say how much sooner the next offer comes.
        private static void OnRejectAll_Postfix(ImmigrantScreen __instance)
        {
            try
            {
                // Off: only put back a text this feature changed earlier; never look for the dialog's text.
                if (bodyText == null && (!instance.Active || !FindBody(__instance)))
                {
                    return;
                }
                string text = bodyOriginal;
                Immigration immigration = Immigration.Instance;
                float fraction = Fraction();
                if (instance.Active && fraction > 0f && immigration != null && immigration.ImmigrantsAvailable)
                {
                    float saved = NextInterval(immigration) * fraction;
                    text = bodyOriginal + "\n" + string.Format(RefundLine, GameUtil.GetFormattedCycles(saved));
                }
                if (bodyText.text != text)
                {
                    bodyText.text = text;
                }
                FitBody(text != bodyOriginal);
            }
            catch (Exception e)
            {
                Log.WarnOnce("PrintRefund.OnRejectAll", e);
            }
        }

        /// <summary>
        /// The body's box is sized for the game's two lines and the buttons sit right under it: with the extra line,
        /// let the text shrink a little if a language needs more room, and put the game's settings back otherwise.
        /// </summary>
        private static void FitBody(bool extended)
        {
            if (extended && !bodyAutoSizeSaved)
            {
                bodyAutoSizeSaved = true;
                bodyAutoSize = bodyText.enableAutoSizing;
                bodyFontSize = bodyText.fontSize;
                bodyFontMin = bodyText.fontSizeMin;
                bodyFontMax = bodyText.fontSizeMax;
                bodyText.fontSizeMax = bodyFontSize;
                bodyText.fontSizeMin = bodyFontSize * 0.7f;
                bodyText.enableAutoSizing = true;
            }
            else if (!extended && bodyAutoSizeSaved)
            {
                bodyAutoSizeSaved = false;
                bodyText.enableAutoSizing = bodyAutoSize;
                bodyText.fontSizeMin = bodyFontMin;
                bodyText.fontSizeMax = bodyFontMax;
                bodyText.fontSize = bodyFontSize;
            }
        }

        /// <summary>The interval EndImmigration will start on reject (the same index arithmetic as the game).</summary>
        private static float NextInterval(Immigration immigration)
        {
            float[] intervals = immigration.spawnInterval;
            int index = Math.Min(immigration.spawnIdx + 1, intervals.Length - 1);
            return intervals[index];
        }

        private static bool FindBody(ImmigrantScreen screen)
        {
            GameObject dialog = screen.rejectConfirmationScreen;
            if (dialog == null)
            {
                return false;
            }
            string vanilla = STRINGS.UI.IMMIGRANTSCREEN.CONFIRMATIONBODY;
            foreach (LocText candidate in dialog.GetComponentsInChildren<LocText>(true))
            {
                if (candidate.key == BodyKey || candidate.text == vanilla)
                {
                    bodyText = candidate;
                    bodyOriginal = candidate.text;
                    bodyAutoSizeSaved = false;
                    return true;
                }
            }
            if (!bodyMissingLogged)
            {
                bodyMissingLogged = true;
                Log.Warn("PrintRefund: the Reject All confirmation text was not found; the refund still applies");
            }
            return false;
        }
    }
}
