using System;
using System.Collections.Generic;

namespace Koshk.Core
{
    /// <summary>
    /// The playable loop, smallest version that is actually playable.
    ///
    /// One customer arrives, orders one thing, you pick the item, fry it, it comes out raw, perfect
    /// or burnt depending on how long you left it, you put it in bread, you hand it over, you take
    /// the money, the day ends with a bill. No upgrades, no popularity curve, no second location.
    ///
    /// This is pure logic with no Unity types, so it can be run headless and measured before any of
    /// it is drawn. The design document's numbers live in the tables at the top of the class; the
    /// ones marked (assumed) are placeholders where the document was silent and are the first thing
    /// to replace once the loop is playable.
    /// </summary>
    public enum Phase
    {
        Idle,           // nobody at the counter
        CustomerAtCounter,
        OrderTaken,     // the order is known, waiting for the item
        ItemPicked,
        Frying,
        Fried,          // off the heat, judged
        Assembled,      // in bread, ready to hand over
        Served,         // handed over, waiting to be paid
        Paid,
        DayOver,
    }

    public enum Doneness { Raw, Perfect, Burnt }

    public sealed class Order
    {
        public string Item;         // "فول" or "طعمية" or "ساندوتش"
        public int Price;           // piastres, from the price board, for the whole order
        public int Qty;             // how many the customer asked for
        public float PatienceLeft;  // seconds before the customer walks
    }

    public sealed class DayResult
    {
        public int Served;
        public int WalkedOut;
        public int Burnt;
        public int RevenuePiastres;
        public int IngredientPiastres;
        public int NetPiastres { get { return RevenuePiastres - IngredientPiastres; } }
    }

    public sealed class Loop
    {
        // ---- numbers. Prices match the price board: 8 / 6 / 12 pounds.
        public const int PriceFul = 800;        // piastres
        public const int PriceTaameya = 600;
        public const int PriceSandwich = 1200;
        public const int CostPerItem = 260;     // (assumed) ingredient cost per unit

        public const float PerfectWindow = 1.6f;   // seconds either side of the ideal fry time
        public const float IdealFry = 6.0f;
        public const float BurntAt = IdealFry + 4.0f;
        public const float Patience = 45f;         // (assumed) seconds a customer waits

        public Phase Phase = Phase.Idle;
        public Order Current;

        /// <summary>The day's queue, planned up front so a frame can be taken of any customer without
        /// simulating the ones before him, and so the order line is never invented by the renderer.</summary>
        public readonly List<Order> Plan = new List<Order>();
        public int CustomerIndex;                  // how many have walked up today
        public float FryTimer;
        public Doneness Result;
        public DayResult Day = new DayResult();
        public float Clock;                        // seconds into the day
        public readonly List<string> Log = new List<string>();

        readonly Random rng;

        public Loop(int seed)
        {
            rng = new Random(seed);
            // The day's orders rotate through the three items, so three customers in a row are three
            // different orders: a queue where the same order comes twice reads as one man drawn twice,
            // which is the opposite of a queue.
            string[] all = { "فول", "طعمية", "ساندوتش" };
            int start = rng.Next(3);
            for (int i = 0; i < 12; i++)
            {
                string item = all[(start + i) % 3];
                int qty = i % 3 == 1 ? 2 : 1;
                Plan.Add(new Order { Item = item, Qty = qty, Price = PriceOf(item) * qty, PatienceLeft = Patience });
            }
        }

        static int PriceOf(string item)
        {
            return item == "فول" ? PriceFul : item == "طعمية" ? PriceTaameya : PriceSandwich;
        }

        /// <summary>Which of the three people is at the counter, so the figure changes with the queue.</summary>
        public int CustomerVariant { get { int n = CustomerIndex - 1; return n < 0 ? 0 : n % 3; } }

        /// <summary>The one behind him, or null when the queue is empty.</summary>
        public Order Next { get { return CustomerIndex < Plan.Count ? Plan[CustomerIndex] : null; } }

        public bool DayOver { get { return Phase == Phase.DayOver; } }

