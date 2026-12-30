using System;

namespace Floor.Simulation
{
    // One visitor at noon every third day. The appointment belongs to game
    // time, so closing the game or loading a save never rolls another offer.
    public sealed partial class Tower
    {
        private int cityDay;
        private bool cityAlternative;
        private int VisitDay => Day - (Day - 1) % 3;
        private int VisitorKind => VisitDay / 3 % 3;
        public bool CityVisit => cityDay < VisitDay && HasTenant && Day < VisitDay + 2 &&
            (Day > VisitDay || Minute >= 720);
        public string VisitorTitle => VisitorKind == 0 ? "Architect" : VisitorKind == 1 ? "Fire inspector" : "Councillor";

        private HouseCard CityPage()
        {
            if (cityDay >= VisitDay) return new HouseCard(VisitorTitle, CityReport + $" Next visit on day {VisitDay + 3} at noon.");
            if (!HasTenant) return new HouseCard("City visitors", "Once you have tenants, visitors from the city will bring their plans to the lobby.");
            if (!CityVisit) return new HouseCard("City visitors", $"Next visit on day {(Day == VisitDay ? Day : VisitDay + 3)} at noon. Look for a visitor by the tower.");
            string token = "city-" + VisitDay;
            string by = $" Reply by the end of day {VisitDay + 1}.";
            return VisitorKind switch
            {
                0 => new HouseCard(VisitorTitle, $"Liv Falk · “I drew the view from floor {Top}. Can we hang the plans in the lobby or make a reading nook?”" + by,
                    token + "-a", "Show the plans", token + "-b", "Reading nook"),
                1 => new HouseCard(VisitorTitle, $"Noor Vik · “{people.Count} on the list. One big fire drill, or shall I bring a crew for smaller groups?”" + by,
                    token + "-a", "One big drill", token + "-b", "Bring the crew"),
                _ => new HouseCard(VisitorTitle, "Sam Dahl · “The quay fair needs a venue. Can we rent your lobby, or leave it to the neighbours?”" + by,
                    token + "-a", "Host the fair", token + "-b", "Local supper")
            };
        }

        public string CityTerms(bool alternative)
        {
            string idea = Ideas == 9 ? "Your idea bank is full." : "Gain one idea for Plans.";
            return VisitorKind switch
            {
                0 => alternative ? "Pay 220 kr for a bench and a shelf of books. Everyone who lives or works here gains 9 happiness."
                    : "Pin up Liv’s drawings for free. " + idea,
                1 => alternative ? "Pay 160 kr for small group drills. Everyone who lives or works here gains 5 happiness."
                    : "The interruption costs everyone who lives or works here 4 happiness. " + idea,
                _ => alternative ? "Share a meal in the lobby for free. Everyone who lives or works here gains 7 happiness."
                    : "The city pays 360 kr. Crowds cost everyone who lives or works here 6 happiness."
            };
        }

        private string CityReport => VisitorKind switch
        {
            0 => cityAlternative ? "Liv fitted a reading nook under the lobby stairs." : "Liv’s drawings drew quite a crowd in the lobby.",
            1 => cityAlternative ? "Noor’s crew ran small fire drills between shifts." : "Noor emptied the tower in one noisy drill.",
            _ => cityAlternative ? "The neighbours shared supper in the lobby." : "The city rented the lobby for the quay fair."
        };

        private string AnswerCity(string action)
        {
            if (!CityVisit) return "This visit has ended.";
            var page = CityPage();
            bool b = action == page.Alternative;
            if (!b && action != page.Action) return "That invitation has expired.";
            int fee = VisitorKind == 0 ? (b ? 220 : 0) : VisitorKind == 1 ? (b ? 160 : 0) : (b ? 0 : -360);
            int mood = VisitorKind == 0 ? (b ? 9 : 0) : VisitorKind == 1 ? (b ? 5 : -4) : (b ? 7 : -6);
            if (fee > 0)
            {
                string problem = CheckFunds(fee);
                if (problem != "") return problem;
            }
            cityDay = Day;
            cityAlternative = b;
            Cash -= fee;
            if (VisitorKind < 2 && !b) Ideas = Math.Min(9, Ideas + 1);
            foreach (var p in people)
            {
                if (p.Visitor) continue;
                if (mood < 0) Lose(p, VisitorKind == 1 ? Trouble.Drill : Trouble.Fair, -mood);
                else p.Happiness = Math.Min(100, p.Happiness + mood);
            }
            var witness = people.Find(p => !p.Visitor && p.Floor == Top) ?? people.Find(p => !p.Visitor);
            witness?.Remember(Day, CityReport);
            RefreshRents();
            Note(CityReport);
            return "";
        }
    }
}
