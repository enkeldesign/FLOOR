using System;

namespace Floor.Simulation
{
    // Each row is a path. Room plans unlock a design, service plans take
    // effect across the house. No timers run while the game is closed.
    public enum PlanKind { Hotel, Laundry, Library, Classes, Interchange, Dispatch }

    public sealed partial class Tower
    {
        public const int PlanCount = 6;
        public int Ideas { get; private set; }
        private int plans;
        public int Transfers { get; private set; }
        public bool Learned(PlanKind kind) => (uint)kind < PlanCount && (plans & (1 << (int)kind)) != 0;
        public bool SkyLobby => Express && Learned(PlanKind.Interchange);
        public int Junction { get; private set; } = 4;
        public static string PlanName(PlanKind kind) => kind switch
        {
            PlanKind.Hotel => "Quay hotel", PlanKind.Laundry => "Laundry",
            PlanKind.Library => "Library", PlanKind.Classes => "Night school",
            PlanKind.Interchange => "Sky lobby", PlanKind.Dispatch => "Rush dispatch",
            _ => ""
        };
        public static string Benefit(PlanKind kind) => kind switch
        {
            PlanKind.Hotel => "Build a hotel for 2,600 kr. Three guests can pay 225 kr each night. A housekeeper travels in to reset the rooms.",
            PlanKind.Laundry => "The laundry handles a fourth bed in every hotel. The extra guest can check in this evening.",
            PlanKind.Library => "Build a library for 1,300 kr. It buffers noise. Readers gain 10 happiness and the tower earns 15 kr per visit.",
            PlanKind.Classes => "A library with at least one reader earns the tower one extra idea at midnight. One bonus per day.",
            PlanKind.Interchange => "With express on, both lifts stop at your first express floor. Change there between zones instead of going down to the lobby.",
            PlanKind.Dispatch => "From 15:00 to 18:00 an idle lift B waits upstairs for the rush home. A stays near the entrance.",
            _ => ""
        };
        public static int IdeaCost(PlanKind kind) => (int)kind % 2 + 1;
        public static int StarCost(PlanKind kind) => kind switch
        {
            PlanKind.Library => 1, PlanKind.Hotel or PlanKind.Classes => 2,
            PlanKind.Dispatch => 4, _ => 3
        };
        public string Requirement(PlanKind kind)
        {
            if ((uint)kind >= PlanCount) return "Choose a plan.";
            if (Learned(kind)) return "Already unlocked";
            if ((int)kind % 2 == 1 && !Learned(kind - 1)) return "First unlock " + PlanName(kind - 1);
            if (Stars < StarCost(kind)) return $"Needs {StarCost(kind)} stars";
            if (Ideas < IdeaCost(kind)) return $"Needs {IdeaCost(kind)} " + (IdeaCost(kind) == 1 ? "idea" : "ideas");
            return "";
        }

        public string Research(PlanKind kind)
        {
            string error = Requirement(kind);
            if (error != "") return error;
            Ideas -= IdeaCost(kind);
            plans |= 1 << (int)kind;
            Note(PlanName(kind) + " unlocked." +
                (kind == PlanKind.Hotel || kind == PlanKind.Library ? " Find it in Build." : ""));
            return "";
        }

        private void EarnIdeas()
        {
            int amount = LastNet > 0 ? 1 : 0;
            if (Learned(PlanKind.Classes) && Array.Exists(rooms, r => r.Kind == RoomKind.Library && r.Visits > 0))
                amount++;
            Ideas = Math.Min(9, Ideas + amount);
        }

        public int Beds => Learned(PlanKind.Laundry) ? 4 : 3;
        public const int NightRate = 225;
        // A newly fitted room is ready for its first guests. After a stay the
        // housekeeper has to reach the rooms after check-out before they reopen.
        private void HotelDay(Person p)
        {
            Room hotel = rooms[p.Origin];
            if (!p.Visitor)
            {
                if ((p.State == Activity.Away || p.State == Activity.Home) && Minute >= 555 && Minute < 900)
                    Depart(p, p.Origin, Activity.Working);
                if (p.State != Activity.Working) return;
                if (Minute >= 900) GoHome(p);
                else if (Minute >= 600 && !hotel.Ready)
                {
                    hotel.Ready = true;
                    p.Story = "Made the beds and left a sprig of pine on each pillow.";
                }
                return;
            }
            if (p.State == Activity.Sleeping && Minute >= 430 + p.Id % 60 && Minute < 900)
            {
                Depart(p, 0, Activity.Away);
                return;
            }
            if (p.State == Activity.Away && p.Step == 0 && hotel.Ready && hotel.Visits < Beds &&
                Minute >= 960 + (p.Id * 19 + Day) % 126 && Minute < 1260)
            {
                p.Step = 1;
                Depart(p, p.Origin, Activity.Sleeping);
            }
        }

        private void CheckIn(Person p, Room hotel)
        {
            if (!hotel.Ready || hotel.Visits >= Beds || Minute < 960 || Minute >= 1320 || p.Savings < NightRate)
            {
                Depart(p, 0, Activity.Away);
                return;
            }
            p.Savings -= NightRate;
            hotel.Visits++;
            hotel.Sales += NightRate;
            hotel.Revenue += NightRate;
            p.Story = "Checked in for the night. A little boat is crossing the river.";
        }
    }
}