        /// <summary>A customer walks up. Called by the day director, not by the player.</summary>
        public void Arrive()
        {
            if (Phase != Phase.Idle) return;
            if (CustomerIndex >= Plan.Count) { EndDay(); return; }
            Order planned = Plan[CustomerIndex];
            Current = new Order
            {
                Item = planned.Item,
                Price = planned.Price,
                Qty = planned.Qty,
                PatienceLeft = Patience,
            };
            CustomerIndex++;
            Phase = Phase.CustomerAtCounter;
            Log.Add("customer " + CustomerIndex + " wants " + Current.Qty + " x " + Current.Item);
        }

        /// <summary>The player greets and takes the order.</summary>
        public bool TakeOrder()
        {
            if (Phase != Phase.CustomerAtCounter) return false;
            Phase = Phase.OrderTaken;
            return true;
        }

        /// <summary>The player picks the item off the tray.</summary>
        public bool PickItem()
        {
            if (Phase != Phase.OrderTaken) return false;
            Phase = Phase.ItemPicked;
            return true;
        }

        /// <summary>Into the oil.</summary>
        public bool StartFry()
        {
            if (Phase != Phase.ItemPicked) return false;
            Phase = Phase.Frying;
            FryTimer = 0f;
            return true;
        }

        /// <summary>Out of the oil. The judgement is by time, not by a random roll, so a player can
        /// learn it: under the window is raw, inside is perfect, past BurntAt is burnt.</summary>
        public Doneness StopFry()
        {
            if (Phase != Phase.Frying) return Result;
            float t = FryTimer;
            Result = t < IdealFry - PerfectWindow ? Doneness.Raw
                   : t > BurntAt ? Doneness.Burnt
                   : t > IdealFry + PerfectWindow ? Doneness.Burnt
                   : Doneness.Perfect;
            if (t >= IdealFry - PerfectWindow && t <= IdealFry + PerfectWindow) Result = Doneness.Perfect;
            Phase = Phase.Fried;
            if (Result == Doneness.Burnt) Day.Burnt++;
            Log.Add("fried " + t.ToString("0.0") + "s -> " + Result);
            return Result;
        }

        public bool Assemble()
        {
            if (Phase != Phase.Fried) return false;
            Phase = Phase.Assembled;
            return true;
        }

        public bool Serve()
        {
            if (Phase != Phase.Assembled) return false;
            Phase = Phase.Served;
            return true;
        }

        /// <summary>Money changes hands. A burnt item still sells, for less: the customer pays half
        /// and does not come back, which is the only pressure the smallest loop needs.</summary>
        public int TakeMoney()
        {
            if (Phase != Phase.Served) return 0;
            int paid = Result == Doneness.Burnt ? Current.Price / 2 : Current.Price;
            Day.RevenuePiastres += paid;
            Day.IngredientPiastres += CostPerItem * (Current != null && Current.Qty > 0 ? Current.Qty : 1);
            Day.Served++;
            Phase = Phase.Paid;
            Log.Add("paid " + paid + " piastres");
            return paid;
        }

        /// <summary>Ticks the world. The player's own actions are the calls above; this is time.</summary>
        public void Tick(float dt)
        {
            Clock += dt;
            if (Phase == Phase.Frying) FryTimer += dt;
            if (Phase == Phase.CustomerAtCounter || Phase == Phase.OrderTaken)
            {
                Current.PatienceLeft -= dt;
                if (Current.PatienceLeft <= 0f)
                {
                    Day.WalkedOut++;
                    Log.Add("walked out");
                    Reset();
                }
            }
            if (Phase == Phase.Paid) Reset();
        }

        void Reset()
        {
            Phase = Phase.Idle;
            Current = null;
            FryTimer = 0f;
        }

        public void EndDay()
        {
            Phase = Phase.DayOver;
            Log.Add(string.Format("day over: {0} served, {1} walked, {2} burnt, net {3} piastres",
                                  Day.Served, Day.WalkedOut, Day.Burnt, Day.NetPiastres));
        }
    }
}
