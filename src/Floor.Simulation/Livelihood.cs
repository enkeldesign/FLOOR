using System;

namespace Floor.Simulation
{
    public enum Priority { ShortJourney, Quiet, Affordable, Company, Career }

    public sealed partial class Person
    {
        public Priority Preference => (Priority)((Id - 1) % 5);
        public string Wish => Preference switch
        {
            Priority.ShortJourney => "A shorter journey to work",
            Priority.Quiet => "A quiet place to unwind",
            Priority.Affordable => "A little left over after rent",
            Priority.Company => "More time with neighbours",
            _ => "A better paid job"
        };
        // Pay accrues in hundredths. A shift change never credits a whole extra day.
        internal int Accrued, Spent;
        public int LastPay { get; internal set; }
        public int LastRent { get; internal set; }
        public int LastDue { get; internal set; }
        public int LastCosts { get; internal set; }
        public int LastSpent { get; internal set; }
        public int LastSupport { get; internal set; }
        public int LastChange => LastPay + LastSupport - LastRent - LastCosts - LastSpent;
        public bool CuttingBack => !Visitor && (Seeking || LastRent < LastDue || Savings < 90);
        public string BudgetReason => !CuttingBack ? "" : Seeking ? "Looking for work and skipping the shops." :
            LastRent < LastDue ? $"Fell {LastDue - LastRent} kr short on rent yesterday." :
            "Saving what’s left for essentials.";
        public bool Settled { get; internal set; }
    }

    public sealed partial class Tower
    {
        private const int LivingCosts = 78, OutsideRent = 105;
        public int LastShortfall { get; private set; }

        public string BudgetHeadline
        {
            get
            {
                if (LastShortfall > 0) return $"Rent short by {LastShortfall} kr";
                int searching = 0, careful = 0;
                foreach (var p in people)
                {
                    if (p.Seeking) searching++;
                    if (p.CuttingBack) careful++;
                }
                if (searching > 0) return $"{searching} looking for work";
                return careful > 0 ? $"{careful} cutting back" : "Books close at midnight";
            }
        }

        public string Shift(Person p)
        {
            if (p.Seeking) return "Checks for work each morning";
            if (p.WorkId == Person.Remote) return "08:00–17:00";
            if (p.Role == RoomKind.Hotel) return "09:15–15:00";
            if (p.Role == RoomKind.Shop || p.Role == RoomKind.Cafe) return "06:35–20:10";
            string Clock(int m) => $"{m / 60:00}:{m % 60:00}";
            int shift = WorkShift(p);
            if (p.WorksHere) return $"{Clock(440 + shift)}–{Clock(996 + shift + (p.Id * 19 + Day * 7) % 31)}";
            return $"Out {Clock(435 + shift)}–{Clock(1015 + shift * 2)}";
        }

        private void Earn(Person p)
        {
            if (p.Visitor || p.Seeking || Minute < 390 || Minute >= 1320) return;
            if (p.WorksHere)
            {
                if (p.State != Activity.Working || p.Target != p.WorkId) return;
                p.Accrued += p.Role switch
                {
                    RoomKind.Office => 61, RoomKind.Hotel => 90, _ => 34
                };
            }
            else if (p.WorkId == Person.Remote)
            {
                if (p.State == Activity.Home && Minute >= 480 && Minute < 1020) p.Accrued += 54;
            }
            else if (p.State == Activity.Away && p.Step > 0 && Minute >= 450 && Minute < 1015)
                p.Accrued += 48;
        }

        private bool CanSpend(Person p, int price)
        {
            if (p.Savings < price || p.Visitor) return p.Savings >= price;
            if (p.CuttingBack) return false;
            int reserve = p.Preference == Priority.Affordable ? 35 : 10;
            return p.Savings - price + p.Accrued / 100 >= LivingCosts + reserve +
                (p.Resident ? rooms[p.HomeId].Revenue / Math.Max(1, Occupants(p.HomeId)) : OutsideRent);
        }

