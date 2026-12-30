using System;
using System.Collections.Generic;

namespace Floor.Simulation
{
    public enum RoomKind { Empty, Lobby, Home, Office, Shop, Cafe, Garden, Hotel, Library }
    public enum Activity { Away, Walking, Waiting, Riding, Home, Working, Shopping, Eating, Resting, Stairs, Sleeping }

    public sealed partial class Person
    {
        public int Id { get; internal set; }
        public string Name { get; internal set; } = "";
        public float X => Position / 1000f;
        public float Y => Height / 4f;
        public bool Visible => State != Activity.Away;
        public Activity State { get; internal set; }
        public int Happiness { get; internal set; } = 80;
        public string Story { get; internal set; } = "";
        public IReadOnlyList<string> Memories => memories;
        internal readonly List<string> memories = new List<string>(3);
        public int MetDay { get; internal set; }
        internal bool FlexToday;
        internal void Remember(int day, string story)
        {
            Story = story;
            if (memories.Count == 3) memories.RemoveAt(2);
            memories.Insert(0, $"Day {day} · {story}");
        }
        public int Floor => Origin / 2;
        public int Wing => Origin % 2;
        public RoomKind Role { get; internal set; }
        public int Destination => Target / 2;
        public int Wait { get; internal set; }
        public int Savings { get; internal set; } = 160;
        public int FriendId { get; internal set; }
        public bool Visitor => VisitId > 0;
        internal int Position, Height, Target, QueueTime, Step, Until, Leg, ScheduleDay;
        internal Activity Purpose;
        // A primary location for discussions and the directory, never a lease.
        internal int Origin => Visitor ? VisitId : WorksHere ? WorkId : HomeId;
    }

    public sealed class Lift
    {
        public float X => Position / 1000f;
        public float Y => Height / 4f;
        public int Load => Riders.Count;
        public bool Open { get; internal set; }
        public int Destination { get; internal set; }
        internal readonly List<Person> Riders = new List<Person>();
        internal readonly int Position;
        internal int Height, Direction, Pickup, Idle;
        internal Lift(int position) { Position = position; }
    }

    public sealed class Room
    {
        public RoomKind Kind { get; internal set; }
        public int Revenue { get; internal set; }
        public int LastRevenue { get; internal set; }
        public int Visits { get; internal set; }
        public bool Ready { get; internal set; }
        public bool Lined { get; internal set; }
        public int Noise { get; internal set; }
        public int Cost => Tower.Upkeep(Kind);
        public int Style { get; internal set; } = -1;
        public int Sign { get; internal set; }
        // Each name belongs to one of the 24 signs available in a full tower.
        static readonly string[] Names = {
            "Svala", "Birch", "Juniper", "Copper", "Fjord", "Fika", "Poppy", "Norr",
            "Alva", "Gull", "Willow", "Otter", "Vega", "Linden", "Saffron", "Moss",
            "Skipper", "Fern", "Finch", "Sol", "Skerry", "Fable", "Ember", "Clover"
        };
        static readonly string[] Trades = {
            "Architects", "Press", "Design", "Films", "Studio", "Shipping", "Maps", "Radio"
        };
        public string Trade => Kind == RoomKind.Office && Sign > 0 ? Trades[(Sign - 1) % Trades.Length] : "";
        public string PlaceName
        {
            get
            {
                if (Sign == 0) return "";
                string name = Names[Sign - 1];
                return Kind switch
                {
                    RoomKind.Office => name + " " + Trade,
                    RoomKind.Cafe => "Café " + name,
                    RoomKind.Shop => name + " Goods",
                    RoomKind.Library => name + " Library",
                    RoomKind.Garden => name + " Garden",
                    _ => "Hotel " + name
                };
            }
        }
        internal int Sales, Start, Balance;
        internal int Minutes => 1440 - Start;
    }

    public sealed partial class Tower
    {
        public const int MaxFloor = 12, UpgradePrice = 2400, LiftPrice = 4200, ConversionPrice = 850;
        public int Top { get; private set; } = -1;
        public int Cash { get; private set; } = 12000;
        public string Name { get; private set; } = "Solkajen";
        public bool Rename(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > 24 || name != name.Trim()) return false;
            bool readable = false;
            foreach (char c in name)
            {
                if (char.IsLetterOrDigit(c)) readable = true;
                else if (c != ' ' && !char.IsPunctuation(c) && !char.IsSymbol(c)) return false;
            }
            if (!readable) return false;
            Name = name;
            return true;
        }

        public int Day { get; private set; } = 1;
        public int Minute { get; private set; } = 390;
        public int Stars { get; private set; } = 1;
        public int Waiting { get; private set; }
        public int MaxWait { get; private set; }
        public int LastNet { get; private set; }
        public int LastIncome { get; private set; }
        public int LastExpenses { get; private set; }
        public int MeanWait => Trips == 0 ? 0 : totalWait / Trips;
        public int Trips { get; private set; }
        public int Capacity => (Upgraded ? 6 : 3) + (Transit == TransitPlan.WideCars ? 2 : 0);
        public bool Express { get; private set; }
        public bool Upgraded { get; private set; }
        public IReadOnlyList<Person> People => people;
        public IReadOnlyList<Lift> Lifts => lifts;
        public IReadOnlyList<string> Journal => journal;
        private readonly List<Person> people = new List<Person>();
        private readonly List<Lift> lifts = new List<Lift>();
        private readonly List<string> journal = new List<string>();
        private readonly Room[] rooms = new Room[(MaxFloor + 1) * 2];
        private int totalWait, nextId = 1;
        private int Now => Day * 1440 + Minute;

        public Tower()
        {
            for (int i = 0; i < rooms.Length; i++) rooms[i] = new Room();
        }

        public RoomKind KindAt(int floor, int wing)
            => floor < 0 || floor > MaxFloor || wing < 0 || wing > 1
                ? RoomKind.Empty : rooms[floor == 0 ? 0 : 2 * floor + wing].Kind;

        public Room RoomAt(int floor, int wing) => rooms[floor == 0 ? 0 : 2 * floor + wing];

        public static string Label(RoomKind kind) => kind switch
        {
            RoomKind.Lobby => "Lobby", RoomKind.Home => "Home",
            RoomKind.Office => "Office", RoomKind.Shop => "Shop",
            RoomKind.Cafe => "Café", RoomKind.Garden => "Winter garden",
            RoomKind.Hotel => "Hotel", RoomKind.Library => "Library",
            _ => "Vacant"
        };

        public static int Price(RoomKind kind) => kind switch
        {
            RoomKind.Lobby => 1600, RoomKind.Home => 1800,
            RoomKind.Office => 2200, RoomKind.Shop => 1500,
            RoomKind.Cafe => 1400, RoomKind.Garden => 1100,
            RoomKind.Hotel => 2600, RoomKind.Library => 1300, _ => 0
        };

        public static int Upkeep(RoomKind kind) => kind switch
        {
            RoomKind.Lobby => 110, RoomKind.Home => 60,
            RoomKind.Office => 130, RoomKind.Shop => 70,
            RoomKind.Cafe => 60, RoomKind.Garden => 40,
            RoomKind.Hotel => 180, RoomKind.Library => 55, _ => 0
        };
    }
}
