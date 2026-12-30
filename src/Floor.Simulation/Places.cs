using System;
using System.Collections.Generic;

namespace Floor.Simulation
{
    // One sign per organisation. An office can lease both sides of a landing.
    // The roster and figures are projections of leases, never a second ledger.
    public sealed class Place
    {
        public int Sign { get; }
        public string Name { get; }
        public RoomKind Kind { get; }
        public List<int> Addresses { get; } = new List<int>(2);
        public Person? Lead { get; internal set; }
        public int Staff { get; internal set; }
        public int Present { get; internal set; }
        public int Happiness { get; internal set; }
        public int Visits { get; internal set; }
        public int Sales { get; internal set; }
        public int Income { get; internal set; }
        public int Costs { get; internal set; }
        public int Yesterday { get; internal set; }
        public string Role => Kind switch
        {
            RoomKind.Shop or RoomKind.Cafe => "Owner",
            RoomKind.Garden or RoomKind.Library => "Volunteer host",
            _ => "Manager"
        };

        internal Place(Room room)
        {
            Sign = room.Sign;
            Name = room.PlaceName;
            Kind = room.Kind;
        }
    }

    public sealed partial class Tower
    {
        // The name is only a seed at opening time. Moving furniture, renaming
        // a tower or closing one wing never rebrands an existing tenant.
        private void Furnish(int id)
        {
            Room room = rooms[id];
            if (room.Kind < RoomKind.Home) return;
            uint seed = 17;
            foreach (char c in Name) seed = unchecked(seed * 31 + c);
            int start = ((int)(seed % 4) + (int)room.Kind + id + Day) % 4;
            int[] weight = new int[4];
            for (int i = 2; i < rooms.Length; i++)
            {
                var other = rooms[i];
                if (i == id || other.Kind != room.Kind || other.Style < 0) continue;
                // Favour a fresh silhouette, especially across a shared wall.
                weight[other.Style] += i / 2 == id / 2 ? rooms.Length :
                    Math.Abs(i - id) == 2 ? 3 : 1;
            }
            int pick = start;
            for (int j = 1; j < 4; j++)
            {
                int candidate = (start + j) % 4;
                if (weight[candidate] < weight[pick]) pick = candidate;
            }
            room.Style = pick;
            room.Sign = 0;
            if (room.Kind == RoomKind.Home) return;
            Room opposite = rooms[id ^ 1];
            // Four of five landings favour a shared lease. Either wing can open first.
            if (room.Kind == RoomKind.Office && opposite.Kind == RoomKind.Office && opposite.Sign > 0 &&
                (seed % 5 + id / 2) % 5 != 2)
            {
                room.Sign = opposite.Sign;
                return;
            }
            int count = 2 * MaxFloor;
            int offset = ((int)(seed % count) + id * 7 + Day + (int)room.Kind * 3) % count;
            for (int n = 0; n < count; n++)
            {
                int sign = (offset + n) % count + 1;
                if (Array.Exists(rooms, r => r.Sign == sign)) continue;
                room.Sign = sign;
                return;
            }
            throw new InvalidOperationException("Every address already has a sign.");
        }

        // The longest-standing neighbour on staff speaks for both wings.
        private Person? Manager(int sign) =>
            people.Find(p => p.WorksHere && rooms[p.WorkId].Sign == sign);

        public List<Place> Places()
        {
            var list = new List<Place>();
            for (int id = 2; id < rooms.Length; id++)
            {
                var room = rooms[id];
                if (room.Sign == 0) continue;
                var place = list.Find(a => a.Sign == room.Sign);
                if (place == null) list.Add(place = new Place(room) { Lead = Manager(room.Sign) });
                place.Addresses.Add(id);
                place.Visits += room.Visits;
                place.Sales += room.Sales;
                place.Income += room.Revenue;
                place.Costs += room.Cost;
                place.Yesterday += room.LastRevenue;
            }
            var volunteers = new List<Person>();
            foreach (var p in people)
            {
                if (p.Visitor) continue;
                if (!p.WorksHere) { volunteers.Add(p); continue; }
                var place = list.Find(a => a.Sign == rooms[p.WorkId].Sign);
                if (place == null) continue;
                place.Staff++;
                place.Happiness += p.Happiness;
                if (p.State == Activity.Working && p.Target == p.WorkId) place.Present++;
            }
            // Shared amenities have no paid shifts. Prefer a local resident,
            // then a colleague who does not already run a business.
            foreach (var p in people)
                if (p.WorksHere && !list.Exists(a => a.Lead == p)) volunteers.Add(p);
            foreach (var p in people)
                if (p.WorksHere && list.Exists(a => a.Lead == p)) volunteers.Add(p);
            int host = 0;
            foreach (var place in list)
            {
                if (place.Staff > 0) place.Happiness = (place.Happiness + place.Staff / 2) / place.Staff;
                if ((place.Kind == RoomKind.Library || place.Kind == RoomKind.Garden) && volunteers.Count != 0)
                    place.Lead = volunteers[host++ % volunteers.Count];
            }
            return list;
        }
    }
}