        // Split a home's actual rent, including the last few kronor, once at midnight.
        // Wages come from employers. The tower collects leases and till receipts.
        private void Settle()
        {
            LastShortfall = 0;
            foreach (var p in people)
            {
                if (p.Visitor) continue;
                p.Settled = true;
                p.LastPay = p.Accrued / 100;
                p.Accrued = 0;
                p.Savings += p.LastPay;
                p.LastSpent = p.Spent;
                p.Spent = p.LastSupport = 0;
                p.LastDue = OutsideRent;
            }
            for (int id = 2; id < rooms.Length; id++)
            {
                var room = rooms[id];
                if (room.Kind != RoomKind.Home) continue;
                int count = Occupants(id), rent = room.Revenue - room.Balance;
                foreach (var p in people)
                {
                    if (p.HomeId != id) continue;
                    p.LastDue = rent / count--;
                    rent -= p.LastDue;
                }
            }
            foreach (var p in people)
            {
                if (p.Visitor) continue;
                int need = p.LastDue + LivingCosts - p.Savings;
                if (need <= 0) continue;
                foreach (var mate in people)
                {
                    if (p.HouseholdId != mate.HouseholdId || mate == p) continue;
                    int amount = Math.Min(need, mate.Savings - mate.LastDue - LivingCosts);
                    if (amount <= 0) continue;
                    mate.Savings -= amount;
                    mate.LastSupport -= amount;
                    p.Savings += amount;
                    p.LastSupport += amount;
                    if (p.State == Activity.Home && mate.State == Activity.Home && p.HomeId == mate.HomeId)
                        EncounterPair(p, mate, Encounter.Help);
                    need -= amount;
                }
            }
            foreach (var p in people)
            {
                if (p.Visitor) continue;
                p.LastRent = Math.Min(p.Savings, p.LastDue);
                p.Savings -= p.LastRent;
                p.LastCosts = Math.Min(p.Savings, LivingCosts);
                p.Savings -= p.LastCosts;
                if (p.Resident)
                {
                    int shortfall = p.LastDue - p.LastRent;
                    LastShortfall += shortfall;
                    rooms[p.HomeId].Revenue -= shortfall;
                }
            }
        }

        private int JobScore(Person p, int work)
        {
            int distance = Math.Abs(p.HomeId / 2 - work / 2);
            int pay = rooms[work].Kind switch { RoomKind.Office => 30, RoomKind.Hotel => 28, _ => 27 };
            int score = pay - distance;
            return p.Preference switch
            {
                Priority.ShortJourney => score - 5 * distance,
                Priority.Quiet => score - rooms[work].Noise,
                Priority.Company => score + (people.Exists(a => a.WorkId == work && p.LinkTo(a.Id)?.Friendly == true) ? 30 :
                    rooms[work].Kind == RoomKind.Office ? 5 : 0),
                Priority.Career => score + 5 * pay,
                _ => score + 2 * pay
            };
        }

        private void MatchJobs()
        {
            foreach (var p in people)
            {
                if (!p.Seeking || Day <= p.LostDay) continue;
                int best = 0, score = int.MinValue;
                for (int work = 2; work < rooms.Length; work++)
                {
                    if (Vacancies(work) < 1) continue;
                    int value = JobScore(p, work);
                    if (value > score) { best = work; score = value; }
                }
                if (best != 0 || Day >= p.LostDay + 2) Assign(p, best);
            }
            // An empty flat can welcome a tenant even if no neighbours remain.
            for (int id = 2; id < rooms.Length; id++)
            {
                if (rooms[id].Kind != RoomKind.Home || Occupants(id) > 0) continue;
                Populate(RoomKind.Home, id / 2, id % 2);
                Note("New neighbours moved in on " + Address(id) + ".");
            }
            RefreshRents();
        }
    }
}
