using System;

namespace Floor.Simulation
{
    // One card can recommend one legal command. The simulation recomputes
    // both the location and price when the command is actually issued.
    public sealed class HouseCard
    {
        public readonly string Title, Text, Action, Label, Alternative, OtherLabel;
        public HouseCard(string title, string text, string action = "", string label = "", string alternative = "", string otherLabel = "")
        {
            Title = title; Text = text; Action = action; Label = label; Alternative = alternative; OtherLabel = otherLabel;
        }
    }

    public sealed partial class Tower
    {
        public const int LiningPrice = 650, ControlsPrice = 1250, FlexCost = 45;
        public const int CityCard = 6, CardCount = 7;
        public bool Flex { get; private set; }
        public bool Controls { get; private set; }
        public int EnergyToday => energyMinutes / 60;
        public int SavedToday => Math.Min(BaseCosts, savedMinutes / 60);
        public int LastEnergy { get; private set; }
        public int LastSaving { get; private set; }
        public int LastPeak { get; private set; }
        public string Paper { get; private set; } = "";
        private int energyMinutes, savedMinutes, flexMinutes;
        private int FlexBill => (flexMinutes * FlexCost + 1439) / 1440;
        private int OfficeCount
        {
            get
            {
                int count = 0;
                foreach (var p in people) if (p.Role == RoomKind.Office) count++;
                return count;
            }
        }

        // Game units, not an engineering calculation. Upkeep already includes the
        // normal energy bill. Only measured savings change the midnight settlement.
        private void Measure()
        {
            if (!HasTenant) return;
            if (Flex) flexMinutes++;
            int power = 2 + lifts.Count;
            int saving = 0;
            for (int id = 2; id < rooms.Length; id++)
            {
                var kind = rooms[id].Kind;
                if (kind == RoomKind.Empty) continue;
                bool business = kind == RoomKind.Cafe || kind == RoomKind.Shop || kind == RoomKind.Office;
                bool closed = business && (Minute < 360 || Minute >= 1260);
                power += business ? 4 : 2;
                if (Controls && closed) saving += 2;
            }
            if (Roof == RoofPlan.Solar && Minute >= 540 && Minute < 1020)
                saving += Math.Min(8, power - saving);
            energyMinutes += power - saving;
            savedMinutes += saving;
        }

        public bool NewFriendshipToday => people.Exists(p => p.FriendId != 0 && p.MetDay == Day);

        private void Publish()
        {
            LastEnergy = EnergyToday;
            LastSaving = SavedToday;
            LastPeak = MaxWait;
            int visits = 0;
            foreach (Room r in rooms) if (Sale(r.Kind) > 0) visits += r.Visits;
            Person? pair = people.Find(p => p.FriendId != 0 && p.MetDay == Day);
            Person? friend = pair == null ? null : people.Find(p => p.Id == pair.FriendId);
            string caption = pair != null && friend != null
                ? $"{pair.Name} and {friend.Name} became friends."
                : LastPeak >= 12 ? $"One neighbour waited {LastPeak} minutes for a lift."
                : visits > 0 ? $"The shop and café doorbells rang {visits} times."
                : people.Count == 0 ? "The letterboxes are still empty." : $"The lifts made {Trips} trips today.";
            if (cityDay == Day) caption = CityReport;
            if (FollowUp != "") caption = FollowUp;
            if (EveningDay == Day) caption = EveningReport;
            Paper = $"Day {Day} · {caption} Net {LastNet} kr. Energy {LastEnergy} kWh.";
            energyMinutes = savedMinutes = flexMinutes = 0;
        }

        private int UnlinedHome()
        {
            int best = -1;
            for (int i = 2; i < rooms.Length; i++)
            {
                var r = rooms[i];
                if (r.Kind == RoomKind.Home && !r.Lined && r.Noise >= 12 && Occupants(i) > 0 &&
                    (best < 0 || r.Noise > rooms[best].Noise)) best = i;
            }
            return best;
        }

        public int RecommendedCard => Pending && (Mail == Letter.None || Mail == Letter.Neighbours) ? CaseCard :
            Mail != Letter.None ? PostCard : CityVisit ? CityCard : UnlinedHome() >= 0 ? 1 :
            !Flex && Math.Max(LastPeak, MaxWait) >= 8 && OfficeCount > 0 ? 2 : 0;

