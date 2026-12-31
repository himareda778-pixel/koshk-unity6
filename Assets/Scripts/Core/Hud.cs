using System;

namespace Koshk.Core
{
    /// <summary>The words the HUD shows, taken from the loop and nowhere else.
    ///
    /// The offline frames and the Unity canvas both call this, so the step on screen in the build
    /// cannot drift from the step the frame proved. If a phase has no player action yet the label
    /// says what the player is waiting for rather than inventing a command.</summary>
    public static class Hud
    {
        public static string Step(Loop loop)
        {
            switch (loop.Phase)
            {
                case Phase.Idle: return "استنى";
                case Phase.CustomerAtCounter: return "خد الطلب";
                case Phase.OrderTaken: return "جهز الصنف";
                case Phase.ItemPicked: return "اضغط القلاية";
                case Phase.Frying: return "اقلي";
                case Phase.Fried:
                    return loop.Result == Doneness.Perfect ? "تمام"
                         : loop.Result == Doneness.Raw ? "نيء" : "محروق";
                case Phase.Assembled: return "سلم";
                case Phase.Served: return "خد الفلوس";
                case Phase.Paid: return "خلصت";
                default: return "خلص اليوم";
            }
        }

        /// <summary>Wall clock for the day, starting at the hour the kiosk opens.</summary>
        public static string Clock(Loop loop, float openHour = 8f)
        {
            int mins = (int)(openHour * 60f + loop.Clock);
            return (mins / 60).ToString("00") + ":" + (mins % 60).ToString("00");
        }

        /// <summary>What was ordered and how many, at HUD size. The paper slip on the counter is a
        /// prop: a counter slip is never read from across the street, so the order lives here.</summary>
        public static string OrderLine(Loop loop)
        {
            if (loop.Current == null) return "";
            int q = loop.Current.Qty > 0 ? loop.Current.Qty : 1;
            return loop.Current.Item + " \u0639\u062f\u062f " + q;   // "طعمية عدد 2": only glyphs the Arabic face has
        }

        /// <summary>The customer's own line, which changes with what he is doing. Empty before anyone
        /// walks up, so the HUD never puts words in a mouth that is not there.</summary>
        public static string Speech(Loop loop)
        {
            if (loop.Current == null) return "";
            switch (loop.Phase)
            {
                case Phase.CustomerAtCounter:
                    return "عايز " + loop.Current.Item + " عدد " + (loop.Current.Qty > 0 ? loop.Current.Qty : 1) + " لو سمحت";
                case Phase.OrderTaken: return "مستعجل يا معلم";
                case Phase.ItemPicked: return "مستني";
                case Phase.Frying: return "مستني";
                case Phase.Fried: return "تمام كده؟";
                case Phase.Assembled: return "اتفضل";
                case Phase.Served: return "خد الفلوس";
                case Phase.Paid: return "شكراً";
                default: return "";
            }
        }

        public static string Money(Loop loop)
        {
            return (loop.Day.NetPiastres / 100) + " ج";
        }

        public static string Fry(Loop loop)
        {
            return loop.FryTimer.ToString("0.0") + "s";
        }
    }
}
