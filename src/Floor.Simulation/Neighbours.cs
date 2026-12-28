using System;

namespace Floor.Simulation
{
    public sealed partial class Tower
    {
        private static readonly string[] First = {
            "Alva", "Jamal", "Lo", "Inez", "Sven", "Asha", "Liv", "Kim",
            "Malte", "Noor", "Ebbe", "Linn", "Yusuf", "Saga", "Oskar", "Hana",
            "Tage", "Selma", "Rosa", "Eli", "Amin", "Tuva", "Sam", "Nils"
        };
        private static readonly string[] Last = {
            "Lind", "Åberg", "Le", "Haddad", "Ny", "Gran", "Ström", "Ali", "Ek", "Berg", "Lund"
        };
        private static string NameFor(int id) => First[(id - 1) % First.Length] + " " +
            Last[(id - 1) * 7 % Last.Length];

        private void Populate(RoomKind kind, int floor, int wing)
        {
            int size = kind switch
            {
                RoomKind.Home => 3, RoomKind.Office => 7,
                RoomKind.Shop => 6, RoomKind.Cafe => 6, _ => 0
            };
            for (int i = 0; i < size; i++)
            {
                var p = new Person
                {
                    Id = nextId, Name = NameFor(nextId++), Floor = floor, Wing = wing, Role = kind,
                    Visitor = i > 0 && Sale(kind) > 0
                };
                if (p.Resident)
                {
                    p.Position = Interior(p, wing);
                    p.Height = floor * 4;
                    p.Target = p.Origin;
                    p.State = p.Purpose = Activity.Home;
                    p.Story = "Har precis flyttat in på plan " + floor + ".";
                }
                else p.Story = p.Visitor ? "Har hört talas om den nya adressen." : "Har fått jobb på plan " + floor + ".";
                if (!p.Visitor) p.Remember(Day, p.Story);
                people.Add(p);
            }
        }

        // All distances use thousandths of the building width and quarter floors.
        private static int Interior(Person p, int wing)
            => 90 + (p.Id * 83 % 253) + wing * 565;

        private static int Outside(Person p) => (p.Id & 1) == 1 ? 0 : 1000;

        public void Tick()
        {
            if (Top < 0) return;
            Measure();
            if (++Minute == 1440) CloseBooks();
            Gather();
            foreach (Person p in people)
            {
                switch (p.State)
                {
                    case Activity.Stairs:
                        // Finish the flight even when the destination closes mid-trip.
                        p.Height += Math.Sign(p.Leg * 4 - p.Height);
                        if (p.Height == p.Leg * 4) p.State = Activity.Walking;
                        break;
                    case Activity.Walking:
                        Walk(p);
                        break;
                    case Activity.Waiting:
                        p.Wait = Now - p.QueueTime;
                        if (p.Wait > MaxWait)
                        {
                            MaxWait = p.Wait;
                            if (MaxWait == 12) Note(p.Name + " har väntat tolv minuter på hissen.");
                        }
                        if (p.Wait == 7) Meet(p);
                        break;
                    case Activity.Riding:
                        break;
                    default:
                        Routine(p);
                        break;
                }
            }

            foreach (Lift car in lifts) Move(car);
            CountQueue();
            if (Minute % 30 == 0) RefreshRents();
        }

        // Occupants remember one neighbour they met in the queue.
        private void Meet(Person p)
        {
            if (p.FriendId != 0) return;
            foreach (Person other in people)
            {
                if (other == p || other.State != Activity.Waiting || other.Height != p.Height ||
                    other.FriendId != 0 || other.Origin == p.Origin) continue;
                p.FriendId = other.Id;
                other.FriendId = p.Id;
                p.MetDay = other.MetDay = Day;
                p.Remember(Day, "Började prata med " + other.Name + " i kön.");
                other.Remember(Day, "Träffade " + p.Name + " i hisskön.");
                Note(p.Name + " och " + other.Name + " lär känna varandra i kön.");
                return;
            }
        }

        private void Depart(Person p, int room, Activity purpose)
        {
            if (p.State == Activity.Away)
            {
                p.Height = 0;
                p.Position = Outside(p);
            }
            p.Target = room;
            p.Purpose = purpose;
            p.State = Activity.Walking;
        }

        private bool IsStaffed(int room)
        {
            foreach (Person p in people)
                if (p.Origin == room && p.State == Activity.Working) return true;
            return false;
        }

