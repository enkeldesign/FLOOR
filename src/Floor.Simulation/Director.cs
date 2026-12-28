using System;

namespace Floor.Simulation
{
    public enum Letter { None, Transit, Roof, Neighbours }
    public enum TransitPlan { None, WideCars, Stairs }
    public enum RoofPlan { None, Glasshouse, Solar }
    public enum Gathering { None, Lanterns, Postcards }

    public sealed partial class Tower
    {
        public const int PostCard = 4;
        public TransitPlan Transit { get; private set; }
        public RoofPlan Roof { get; private set; }
        public Gathering Evening { get; private set; }
        public int EveningDay { get; private set; }
        public int EveningCount { get; private set; }
        public int StairTrips { get; private set; }
        public int FloorLimit => Transit == TransitPlan.None ? 8 : Roof == RoofPlan.None ? 10 : MaxFloor;
        public bool IsLit => Evening == Gathering.Lanterns && EveningDay == Day && Minute >= 1140 && Minute < 1320;
        private int permitDay, evenings;
        private bool Full
        {
            get
            {
                if (Top != FloorLimit) return false;
                for (int i = 2; i < (Top + 1) * 2; i++)
                    if (rooms[i].Kind == RoomKind.Empty) return false;
                return true;
            }
        }

        // Story triggers observe the world. Reading a letter never advances it.
        public Letter Mail
        {
            get
            {
                if (Full && Transit == TransitPlan.None) return Letter.Transit;
                if (Full && Roof == RoofPlan.None) return Letter.Roof;
                if (Transit != TransitPlan.None && Day >= permitDay + 2 && Day >= EveningDay + 4 &&
                    people.Exists(p => !p.Visitor && p.FriendId != 0)) return Letter.Neighbours;
                return Letter.None;
            }
        }

        private Person? Correspondent(Letter kind)
        {
            int n = people.Count;
            for (int i = 0; i < n; i++)
            {
                Person p = people[(i + evenings * 7) % n];
                if (!p.Visitor && (kind != Letter.Neighbours || p.FriendId != 0)) return p;
            }
            return null;
        }

        // The key changes when the speaker or either of the legal options changes.
        // Old actions and delayed narration cannot spend money on a different vote.
        public string LetterKey
        {
            get
            {
                Letter kind = Mail;
                if (kind == Letter.None) return "";
                var p = Correspondent(kind);
                return $"post-{(int)kind}-{p?.Id ?? 0}-{p?.FriendId ?? 0}-{permitDay}-{evenings}";
            }
        }

        public string PostStatus
        {
            get
            {
                if (Mail == Letter.Transit) return "Check your post for two ways to reach floors 9 and 10.";
                if (Mail == Letter.Roof) return "Choose a roof in your mail to build up to floor 12.";
                if (Mail == Letter.Neighbours) return "Two friends have sent you a letter.";
                if (EveningDay > Day || (EveningDay == Day && Minute < 1140))
                    return (Evening == Gathering.Lanterns ? "Lantern night" : "Postcard night") +
                        (EveningDay == Day ? " today" : " tomorrow") + " at 19:00.";
                if (EveningDay == Day) return EveningReport;
                if (Top < 8 || Transit == TransitPlan.None) return "Fill every room up to floor 8 to get your first letter.";
                if (Roof == RoofPlan.None) return "Fill the tower to floor 10 to choose a roof and add two floors.";
                if (!Full) return "Build up to floor 12. Friends in the tower can invite you to an evening together.";
                return "Check here for new ideas from friends in the tower.";
            }
        }

        private string EveningReport => Evening == Gathering.Lanterns
            ? $"Lantern night at Solkajen! {EveningCount} neighbours lit up their windows."
            : $"Friends in the tower received {EveningCount} handwritten postcards.";

