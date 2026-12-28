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
                if (Top == -1) return "Börja på markplan. Bygg en lobby med hiss.";
                if (Top == 0) return "Bygg en bostad eller ett kontor på plan 1 för hyresintäkter.";
                if (Mail != Letter.None) return PostStatus;
                if (Waiting >= 4 || MeanWait > 7)
                {
                    if (!Upgraded) return "Hisskö! Uppgradera för tre platser till och dubbel fart.";
                    if (lifts.Count == 1) return "Köerna växer. En andra hiss kan avlasta rusningen.";
                    if (Top >= 4) return Express
                        ? "Ojämna köer? Låt båda hissarna stanna på alla plan."
                        : "Prova express. Hiss B kör förbi de tre nedersta planen.";
                }
                if (!HasTenant) return "Bygg en bostad eller ett kontor för att täcka driften.";
                if (LoudHome) return "Buller sänker hyran. En vinterträdgård dämpar ljud intill.";
                if (Day == 1 && Minute > 1240) return "Vid midnatt bokförs hyror, försäljning och drift.";
                if (Stars == 1) return "Två uthyrda lokaler och ett överskott ger två stjärnor.";
                if (Stars == 2) return "Tre typer av hyresgäster och högst 12 min kö i snitt.";
                if (Stars == 3) return "Fyra typer, fem plan, +1 200 per dag och högst 8 min kö.";
                if (Stars == 4) return "Alla typer, åtta plan, vintergrönt, +1 600 och max 6 min kö.";
                return "Fem stjärnor! Följ kvällsruschen när grannarna kommer hem.";
            }
        }

        private bool HasTenant => Array.Exists(rooms, r => Rent(r.Kind) > 0);
        private bool LoudHome => Array.Exists(rooms, r => r.Kind == RoomKind.Home && r.Noise >= 12);

        private string CheckFunds(int cost, bool firstTenant = false)
        {
            // The first small lease can be financed even after a loss-making rebuild.
            // Cash still goes negative and must recover before any further investment.
            if (!HasTenant && firstTenant && cost <= Price(RoomKind.Home)) return "";
            if (Cash < cost) return "Det saknas " + (cost - Cash) + " kr.";
            if (!HasTenant && !firstTenant && Cash - cost < Price(RoomKind.Home))
                return "Spara 1 800 kr till första hyresgästen.";
            return "";
        }

        public string Build(RoomKind kind, int floor, int wing = 0)
        {
            int price = Price(kind);
            if (price == 0) return "Välj vad du vill bygga.";
            if (floor < 0 || floor > FloorLimit || wing < 0 || wing > 1)
                return "Välj en plats mellan markplan och plan " + FloorLimit + ".";
            if (Top == -1 && kind != RoomKind.Lobby) return "Bygg först en lobby på markplan.";
            if ((floor == 0) != (kind == RoomKind.Lobby)) return "Markplan är avsett för lobbyn.";
            if (floor > Top + 1) return "Bygg på plan " + (Top + 1) + " först.";
            if (KindAt(floor, wing) != RoomKind.Empty) return "Här finns redan ett rum.";
            string error = CheckFunds(price, Rent(kind) > 0);
            if (error.Length != 0) return error;

            Cash -= price;
            Top = Math.Max(Top, floor);
            Room room = RoomAt(floor, wing);
            room.Kind = kind;
            room.Start = Minute;
            if (kind == RoomKind.Lobby) lifts.Add(new Lift(450));
            else Populate(kind, floor, wing);
            RefreshRents();
            Note(Label(kind) + (floor == 0 ? " med hiss klar." : " öppnar på plan " + floor + "."));
            return "";
        }

        public string UpgradeLift()
        {
            if (Top < 0) return "Bygg först en lobby med hiss.";
            if (Upgraded) return $"Hissarna har redan {Capacity} platser.";
            string error = CheckFunds(UpgradePrice);
            if (error.Length != 0) return error;
            Cash -= UpgradePrice;
            Upgraded = true;
            Note($"Nya hissmotorer och plats för {Capacity} per korg.");
            return "";
        }

        public string AddLift()
        {
            if (Top < 0) return "Bygg först en lobby med hiss.";
            if (lifts.Count == 2) return "Båda hisschakten används.";
            string error = CheckFunds(LiftPrice);
            if (error.Length != 0) return error;
            Cash -= LiftPrice;
            lifts.Add(new Lift(550));
            Note("Hiss B är i drift.");
            return "";
        }

        public string SetExpress(bool on)
        {
            if (on && (lifts.Count != 2 || Top < 4))
                return "Express kräver två hissar och minst fyra plan.";
            if (on != Express)
            {
                Express = on;
                foreach (Lift car in lifts) car.Pickup = 0;
                Note(on ? "Hiss B kör express till plan 4 och uppåt." : "Båda hissarna stannar på alla plan.");
            }
            return "";
        }

        public string Convert(int floor, int wing)
        {
            if (KindAt(floor, wing) != RoomKind.Office) return "Endast kontor kan bli bostäder.";
            string error = CheckFunds(ConversionPrice);
            if (error.Length != 0) return error;
            Cash -= ConversionPrice;
            int id = 2 * floor + wing;
            Vacate(id);
            Room room = rooms[id];
            room.Balance = room.Revenue * (Minute - room.Start) / room.Minutes;
            room.Start = Minute;
            room.Kind = RoomKind.Home;
            Populate(RoomKind.Home, floor, wing);
            RefreshRents();
            Note("Ett kontor på plan " + floor + " blir hem åt tre grannar.");
            return "";
        }

        public string Remove(int floor, int wing)
        {
            RoomKind kind = KindAt(floor, wing);
            if (kind == RoomKind.Lobby || kind == RoomKind.Empty) return "Välj en befintlig lokal ovanför lobbyn.";
            int id = 2 * floor + wing;
            Vacate(id);
            // The structural slab stays in place. Surrender today's rent and recover half the fit-out.
            rooms[id] = new Room();
            int refund = Price(kind) / 2;
            Cash += refund;
            RefreshRents();
            Note(Label(kind) + " avvecklas på plan " + floor + ". Återfår " + refund + " kr.");
            return "";
        }

        private void Vacate(int id)
        {
            // Leaseholders leave with the expired lease, including anyone in transit.
            foreach (Lift car in lifts)
            {
                car.Riders.RemoveAll(p => p.Origin == id);
                car.Pickup = 0;
            }
            people.RemoveAll(p => p.Origin == id);
            if (!people.Exists(p => p.Role == RoomKind.Office)) Flex = false;
            foreach (Person p in people)
            {
                if (p.FriendId != 0 && !people.Exists(friend => friend.Id == p.FriendId))
                {
                    p.FriendId = p.MetDay = 0;
                    p.Remember(Day, "Tog farväl av en vän som lämnade huset.");
                }
                if (p.Target != id) continue;
                // Keep a passenger aboard until their promised stop. Visitors elsewhere
                // can turn back immediately if their destination closes.
                p.Target = p.Origin;
                p.Purpose = p.Resident ? Activity.Home : Activity.Working;
                p.Wait = 0;
                if (p.State != Activity.Riding && p.State != Activity.Stairs) p.State = Activity.Walking;
                p.Story = "Fick vända om när lokalen stängde.";
            }
            CountQueue();
        }

        private void Note(string message)
        {
            if (journal.Count == 6) journal.RemoveAt(5);
            journal.Insert(0, "Dag " + Day + " · " + (Minute / 60).ToString("00") + ":" +
                (Minute % 60).ToString("00") + "  " + message);
        }

        // Adjacent rooms share a wall or a ceiling. Gardens buffer residential noise.
        private static int Noise(RoomKind kind) => kind switch
        {
            RoomKind.Cafe => 16, RoomKind.Shop => 12, RoomKind.Office => 6,
            RoomKind.Garden => -16, _ => 0
        };

        private void RefreshRents()
        {
            for (int id = 2; id < rooms.Length; id++)
            {
                Room r = rooms[id];
                if (r.Kind == RoomKind.Empty) continue;
                int f = id / 2, w = id % 2;
                r.Noise = Math.Max(0, Noise(KindAt(f, 1 - w)) + Noise(KindAt(f + 1, w))
                    + Noise(KindAt(f - 1, w)) - (r.Lined ? 24 : 0));
                int trust = 0, count = 0;
                foreach (Person p in people)
                {
                    if (p.Origin != id || p.Visitor) continue;
                    trust += p.Happiness;
                    count++;
                }
                int rate = count == 0 ? 100 : Math.Min(100, 50 + trust / count * 5 / 8);
                if (r.Kind == RoomKind.Home) rate = Math.Max(30, rate - r.Noise);
                r.Revenue = Rent(r.Kind) * rate * r.Minutes / 144000 + r.Sales + r.Balance;
            }
        }

        private void CloseBooks()
        {
            RefreshRents();
            LastIncome = DailyIncome;
            LastExpenses = DailyCosts;
            LastNet = LastIncome - LastExpenses;
            Cash += LastNet;
            int tenants = 0, types = 0;
            bool garden = false;
            for (RoomKind kind = RoomKind.Home; kind <= RoomKind.Garden; kind++)
            {
                int n = 0;
                foreach (Room room in rooms) if (room.Kind == kind) n++;
                if (kind == RoomKind.Garden) garden = n > 0;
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
            Publish();
            Day++;
            Minute = 0;
            Note("Dagens netto " + (LastNet >= 0 ? "+" : "") + LastNet + " kr. Medelkö " + MeanWait + " min.");
            if (Stars != before) Note("Tornet får " + Stars + " stjärnor!");
            totalWait = Trips = MaxWait = StairTrips = 0;
            foreach (Room room in rooms)
            {
                room.LastRevenue = room.Revenue;
                room.Visits = room.Sales = room.Start = room.Balance = 0;
            }
            foreach (Person p in people)
            {
                p.Savings = Math.Min(9999, p.Savings + (p.Visitor ? 52 : 75));
                int noise = p.Resident ? rooms[p.Origin].Noise / 3 : 0;
                int glasshouseBonus = Roof == RoofPlan.Glasshouse && !p.Visitor ? 5 : 0;
                p.Happiness = Math.Clamp(p.Happiness + 3 + glasshouseBonus - noise, 0, 100);
            }
            RefreshRents();
        }
    }
}