        private void Walk(Person p)
        {
            bool needsLift = p.Height != p.Destination * 4;
            int goal = needsLift ? (p.Position < 500 ? 405 : 595) :
                p.Purpose == Activity.Away ? Outside(p) : Interior(p, p.Target % 2);
            int delta = Math.Clamp(goal - p.Position, -80, 80);
            p.Position += delta;
            if (p.Position != goal) return;
            if (needsLift)
            {
                if (Transit == TransitPlan.Stairs && p.Id % 4 != 0 &&
                    Math.Abs(p.Height - p.Destination * 4) <= 8)
                {
                    p.Leg = p.Destination;
                    p.State = Activity.Stairs;
                    p.Story = "Tar trappan till " + (p.Leg == 0 ? "lobbyn." : $"plan {p.Leg}.");
                    StairTrips++;
                    return;
                }
                p.QueueTime = Now;
                p.Wait = 0;
                p.State = Activity.Waiting;
                return;
            }

            p.State = p.Purpose;
            Room room = rooms[p.Target];
            switch (p.State)
            {
                case Activity.Eating:
                case Activity.Shopping:
                    p.Until = Now + (p.State == Activity.Eating ? 24 : 14);
                    int price = Sale(room.Kind);
                    if (p.Savings >= price && IsStaffed(p.Target))
                    {
                        p.Savings -= price;
                        room.Sales += price;
                        room.Revenue += price;
                        room.Visits++;
                        p.Story = p.State == Activity.Eating ? "Fick fönsterbord och nybakat till kaffet." : "Hittade en present i butiken.";
                        p.Happiness = Math.Min(100, p.Happiness + 2);
                    }
                    else
                    {
                        p.Until = Now + 2;
                        p.Story = p.Savings < price ? "Sparar slantarna till en annan dag." : "Ingen vid disken ännu.";
                    }
                    break;
                case Activity.Resting:
                    room.Visits++;
                    p.Happiness = Math.Min(100, p.Happiness + 6);
                    p.Until = Now + 22;
                    p.Story = "Tar en paus bland citrusträden.";
                    break;
                case Activity.Home:
                    p.Story = room.Noise >= 12 ? "Hör grannarna genom väggen igen." : "Äntligen hemma. Sätter på te.";
                    break;
                case Activity.Working:
                    p.Story = p.Role == RoomKind.Office ? "Har slagit sig ned vid sitt skrivbord." : "Har öppnat för dagens kunder.";
                    break;
                case Activity.Away:
                    if (p.Resident) p.Story = "Pendlar till ett jobb på andra sidan älven.";
                    break;
            }
        }

        // Nearest businesses win passing trade. Deterministic tie breaks vary across days.
        private bool Visit(Person p, RoomKind kind)
        {
            int best = -1, score = int.MaxValue;
            for (int id = 2; id < rooms.Length; id++)
            {
                if (rooms[id].Kind != kind) continue;
                int distance = Math.Abs(p.Height / 4 - id / 2) * 10
                    + (p.Wing == id % 2 ? 0 : 3) + ((7 * id + p.Id + Day) % 5);
                if (distance < score) { score = distance; best = id; }
            }
            if (best < 0) return false;
            Depart(p, best, kind == RoomKind.Cafe ? Activity.Eating :
                kind == RoomKind.Shop ? Activity.Shopping : Activity.Resting);
            return true;
        }

        private void Routine(Person p)
        {
            if (p.ScheduleDay != Day) { p.ScheduleDay = Day; p.Step = 0; p.FlexToday = Flex; }
            int time = Minute;
            // Redirect late arrivals only once they reach their stop. No teleportation at midnight.
            if (time < 330 || time >= 1320)
            {
                if (p.Resident && p.State != Activity.Home) Depart(p, p.Origin, Activity.Home);
                if (!p.Resident && p.State != Activity.Away) Depart(p, 0, Activity.Away);
                return;
            }
            int shift = WorkShift(p);
            if (p.Visitor)
            {
                if (p.State != Activity.Away)
                {
                    if (Now >= p.Until) Depart(p, 0, Activity.Away);
                    return;
                }
                if (time >= 1180) return;
                int morning = (p.Role == RoomKind.Cafe ? 450 : 520) + shift * 6;
                int afternoon = 850 + (p.Id * 37 + Day * 13) % 250;
                if (p.Step == 0 && time >= afternoon) p.Step = 1;
                if ((p.Step == 0 && time >= morning) || (p.Step == 1 && time >= afternoon))
                {
                    p.Step++;
                    Depart(p, p.Origin, p.Role == RoomKind.Shop ? Activity.Shopping : Activity.Eating);
                }
                return;
            }
            if (p.Role == RoomKind.Shop || p.Role == RoomKind.Cafe)
            {
                if (p.State == Activity.Away && time >= 395 && time < 1200)
                    Depart(p, p.Origin, Activity.Working);
                else if (p.State == Activity.Working && time >= 1210) Depart(p, 0, Activity.Away);
                return;
            }

            if (p.Resident && p.Id % 3 != 0)
            {
                if (p.State == Activity.Home && p.Step == 0 && time >= 435 + shift && time < 900)
                {
                    p.Step = 1;
                    Depart(p, 0, Activity.Away);
                }
                else if (p.State == Activity.Away && time >= 1015 + shift * 2)
                {
                    if (!Visit(p, RoomKind.Shop)) Depart(p, p.Origin, Activity.Home);
                }
                else if (p.State == Activity.Shopping && Now >= p.Until) Depart(p, p.Origin, Activity.Home);
                return;
            }

            // One in three residents works from home. They share the office lunch wave.
            if (!p.Resident)
            {
                int end = 996 + shift + (p.Id * 19 + Day * 7) % 31;
                if (time >= end)
                {
                    if (p.State != Activity.Away) Depart(p, 0, Activity.Away);
                    return;
                }
                if (p.State == Activity.Away && time >= 440 + shift)
                {
                    Depart(p, p.Origin, Activity.Working);
                    return;
                }
            }

            if (p.State == Activity.Eating || p.State == Activity.Resting)
            {
                if (Now >= p.Until) Depart(p, p.Origin, p.Resident ? Activity.Home : Activity.Working);
            }
            else if (time >= 695 + shift && time < 810 && p.Step == 0)
            {
                p.Step = 1;
                if ((p.Id + Day) % 4 == 0 && Visit(p, RoomKind.Garden)) return;
                if (!Visit(p, RoomKind.Cafe)) Visit(p, RoomKind.Garden);
            }
        }
    }
}