        private HouseCard LetterCard()
        {
            Letter kind = Mail;
            if (kind == Letter.None)
            {
                string detail = "";
                if (Roof == RoofPlan.Glasshouse) detail = "The glasshouse adds 5 happiness points a day. ";
                if (Roof == RoofPlan.Solar) detail = "The solar roof produces up to 64 kWh a day. ";
                return new HouseCard("Tower mail", detail + PostStatus);
            }
            var p = Correspondent(kind);
            string author = p?.Name ?? "The caretaker";
            string id = LetterKey;
            if (kind == Letter.Transit)
            {
                string wait = LastPeak > 0 ? $"Yesterday’s longest wait was {LastPeak} min." : "Every room is full.";
                return new HouseCard("Two more floors", $"{author} · {wait} How will we get to floors 9 and 10? Choose a plan for the whole tower.",
                    id+"-a", "Lifts +2 · 6,400 kr", id+"-b", "Stairs · 3,800 kr");
            }
            if (kind == Letter.Roof)
                return new HouseCard("Above the clouds", $"{author} · Floors 11 and 12 need a new roof. Shall we grow citrus trees or catch the sun?",
                    id+"-a", "Glasshouse · 8,000 kr", id+"-b", "Solar · 9,600 kr");

            var friend = people.Find(other => other.Id == p!.FriendId);
            string since = p!.MetDay > 0 ? $" since day {p.MetDay}" : "";
            string company = $"{p.Name} and {friend?.Name}, friends{since}.";
            string wish = evenings % 3 == 0 ? "Shall we light up the tower or send postcards?"
                : evenings % 3 == 1 ? "We’d like to thank everyone who kept us company in the queue."
                : "Do you remember when we first met?";
            return new HouseCard("A night together", company + " “" + wish + "”",
                id+"-a", "Lanterns · 1,400 kr", id+"-b", "Postcards · Free");
        }

        public string LetterTerms(bool second)
        {
            switch (Mail)
            {
                case Letter.Transit: return second
                    ? "3,800 kr. Three in four take the stairs for up to two floors. Opens floors 9 and 10. Permanent choice."
                    : "6,400 kr. Each lift holds two more people. Opens floors 9 and 10. Permanent choice.";
                case Letter.Roof: return second
                    ? "9,600 kr. Save up to 64 kr a day with solar panels. Opens floors 11 and 12. Permanent choice."
                    : "8,000 kr. Residents and staff gain 5 happiness points daily. Opens floors 11 and 12. Permanent choice.";
                case Letter.Neighbours:
                    string when = Minute < 1140 ? "today" : "tomorrow";
                    return second ? $"Free. Everyone with a friend gets a postcard and 6 happiness points {when} at 19:00."
                        : $"1,400 kr. Lanterns light up {when} at 19:00. Residents and staff gain 10 happiness points.";
                default: return "";
            }
        }

        private string Reply(string action)
        {
            var card = LetterCard();
            var kind = Mail;
            if (kind == Letter.None || (action != card.Action && action != card.Alternative))
                return "This letter has expired.";
            bool b = action == card.Alternative;
            int price = kind == Letter.Transit ? (b ? 3800 : 6400) :
                kind == Letter.Roof ? (b ? 9600 : 8000) : (b ? 0 : 1400);
            string error = price == 0 ? "" : CheckFunds(price);
            if (error != "") return error;
            var author = Correspondent(kind);
            Cash -= price;
            string result;
            if (kind == Letter.Neighbours)
            {
                Evening = b ? Gathering.Postcards : Gathering.Lanterns;
                EveningDay = Day + (Minute < 1140 ? 0 : 1);
                EveningCount = 0;
                evenings++;
                result = b ? "We’re writing postcards to each other." : "We’re putting lanterns in the windows.";
            }
            else
            {
                permitDay = Day;
                if (kind == Letter.Transit)
                {
                    Transit = b ? TransitPlan.Stairs : TransitPlan.WideCars;
                    result = b ? "The stairs are ready. Build on floor 9!" : "Bigger lifts! Build on floor 9.";
                }
                else
                {
                    Roof = b ? RoofPlan.Solar : RoofPlan.Glasshouse;
                    result = b ? "Solar roof ready. Build on floor 11!" : "Citrus trees on the roof! Build on floor 11.";
                }
            }
            author?.Remember(Day, result);
            Note(result);
            return "";
        }

        private void Gather()
        {
            if (Day != EveningDay || Minute != 1140) return;
            foreach (var p in people)
            {
                bool light = Evening == Gathering.Lanterns;
                if (light ? p.Visitor : p.FriendId == 0) continue;
                EveningCount++;
                p.Happiness = Math.Min(100, p.Happiness + (light ? 10 : 6));
                string entry = light ? "We lit lanterns all along the quay." :
                    $"Got a postcard from {NameFor(p.FriendId)}.";
                p.Remember(Day, entry);
            }
            Note(EveningReport);
            RefreshRents();
        }
    }
}
