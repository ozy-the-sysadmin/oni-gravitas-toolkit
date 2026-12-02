using System;
using System.Globalization;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The computer's time as an entry at the end of the colony meters (<see cref="MeterEntry"/>, after the frame rate),
    /// with a clock icon whose hands show the same time. Checked once a second; the text and hands change only when the
    /// minute or the chosen format does. The tooltip, built on hover, adds the time played this session and in the colony.
    /// </summary>
    internal sealed class ClockMeter : MeterEntry
    {
        private const float CheckSeconds = 1f;

        public static ClockMeter Current { get; private set; }

        private RectTransform hourHand;
        private RectTransform minuteHand;
        private float nextCheck;
        private int shownMinute = -1;
        private ClockFormat shownFormat;

        internal override int Order => 1;

        public static ClockMeter Create()
        {
            if (Current != null)
            {
                return Current;
            }
            ClockMeter clock = Create<ClockMeter>("GravitasToolkitClock", ClockFace.Ring, "RealTimeClock.Meter");
            if (clock != null)
            {
                Current = clock;
                clock.AddHands();
                clock.Refresh(true);
            }
            return clock;
        }

        public static void RemoveCurrent()
        {
            if (Current != null)
            {
                Destroy(Current.gameObject);
            }
            Current = null;
        }

        private void AddHands()
        {
            if (Glyph == null)
            {
                return;
            }
            hourHand = Hand("HourHand", ClockFace.HourHand);
            minuteHand = Hand("MinuteHand", ClockFace.MinuteHand);
        }

        private RectTransform Hand(string name, Sprite sprite)
        {
            Image image = AddImage(Glyph.transform, name, sprite);
            RectTransform rt = (RectTransform)image.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
            return rt;
        }

        private void OnDestroy()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + CheckSeconds;
            Refresh(false);
        }

        /// <summary>Shows the time if the minute or the format changed, or always when <paramref name="force"/>.</summary>
        public void Refresh(bool force)
        {
            try
            {
                System.DateTime now = System.DateTime.Now;
                int minute = now.Hour * 60 + now.Minute;
                ClockFormat format = Options.Instance != null ? Options.Instance.RealTimeClockFormat : ClockFormat.TwentyFourHour;
                if (!force && minute == shownMinute && format == shownFormat)
                {
                    return;
                }
                shownMinute = minute;
                shownFormat = format;
                Label.SetText(TimeText(now, format));
                if (hourHand != null)
                {
                    hourHand.localRotation = Quaternion.Euler(0f, 0f, -((now.Hour % 12) + now.Minute / 60f) * 30f);
                    minuteHand.localRotation = Quaternion.Euler(0f, 0f, -now.Minute * 6f);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RealTimeClock.Refresh", e);
            }
        }

        public static string TimeText(System.DateTime time, ClockFormat format)
        {
            switch (format)
            {
                case ClockFormat.TwelveHour:
                    return time.ToString("h:mm tt", CultureInfo.InvariantCulture);
                case ClockFormat.HourLetter:
                    return time.ToString("H'h'mm", CultureInfo.InvariantCulture);
                default:
                    return time.ToString("H:mm", CultureInfo.InvariantCulture);
            }
        }

        /// <summary>"1 h 24 min", or "24 min" under an hour.</summary>
        public static string Duration(float seconds)
        {
            int minutes = Mathf.Max(0, (int)(seconds / 60f));
            return minutes < 60
                ? string.Format(CultureInfo.InvariantCulture, ClockText.Minutes, minutes)
                : string.Format(CultureInfo.InvariantCulture, ClockText.HoursMinutes, minutes / 60, minutes % 60);
        }

        protected override string OnTooltip()
        {
            try
            {
                Tooltip.ClearMultiStringTooltip();
                ClockFormat format = Options.Instance != null ? Options.Instance.RealTimeClockFormat : ClockFormat.TwentyFourHour;
                Tooltip.AddMultiStringTooltip(string.Format(ClockText.TipTime, TimeText(System.DateTime.Now, format)), HeaderStyle);
                Tooltip.AddMultiStringTooltip("", PropertyStyle);
                Tooltip.AddMultiStringTooltip(string.Format(ClockText.TipSession, Duration(Time.realtimeSinceStartup)), PropertyStyle);
                if (GameClock.Instance != null)
                {
                    Tooltip.AddMultiStringTooltip(string.Format(ClockText.TipColony, Duration(GameClock.Instance.GetTimePlayedInSeconds())), PropertyStyle);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RealTimeClock.Tip", e);
            }
            return "";
        }
    }
}
