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
                RoomKind.Shop => 6, RoomKind.Cafe => 6, RoomKind.Hotel => 5, _ => 0
            };
            for (int i = 0; i < size; i++)
            {
                var p = new Person
                {
                    Id = nextId, Name = NameFor(nextId++)
                };
                SetFirstAddress(p, 2 * floor + wing, kind, i > 0 && (Sale(kind) > 0 || kind == RoomKind.Hotel));
                if (p.Resident)
                {
                    p.Position = Interior(p, wing);
                    p.Height = floor * 4;
                    p.Target = p.Origin;
                    p.State = p.Purpose = Activity.Home;
                    p.Story = "Just moved in on floor " + floor + ".";
                }
                else if (kind == RoomKind.Hotel)
                {
                    if (p.Visitor) p.Savings += NightRate;
                    p.Story = p.Visitor ? "Booked a night by the river." : "Joined the housekeeping team.";
                }
                else p.Story = p.Visitor ? "Heard about the new place." : "Started work on floor " + floor + ".";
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
            if (Minute == 360) MatchJobs();
            Gather();
            foreach (Person p in people)
            {
                Earn(p);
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
                            if (MaxWait == 12) Note(p.Name + " has waited twelve minutes for the lift.");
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
            Observe();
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
                p.Remember(Day, "Started chatting to " + other.Name + " in the queue.");
                other.Remember(Day, "Met " + p.Name + " in the lift queue.");
                Note(p.Name + " and " + other.Name + " got talking in the queue.");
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
                if (p.WorkId == room && p.Target == room && p.State == Activity.Working) return true;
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
                    p.Story = "Taking the stairs to " + (p.Leg == 0 ? "the lobby." : $"floor {p.Leg}.");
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
                    if (CanSpend(p, price) && IsStaffed(p.Target))
                    {
                        if (p.Visitor && p.Step == 3 && ExtraBatch(p)) sales++;
                        p.Savings -= price;
                        if (!p.Visitor) p.Spent += price;
                        room.Sales += price;
                        room.Revenue += price;
                        room.Visits++;
                        p.Story = p.State == Activity.Eating ? "Got a window seat and a warm bun with the coffee." : "Found a present in the shop.";
                        p.Happiness = Math.Min(100, p.Happiness + 2);
                    }
                    else
                    {
                        p.Until = Now + 2;
                        p.Story = !CanSpend(p, price) ? "Saving up for another day." : "Nobody at the counter yet.";
                    }
                    break;
                case Activity.Sleeping:
                    CheckIn(p, room);
                    break;
                case Activity.Resting:
                    room.Visits++;
                    if (room.Kind == RoomKind.Library)
                    {
                        p.Happiness = Math.Min(100, p.Happiness + 10);
                        room.Sales += 15;
                        room.Revenue += 15;
                        p.Until = Now + 22;
                        p.Story = "Found the next book in the series at the library.";
                        break;
                    }
                    p.Happiness = Math.Min(100, p.Happiness + 6);
                    p.Until = Now + 22;
                    p.Story = "Taking a break among the citrus trees.";
                    break;
                case Activity.Home:
                    p.Story = room.Noise >= 12 ? "Can hear the neighbours through the wall again." : "Home at last. Time to put the kettle on.";
                    break;
                case Activity.Working:
                    p.Story = p.Role == RoomKind.Office ? "Settled in at the desk." : "Opened up for the day.";
                    break;
                case Activity.Away:
                    if (p.Resident) p.Story = "Commutes to work across the river.";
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
                if (p.Preference == Priority.Quiet) distance += rooms[id].Noise;
                if (p.Preference == Priority.Company && p.FriendId != 0 &&
                    people.Exists(friend => friend.Id == p.FriendId && friend.Target == id)) distance -= 40;
                if (distance < score) { score = distance; best = id; }
            }
            if (best < 0) return false;
            Depart(p, best, kind == RoomKind.Cafe ? Activity.Eating :
                kind == RoomKind.Shop ? Activity.Shopping : Activity.Resting);
            return true;
        }

        private void Routine(Person p)
        {
            if (p.ScheduleDay != Day) { p.ScheduleDay = Day; p.Step = 0; p.FlexToday = Flex || TrialShifts; }
            int time = Minute;
            if (p.Role == RoomKind.Hotel) { HotelDay(p); return; }
            // Redirect late arrivals only once they reach their stop. No teleportation at midnight.
            if (time < 330 || time >= 1320)
            {
                if (p.Resident && p.State != Activity.Home) Depart(p, p.HomeId, Activity.Home);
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
                if (p.Role == RoomKind.Cafe && p.Step == 2 && time >= 1110 + p.Id % 25 && time < 1180 && ExtraBatch(p))
                {
                    p.Step = 3;
                    Depart(p, p.Origin, Activity.Eating);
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
                if ((p.State == Activity.Away || p.State == Activity.Home) && time >= 395 && time < 1200)
                    Depart(p, p.WorkId, Activity.Working);
                else if (p.State == Activity.Working && time >= 1210) GoHome(p);
                else if (p.Resident && p.State == Activity.Away) GoHome(p);
                return;
            }

            if (p.Seeking)
            {
                if (p.State != Activity.Home) GoHome(p);
                return;
            }

            if (p.Resident && p.WorkId == Person.Elsewhere)
            {
                if (p.State == Activity.Home && p.Step == 0 && time >= 435 + shift && time < 900)
                {
                    p.Step = 1;
                    Depart(p, 0, Activity.Away);
                }
                else if (p.State == Activity.Away && time >= 1015 + shift * 2)
                {
                    if (!CanSpend(p, Sale(RoomKind.Shop)) || !Visit(p, RoomKind.Shop)) GoHome(p);
                }
                else if (p.State == Activity.Shopping && Now >= p.Until) GoHome(p);
                return;
            }

            // A local employee makes a direct journey from their actual front door.
            if (p.WorksHere)
            {
                int end = 996 + shift + (p.Id * 19 + Day * 7) % 31;
                if (time >= end)
                {
                    if (p.State != (p.Resident ? Activity.Home : Activity.Away)) GoHome(p);
                    return;
                }
                if ((p.State == Activity.Away || p.State == Activity.Home) && time >= 440 + shift)
                {
                    Depart(p, p.WorkId, Activity.Working);
                    return;
                }
            }

            if (p.State == Activity.Eating || p.State == Activity.Resting)
            {
                if (Now >= p.Until) Depart(p, p.Origin, p.WorksHere ? Activity.Working : Activity.Home);
            }
            else if (time >= 695 + shift && time < 810 && p.Step == 0)
            {
                p.Step = 1;
                if (!CanSpend(p, Sale(RoomKind.Cafe)))
                {
                    if (!Visit(p, RoomKind.Library)) Visit(p, RoomKind.Garden);
                    return;
                }
                if ((p.Id + Day) % 3 == 0 && Visit(p, RoomKind.Library)) return;
                if ((p.Id + Day) % 4 == 0 && Visit(p, RoomKind.Garden)) return;
                if (!Visit(p, RoomKind.Cafe) && !Visit(p, RoomKind.Garden)) Visit(p, RoomKind.Library);
            }
        }
    }
}
