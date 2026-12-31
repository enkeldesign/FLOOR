using System;
using System.Collections.Generic;

namespace Floor.Simulation
{
    public sealed partial class Person
    {
        public const int Elsewhere = 0, Remote = -1, Looking = -2;
        public int HouseholdId { get; internal set; }
        public int HomeId { get; internal set; }
        public int WorkId { get; internal set; }
        public int VisitId { get; internal set; }
        public bool Resident => HomeId > 0;
        public bool WorksHere => WorkId > 0;
        public bool Seeking => WorkId == Looking;
        internal int LostDay;
    }

    // Historical addresses are labels only. They never hold a seat or a lease.
    public sealed class FormerNeighbour
    {
        public int Id { get; internal set; }
        public string Name { get; internal set; } = "";
        public int Day { get; internal set; }
        public string Address { get; internal set; } = "";
        public string Memory { get; internal set; } = "";
        public int Savings { get; internal set; }
        public int HouseholdId { get; internal set; }
        public int FriendId { get; internal set; }
    }

    public sealed partial class Tower
    {
        private int nextHousehold = 1;
        private const int ArchiveLimit = 48;
        private readonly List<FormerNeighbour> former = new List<FormerNeighbour>();
        public IReadOnlyList<FormerNeighbour> Former => former;
        public static string Address(int id) => $"floor {id / 2} {(id % 2 == 0 ? "left" : "right")}";
        public int Occupants(int home)
        {
            int n = 0;
            foreach (var p in people) if (p.HomeId == home && p.Resident) n++;
            return n;
        }
        public int Vacancies(int id)
        {
            if (id < 2 || id >= rooms.Length) return 0;
            int capacity = rooms[id].Kind switch
            {
                RoomKind.Office => 8,
                RoomKind.Cafe or RoomKind.Shop or RoomKind.Hotel => 1,
                _ => 0
            };
            foreach (var p in people) if (p.WorkId == id) capacity--;
            return capacity;
        }

        // Old snapshots and brand new tenants use the same deterministic split.
        private void SetFirstAddress(Person p, int id, RoomKind kind, bool visitor)
        {
            p.Role = kind;
            if (visitor) { p.VisitId = id; return; }
            if (kind == RoomKind.Home)
            {
                p.HomeId = id;
                p.WorkId = p.Id % 3 == 0 ? Person.Remote : Person.Elsewhere;
                if (Occupants(id) == 1)
                {
                    p.HouseholdId = people.Find(a => a.HomeId == id)!.HouseholdId;
                    return;
                }
            }
            else p.WorkId = id;
            p.HouseholdId = nextHousehold++;
        }

        public string ShareHousehold(int personId, int withId)
        {
            Person? p = people.Find(a => a.Id == personId);
            if (p == null || !p.Resident) return "Choose someone who lives here.";
            if (withId == 0)
            {
                if (!HasHousemate(p)) return "Already keeping a separate budget.";
                p.HouseholdId = nextHousehold++;
                p.Remember(Day, "Started keeping my own budget.");
            }
            else
            {
                Person? other = people.Find(a => a.Id == withId);
                if (other == null || other.HomeId != p.HomeId || other.HouseholdId == p.HouseholdId)
                    return "Choose a separate household in the same flat.";
                p.HouseholdId = other.HouseholdId;
                p.Remember(Day, "Started sharing bills with " + other.Name + ".");
                other.Remember(Day, "Started sharing bills with " + p.Name + ".");
            }
            return "";
        }

        private bool HasHousemate(Person p) => people.Exists(a => a != p && a.HouseholdId == p.HouseholdId);
        public string MoveHome(int personId, int home)
        {
            var p = people.Find(a => a.Id == personId);
            if (p == null || p.Visitor || p.HomeId == home) return "Choose another home.";
            if (home != Person.Elsewhere && (home < 2 || home >= rooms.Length ||
                rooms[home].Kind != RoomKind.Home || Occupants(home) >= 4)) return "That flat has no space.";
            if (home == Person.Elsewhere && !p.WorksHere) Leave(p);
            else Relocate(p, home);
            RefreshRents();
            return "";
        }

