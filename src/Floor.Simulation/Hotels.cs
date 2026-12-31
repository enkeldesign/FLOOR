using System;

namespace Floor.Simulation
{
    // The quay brings visitors to the whole building. Hotel rooms supply
    // beds, never demand. The forecast and the ferries use the same calendar.
    public readonly struct HotelForecast
    {
        static readonly (string Name, int Guests)[] Calendar =
        {
            ("Early ferry", 2), ("Quay market", 3), ("Sailing club", 4),
            ("Late ferry", 2), ("Music night", 5), ("Quiet quay", 1), ("Boat show", 7)
        };
        public readonly string Event, NextEvent;
        public readonly int Guests, Tomorrow, Bonus, Capacity, ReadyBeds, Stays;

        internal HotelForecast(int day, int bonus, int capacity, int readyBeds, int stays)
        {
            var today = Calendar[(day - 1) % Calendar.Length];
            var next = Calendar[day % Calendar.Length];
            Event = today.Name;
            NextEvent = next.Name;
            Bonus = bonus;
            Guests = today.Guests + bonus;
            Tomorrow = next.Guests + bonus;
            Capacity = capacity;
            ReadyBeds = readyBeds;
            Stays = stays;
        }

        public static string Travellers(int count) => count == 1 ? "1 guest" : $"{count} guests";
    }

    public sealed partial class Tower
    {
        public const int LastFerry = 20 * 60;
        public HotelForecast HotelMarket
        {
            get
            {
                int capacity = 0, ready = 0, stays = 0;
                bool office = false, cafe = false, shop = false, outing = false;
                foreach (var room in rooms)
                {
                    switch (room.Kind)
                    {
                        case RoomKind.Office: office = true; break;
                        case RoomKind.Cafe: cafe = true; break;
                        case RoomKind.Shop: shop = true; break;
                        case RoomKind.Library:
                        case RoomKind.Garden: outing = true; break;
                        case RoomKind.Hotel:
                            capacity += Beds;
                            if (room.Ready) ready += Beds;
                            stays += room.Visits;
                            break;
                    }
                }
                int draw = (office ? 1 : 0) + (shop && cafe ? 1 : 0) + (outing ? 1 : 0);
                return new HotelForecast(Day, draw, capacity, ready, stays);
            }
        }

        // A third of tonight's requests are available on the first ferry,
        // two thirds on the next. Unplaced travellers can wait for the last.
        // Existing bookings, including people in a lift, always keep their bed.
        private void FerryArrivals()
        {
            int sailing = Minute switch { 960 => 1, 1080 => 2, LastFerry => 3, _ => 0 };
            if (sailing == 0) return;
            var market = HotelMarket;
            if (market.ReadyBeds == 0) return;
            int wanted = (market.Guests * sailing + 2) / 3;
            var booked = new int[rooms.Length];
            foreach (var p in people)
            {
                if (!p.Visitor || p.Role != RoomKind.Hotel || p.ScheduleDay != Day || p.Step == 0) continue;
                booked[p.Origin]++;
                wanted--;
            }

            var doors = new int[market.ReadyBeds / Beds];
            int count = 0;
            for (int id = 2; id < rooms.Length; id++)
                if (rooms[id].Kind == RoomKind.Hotel && rooms[id].Ready) doors[count++] = id;

            // Fill one bed per hotel before offering anyone a second.
            // Rotate the first offer and the guests who make the trip.
            while (wanted > 0)
            {
                int best = -1;
                for (int i = 0; i < count; i++)
                {
                    int id = doors[(i + Day - 1) % count];
                    if (booked[id] < Beds && (best < 0 || booked[id] < booked[best])) best = id;
                }
                if (best < 0) break;
                Person? guest = null;
                foreach (var p in people)
                {
                    if (p.VisitId != best || p.State != Activity.Away || p.Step != 0 || p.Savings < NightRate) continue;
                    if (guest == null || (p.Id + Day) % 4 < (guest.Id + Day) % 4) guest = p;
                }
                if (guest == null) { booked[best] = Beds; continue; }
                guest.Step = 1;
                guest.Story = "Caught the ferry. Now to find my room.";
                Depart(guest, best, Activity.Sleeping);
                booked[best]++;
                wanted--;
            }
        }
    }
}
