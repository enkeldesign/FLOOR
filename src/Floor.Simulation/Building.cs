using System;

namespace Floor.Simulation
{
    public sealed partial class Tower
    {
        public static int Rent(RoomKind kind) => kind switch
        {
            RoomKind.Home => 420, RoomKind.Office => 670,
            RoomKind.Shop => 110, RoomKind.Cafe => 100, _ => 0
        };

        public static int Sale(RoomKind kind)
            => kind == RoomKind.Shop ? 26 : kind == RoomKind.Cafe ? 21 : 0;

        public int DailyCosts => BaseCosts + FlexBill - SavedToday;

        private int BaseCosts
        {
            get
            {
                if (!HasTenant) return 0;
                int sum = (Upgraded ? 80 : 0) + (lifts.Count > 1 ? 110 : 0);
                foreach (Room room in rooms) sum += room.Cost;
                return sum;
            }
        }

        public int DailyIncome
        {
            get
            {
                int sum = 0;
                foreach (Room room in rooms) sum += room.Revenue;
                return sum;
            }
        }

        public string Hint
        {
            get
            {
                if (Top == -1) return "Start at street level. Build a lobby with a lift.";
                if (Top == 0) return "Build a home or office on floor 1 to earn rent.";
                if (Pending && RecommendedCard == CaseCard) return Alert;
                if (Mail != Letter.None) return PostStatus;
                if (Waiting >= 4 || MeanWait > 7)
                {
                    return "Watch the live queues in Lifts. Which floors need a car first?";
                }
                if (!HasTenant) return "Build a home or office to cover running costs.";
                if (LoudHome) return "Noise cuts rent. A winter garden nearby helps.";
                if (Day == 1 && Minute > 1240) return "Rent, sales and expenses go on the books at midnight.";
                if (Stars == 1) return "Earn two stars with two tenants and a profit.";
                if (Stars == 2) return "Three tenant types and a mean wait of 12 min or less.";
                if (Stars == 3) return "Four types, five floors, +1,200 a day, max 8 min average.";
                if (Stars == 4) return "All types, eight floors, a garden, +1,600, max 6 min average.";
                return "Five stars! Watch the evening rush as people come home.";
            }
        }

        private bool HasTenant => Array.Exists(rooms, r => Rent(r.Kind) > 0 || r.Kind == RoomKind.Hotel);
        private bool LoudHome => Array.Exists(rooms, r => r.Kind == RoomKind.Home && r.Noise >= 12);

        private string CheckFunds(int cost, bool firstTenant = false)
        {
            // The first small lease can be financed even after a loss-making rebuild.
            // Cash still goes negative and must recover before any further investment.
            if (!HasTenant && firstTenant && cost <= Price(RoomKind.Home)) return "";
            if (Cash < cost) return "You need another " + (cost - Cash) + " kr.";
            if (!HasTenant && !firstTenant && Cash - cost < Price(RoomKind.Home))
                return "Keep 1,800 kr for your first tenant.";
            return "";
        }

        public string Build(RoomKind kind, int floor, int wing = 0)
        {
            if (kind == RoomKind.Hotel && !Learned(PlanKind.Hotel)) return "Unlock the quay hotel in Plans.";
            if (kind == RoomKind.Library && !Learned(PlanKind.Library)) return "Unlock the library in Plans.";
            int price = Price(kind);
            if (price == 0) return "Choose a room to build.";
            if (floor < 0 || floor > FloorLimit || wing < 0 || wing > 1)
                return "Choose a spot between the ground floor and floor " + FloorLimit + ".";
            if (Top == -1 && kind != RoomKind.Lobby) return "Build a lobby on the ground floor first.";
            if ((floor == 0) != (kind == RoomKind.Lobby)) return "The ground floor is for the lobby.";
            if (floor > Top + 1) return "Build on floor " + (Top + 1) + " first.";
            if (KindAt(floor, wing) != RoomKind.Empty) return "There’s already a room here.";
            string error = CheckFunds(price, Rent(kind) > 0);
            if (error.Length != 0) return error;

            Cash -= price;
            Top = Math.Max(Top, floor);
            Room room = RoomAt(floor, wing);
            room.Kind = kind;
            room.Ready = kind == RoomKind.Hotel;
            room.Start = Minute;
            if (kind == RoomKind.Lobby) lifts.Add(new Lift(450));
            else
            {
                Furnish(2 * floor + wing);
                Populate(kind, floor, wing);
            }
            RefreshRents();
            Note(Label(kind) + (floor == 0 ? " and lift ready." : " opens on floor " + floor + "."));
            return "";
        }

        public string UpgradeLift()
        {
            if (Top < 0) return "Build a lobby with a lift first.";
            if (Upgraded) return $"Each lift already holds {Capacity} people.";
            string error = CheckFunds(UpgradePrice);
            if (error.Length != 0) return error;
            Cash -= UpgradePrice;
            Upgraded = true;
            Note($"New motors fitted. Each lift now holds {Capacity}.");
            return "";
        }

        public string AddLift()
        {
            if (Top < 0) return "Build a lobby with a lift first.";
            if (lifts.Count == 2) return "Both lift shafts are in use.";
            string error = CheckFunds(LiftPrice);
            if (error.Length != 0) return error;
            Cash -= LiftPrice;
            lifts.Add(new Lift(550));
            Note("Lift B is running.");
            return "";
        }

        public string SetExpress(bool on)
        {
            if (on && (lifts.Count != 2 || Top < 4))
                return "Express needs two lifts and at least four floors.";
            if (on != Express)
            {
                Express = on;
                foreach (Lift car in lifts) car.Pickup = 0;
                Note(on ? $"Lift B runs express to floor {Junction} and above." : "Both lifts stop on every floor.");
            }
            return "";
        }