        private void Relocate(Person p, int home)
        {
            if (HasHousemate(p)) p.HouseholdId = nextHousehold++;
            p.HomeId = home;
            string change = home == 0 ? "Moved across the river and kept my job." : "Moved to " + Address(home) + ".";
            p.Remember(Day, change);
            Note(p.Name + (home == 0 ? " now commutes here." : " moved to " + Address(home) + "."));
            // Someone already at work can finish the shift before going to their new home.
            if (p.WorksHere && p.Purpose == Activity.Working) return;
            if (p.WorkId == Person.Elsewhere && p.Purpose == Activity.Away && p.Step > 0) return;
            Reroute(p, home, p.Resident ? Activity.Home : Activity.Away);
        }

        public string TakeJob(int personId, int work)
        {
            var p = people.Find(a => a.Id == personId);
            if (p == null || !p.Resident || work == p.WorkId) return "Choose another job for a resident.";
            if (work != Person.Remote && work != Person.Elsewhere && Vacancies(work) < 1)
                return "There’s no vacancy here.";
            Assign(p, work);
            RefreshRents();
            return "";
        }

        private void Assign(Person p, int work)
        {
            // A proposal can follow a manager across the landing, but never
            // to a different employer, even if the new job is also in an office.
            if (speaker == p.Id && (Case == CaseKind.Rush || Case == CaseKind.Baking) &&
                (work <= 0 || rooms[work].Sign != rooms[p.WorkId].Sign)) Withdraw();
            p.WorkId = work;
            p.Role = p.WorksHere ? rooms[work].Kind : RoomKind.Home;
            p.LostDay = p.Seeking ? Day : 0;
            p.Step = 0;
            p.FlexToday = Flex || TrialShifts;
            string change = p.Seeking ? "Lost my job when the business closed." :
                p.WorksHere ? "Started at the " + Label(p.Role).ToLowerInvariant() + " on " + Address(work) + "." :
                work == Person.Remote ? "Started working from home." : "Found work across the river.";
            p.Remember(Day, change);
            Note(p.Name + " · " + change);
            Reroute(p, p.HomeId, Activity.Home);
        }

        private void GoHome(Person p) => Depart(p, p.HomeId, p.Resident ? Activity.Home : Activity.Away);

        private void Reroute(Person p, int id, Activity purpose)
        {
            p.Wait = 0;
            if (p.State == Activity.Riding || p.State == Activity.Stairs)
            {
                // Leg stays fixed until the doors open or the flight ends.
                if (p.Target != id) EndJourney(p, false);
                p.Target = id;
                p.Purpose = purpose;
            }
            else if (p.State != purpose || p.Target != id) Depart(p, id, purpose);
            foreach (var car in lifts) if (car.Pickup == p.Id) car.Pickup = 0;
            CountQueue();
        }

        private void Leave(Person p)
        {
            EndJourney(p, false);
            foreach (var history in journeys)
                foreach (var run in history) run.First.Remove(p.Id);
            former.Insert(0, new FormerNeighbour
            {
                Id = p.Id, Name = p.Name, Day = Day, Savings = p.Savings, HouseholdId = p.HouseholdId,
                FriendId = p.FriendId, Address = Label(p.Role) + " · " + Address(p.Origin),
                Memory = p.memories.Count == 0 ? p.Story : p.memories[0]
            });
            if (former.Count > ArchiveLimit) former.RemoveAt(ArchiveLimit);
            foreach (var car in lifts)
            {
                car.Riders.Remove(p);
                if (car.Pickup == p.Id) car.Pickup = 0;
            }
            people.Remove(p);
            Farewell(p);
            CountQueue();
        }

        private void Vacate(int id)
        {
            if (padHome == id) padHome = 0;
            // A lease can end without erasing a job, and vice versa.
            foreach (var p in people.ToArray())
            {
                if (p.WorkId == id && p.Resident) Assign(p, Person.Looking);
                else if (p.HomeId == id && p.WorksHere) Relocate(p, Person.Elsewhere);
                else if (p.Origin == id) Leave(p);
                else if (p.Target == id)
                {
                    Reroute(p, p.Origin, p.WorksHere ? Activity.Working : Activity.Home);
                    p.Story = "Had to turn back when the place closed.";
                }
            }
            if (!people.Exists(p => p.Role == RoomKind.Office)) Flex = false;
        }
    }
}
