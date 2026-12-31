using System;

namespace Floor.Simulation
{
    public enum Service { Oldest, Lobby, Down, Nearest, Connections }

    public sealed class Shift
    {
        public Service Service { get; internal set; }
        public int Trips { get; internal set; }
        public int Minutes { get; internal set; }
        public int Quick { get; internal set; }
        public int LastTrips { get; internal set; }
        public int LastMinutes { get; internal set; }
        public int LastQuick { get; internal set; }

        internal void Close()
        {
            LastTrips = Trips; LastMinutes = Minutes; LastQuick = Quick;
            Trips = Minutes = Quick = 0;
        }
    }

    public sealed partial class Tower
    {
        public const int GoodWait = 7;
        private readonly Shift[] shifts = { new Shift(), new Shift(), new Shift(), new Shift() };
        public Shift ServiceAt(int band) => shifts[band];
        public int CurrentShift => Band(Minute);
        public int PriorityCall { get; private set; }
        // Like other feedback, the boarding receipt is transient. Only the
        // pending request and its effect on the shift totals belong in a save.
        public string CallResult { get; private set; } = "";

        public string Schedule(int band, int mode)
        {
            if ((uint)band >= shifts.Length || (uint)mode > (uint)Service.Connections) return "Choose a service period and route.";
            shifts[band].Service = (Service)mode;
            return "";
        }

        public string Zone(int boundary)
        {
            if (!Express || boundary < 2 || boundary > Top) return "Choose an express stop above floor 1.";
            Junction = boundary;
            foreach (Lift car in lifts) car.Pickup = 0;
            return "";
        }

        // A request belongs to a particular passenger, never a later occupant
        // of the same queue. Replacing it trades one waiting group for another.
        public string Call(int id)
        {
            if (id != 0 && !people.Exists(p => p.Id == id && p.State == Activity.Waiting))
                return "That passenger has already left the queue.";
            CallResult = "";
            PriorityCall = id;
            return "";
        }

        public int NextFloor(Person p) => p.State == Activity.Waiting ? NextLeg(p) : p.Destination;

        private int Rank(Lift car, Person p)
        {
            if (p.Id == PriorityCall) return -2;
            if (p.Wait >= 24) return -1;
            return shifts[CurrentShift].Service switch
            {
                Service.Lobby => p.Height == 0 ? 0 : 1,
                Service.Down => p.Height > NextLeg(p) * 4 ? 0 : 1,
                Service.Nearest => Math.Abs(car.Height - p.Height),
                Service.Connections => p.Travelling?.Boardings > 0 ? 0 : 1,
                _ => 0
            };
        }

        private bool Earlier(Lift car, Person p, Person? first)
        {
            if (first == null) return true;
            int order = Rank(car, p) - Rank(car, first);
            return order < 0 || (order == 0 && p.QueueTime < first.QueueTime);
        }

        private void RecordRide(Person p, int floor, Lift car)
        {
            if (p.Travelling != null)
            {
                if (p.Travelling.Boardings == 0) p.Travelling.FirstWait = p.Wait;
                p.Travelling.Boardings++;
                p.Travelling.Wait += p.Wait;
            }
            int before = p.Happiness;
            var shift = shifts[CurrentShift];
            shift.Trips++;
            shift.Minutes += p.Wait;
            if (p.Wait > GoodWait)
            {
                Lose(p, Trouble.Lift, Math.Min(16, p.Wait / 3), floor, p.Leg, p.Wait);
                p.Story = "Waited " + p.Wait + " min for the lift to floor " + p.Leg + ".";
            }
            else
            {
                shift.Quick++;
                int gain = p.Happiness < 60 && (p.Loss == Trouble.Lift || p.Loss == Trouble.None) ? 6 : 1;
                p.Happiness = Math.Min(100, p.Happiness + gain);
                if (gain > 1)
                {
                    p.Relief = true;
                    p.Story = $"Only {p.Wait} min to catch the lift this time. I made it!";
                }
            }
            if (p.Id == PriorityCall)
            {
                string letter = car == lifts[0] ? "A" : "B";
                int change = p.Happiness - before;
                string effect = change == 0 ? "" : $" · {change:+0;-0} happiness";
                CallResult = $"{p.Name} boarded lift {letter} after {p.Wait} min{effect}.";
            }
        }
    }
}