        public HouseCard House(int index)
        {
            switch (index)
            {
                case PostCard: return LetterCard();
                case CaseCard: return CurrentCase();
                case CityCard: return CityPage();
                case 1:
                    int id = UnlinedHome();
                    if (id < 0) return new HouseCard("Noise", LoudHome
                        ? "Noise still gets through. Try a winter garden next door."
                        : "No noise complaints. A winter garden can buffer homes from shops.");
                    var resident = people.Find(p => p.HomeId == id);
                    string side = id % 2 == 0 ? "left" : "right";
                    return new HouseCard("House meeting", $"{resident?.Name}, floor {id/2} {side} · “I hear every chair scrape.” Soundproofing cuts noise and raises rent.",
                        "line-" + id, "Soundproof · 650 kr");
                case 2:
                    var worker = people.Find(p => p.Role == RoomKind.Office);
                    if (worker == null) return new HouseCard("Office hours", "No offices yet. Flexible hours are for office staff.");
                    return Flex ? new HouseCard("Office hours", "Office staff now start and finish at different times. Yesterday’s longest wait was " + LastPeak + " min.",
                            "flex-off", "End flexitime")
                        : new HouseCard("Office hours", $"{worker.Name} · “What if we staggered our shifts?” Spread out lift trips for {OfficeCount} staff from tomorrow.",
                            "flex-on", "Flexitime · 45 kr/day");
                case 3:
                    string meter = $"Today {EnergyToday} kWh. ";
                    bool business = Array.Exists(rooms, r => r.Kind == RoomKind.Office || Sale(r.Kind) > 0);
                    if (Controls) return new HouseCard("Energy", meter + $"Savings of {SavedToday} kr today and {LastSaving} kr yesterday reduce running costs.");
                    if (!business) return new HouseCard("Energy", meter + "Build an office, shop or café to manage heating and lighting at night.");
                    return new HouseCard("Energy", meter + "Dim lights and lower heating from 21:00 to 06:00. Save 18 kr per business each full night.",
                        "controls", "Night mode · 1,250 kr");
                default:
                    return new HouseCard("The Quay Times", Paper.Length > 0 ? Paper :
                        "First issue at midnight. Browse the house meeting, office hours and energy use.");
            }
        }

        public string Decide(string action)
        {
            if (string.IsNullOrEmpty(action)) return "Choose an action.";
            if (action.StartsWith("city-", StringComparison.Ordinal)) return AnswerCity(action);
            if (action.StartsWith("case-", StringComparison.Ordinal)) return Resolve(action);
            if (action.StartsWith("post-", StringComparison.Ordinal)) return Reply(action);
            if (action == "controls" && House(3).Action == action)
            {
                string error = CheckFunds(ControlsPrice);
                if (error.Length != 0) return error;
                Cash -= ControlsPrice;
                Controls = true;
                Note("Night mode starts at 21:00.");
                return "";
            }
            if ((action == "flex-on" || action == "flex-off") && House(2).Action == action)
            {
                Flex = !Flex;
                Revisit();
                Note(Flex ? "Offices adopt flexible hours." : "Offices return to fixed hours.");
                return "";
            }
            int id = UnlinedHome();
            if (id < 0 || action != "line-" + id) return "This offer has expired.";
            string missing = CheckFunds(LiningPrice);
            if (missing.Length != 0) return missing;
            Cash -= LiningPrice;
            rooms[id].Lined = true;
            RefreshRents();
            foreach (Person p in people)
                if (p.HomeId == id)
                {
                    p.Happiness = Math.Min(100, p.Happiness + 6);
                    p.Remember(Day, "They listened at the meeting. We have soundproof walls now.");
                }
            Note("The neighbours on floor " + id/2 + " got soundproofing.");
            return "";
        }

        // Stagger start and finish together. Fixed for the day even if a player
        // changes policy mid-shift. Prevent a second commute or an abrupt exit.
        private int WorkShift(Person p)
        {
            int shift = (p.Id * 19 + Day * 7) % 31;
            return p.FlexToday && p.Role == RoomKind.Office ? shift + (p.Id % 4) * 32 : shift;
        }
    }
}