        public string Convert(int floor, int wing)
        {
            if (KindAt(floor, wing) != RoomKind.Office) return "Only offices can be converted into homes.";
            string error = CheckFunds(ConversionPrice);
            if (error.Length != 0) return error;
            Cash -= ConversionPrice;
            int id = 2 * floor + wing;
            Vacate(id);
            Room room = rooms[id];
            room.Balance = room.Revenue * (Minute - room.Start) / room.Minutes;
            room.Start = Minute;
            room.Kind = RoomKind.Home;
            Furnish(id);
            Populate(RoomKind.Home, floor, wing);
            RefreshRents();
            Note("An office on floor " + floor + " is now home to three neighbours.");
            return "";
        }

        public string Remove(int floor, int wing)
        {
            RoomKind kind = KindAt(floor, wing);
            if (kind == RoomKind.Lobby || kind == RoomKind.Empty) return "Choose an occupied room above the lobby.";
            int id = 2 * floor + wing;
            Vacate(id);
            // The structural slab stays in place. Surrender today's rent and recover half the fit-out.
            rooms[id] = new Room();
            int refund = Price(kind) / 2;
            Cash += refund;
            RefreshRents();
            Note(Label(kind) + " closed on floor " + floor + ". Refund of " + refund + " kr.");
            return "";
        }

        private void Note(string message)
        {
            if (journal.Count == 6) journal.RemoveAt(5);
            journal.Insert(0, "Day " + Day + " · " + (Minute / 60).ToString("00") + ":" +
                (Minute % 60).ToString("00") + "  " + message);
        }

        // Adjacent rooms share a wall or a ceiling. Gardens buffer residential noise.
        private static int Noise(RoomKind kind) => kind switch
        {
            RoomKind.Cafe => 16, RoomKind.Shop => 12, RoomKind.Office => 6,
            RoomKind.Garden => -16, RoomKind.Library => -12, RoomKind.Hotel => 4, _ => 0
        };

        private void RefreshRents()
        {
            for (int id = 2; id < rooms.Length; id++)
            {
                Room r = rooms[id];
                if (r.Kind == RoomKind.Empty) continue;
                int f = id / 2, w = id % 2;
                r.Noise = Math.Max(0, Noise(KindAt(f, 1 - w)) + Noise(KindAt(f + 1, w))
                    + Noise(KindAt(f - 1, w)) - (r.Lined ? 24 : 0) - (HasPads(id) ? 12 : 0));
                int trust = 0, count = 0;
                foreach (Person p in people)
                {
                    if (p.HomeId != id && p.WorkId != id) continue;
                    trust += p.Happiness;
                    count++;
                }
                int rate = count == 0 ? 100 : Math.Min(100, 50 + trust / count * 5 / 8);
                if (r.Kind == RoomKind.Home) rate = count == 0 ? 0 : Math.Max(30, rate - r.Noise);
                r.Revenue = Rent(r.Kind) * rate * r.Minutes / 144000 + r.Sales + r.Balance;
            }
            Revisit();
        }

        private void CloseBooks()
        {
            RefreshRents();
            Settle();
            LastIncome = DailyIncome;
            LastExpenses = DailyCosts;
            LastNet = LastIncome - LastExpenses;
            Cash += LastNet;
            int tenants = 0, types = 0;
            bool garden = false;
            for (RoomKind kind = RoomKind.Home; kind <= RoomKind.Garden; kind++)
            {
                int n = 0;
                foreach (Room room in rooms) if (room.Kind == kind || (kind == RoomKind.Home && room.Kind == RoomKind.Hotel)) n++;
                if (kind == RoomKind.Garden) garden = n > 0 || Array.Exists(rooms, r => r.Kind == RoomKind.Library);
                else if (n > 0) { tenants += n; types++; }
            }

            int before = Stars;
            if (tenants >= 2 && LastNet > 0)
            {
                int earned = 2;
                if (types >= 3 && MeanWait <= 12) earned = 3;
                if (types == 4 && Top >= 5 && LastNet >= 1200 && MeanWait <= 8) earned = 4;
                if (types == 4 && garden && Top >= 8 && LastNet >= 1600 && MeanWait <= 6) earned = 5;
                Stars = Math.Max(Stars, earned);
            }
            EarnIdeas();
            Publish();
            Day++;
            Minute = 0;
            Note("Daily net " + (LastNet >= 0 ? "+" : "") + LastNet + " kr. Average wait " + MeanWait + " min.");
            if (Stars != before) Note("The tower earned " + Stars + " stars!");
            foreach (var shift in shifts) shift.Close();
            totalWait = Trips = MaxWait = StairTrips = Transfers = 0;
            foreach (Room room in rooms)
            {
                room.LastRevenue = room.Revenue;
                if (room.Kind == RoomKind.Hotel && room.Visits > 0) room.Ready = false;
                room.Visits = room.Sales = room.Start = room.Balance = 0;
            }
            foreach (Person p in people)
            {
                if (p.Visitor) p.Savings = Math.Min(9999, p.Savings + (p.Role == RoomKind.Hotel ? NightRate : 52));
                int noise = p.Resident ? rooms[p.HomeId].Noise / 3 : 0;
                int glasshouseBonus = Roof == RoofPlan.Glasshouse && !p.Visitor ? 5 : 0;
                int net = 3 + glasshouseBonus - noise;
                if (net < 0) Lose(p, Trouble.Noise, -net, p.HomeId / 2);
                else
                {
                    if (p.Loss == Trouble.Noise && p.Happiness < 60 && noise < 3)
                    {
                        net += 5;
                        p.Relief = true;
                    }
                    p.Happiness = Math.Min(100, p.Happiness + net);
                }
            }
            RefreshRents();
        }
    }
}
