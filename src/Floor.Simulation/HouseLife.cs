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
        public const int CardCount = 5;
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
                ? $"{pair.Name} och {friend.Name} lärde känna varandra i kön."
                : LastPeak >= 12 ? $"Den längsta hisskön kostade en granne {LastPeak} minuter."
                : visits > 0 ? $"Dörrklockan ringde {visits} gånger hos husets handlare."
                : people.Count == 0 ? "Än står brevlådorna tomma." : $"På ett dygn blev det {Trips} hissresor.";
            if (EveningDay == Day) caption = EveningReport;
            Paper = $"Dag {Day} · {caption} Netto {LastNet} kr. Energi {LastEnergy} kWh.";
            energyMinutes = savedMinutes = flexMinutes = 0;
        }

        private int UnlinedHome()
        {
            int best = -1;
            for (int i = 2; i < rooms.Length; i++)
            {
                var r = rooms[i];
                if (r.Kind == RoomKind.Home && !r.Lined && r.Noise >= 12 &&
                    (best < 0 || r.Noise > rooms[best].Noise)) best = i;
            }
            return best;
        }

        public int RecommendedCard => Mail != Letter.None ? PostCard : UnlinedHome() >= 0 ? 1 :
            !Flex && Math.Max(LastPeak, MaxWait) >= 8 && OfficeCount > 0 ? 2 : 0;

        public HouseCard House(int index)
        {
            switch (index)
            {
                case PostCard: return LetterCard();
                case 1:
                    int id = UnlinedHome();
                    if (id < 0) return new HouseCard("Ljudmiljö", LoudHome
                        ? "Det hörs genom isoleringen. En vinterträdgård i ett angränsande rum hjälper."
                        : "Inga bullerärenden. Lägg gärna en vinterträdgård mellan bostäder och handel.");
                    var resident = people.Find(p => p.Origin == id);
                    string side = id % 2 == 0 ? "vänster" : "höger";
                    return new HouseCard("Husmöte", $"{resident?.Name}, plan {id/2} {side} · ”Jag hör varje stol som flyttas.” Isolering dämpar ljudet och höjer hyran.",
                        "line-" + id, "Isolera · 650 kr");
                case 2:
                    var worker = people.Find(p => p.Role == RoomKind.Office);
                    if (worker == null) return new HouseCard("Arbetstider", "Inga kontor i huset. Flex aktiveras för kontorsanställda.");
                    return Flex ? new HouseCard("Arbetstider", "Kontoren sprider ut arbetsdagens start och slut. Jämför kön med gårdagens längsta väntan på " + LastPeak + " min.",
                            "flex-off", "Sluta med flex")
                        : new HouseCard("Arbetstider", $"{worker.Name} · ”Vi kan börja i omgångar.” Flex sprider ut resorna för {OfficeCount} anställda från nästa morgon.",
                            "flex-on", "Inför flex · 45 kr/dygn");
                case 3:
                    string meter = $"I dag {EnergyToday} kWh. ";
                    bool business = Array.Exists(rooms, r => r.Kind == RoomKind.Office || Sale(r.Kind) > 0);
                    if (Controls) return new HouseCard("Energikoll", meter + $"Huset sparar {SavedToday} kr i dag. I går sparade huset {LastSaving} kr. Lägre drift syns i kassan.");
                    if (!business) return new HouseCard("Energikoll", meter + "Med kontor, butik eller kafé kan du styra värme och ljus på natten.");
                    return new HouseCard("Energikoll", meter + "Sänk värme och ljus kl. 21–06. Varje verksamhetslokal sparar 18 kr per hel natt.",
                        "controls", "Nattstyrning · 1 250 kr");
                default:
                    return new HouseCard("Kajbladet", Paper.Length > 0 ? Paper :
                        "Första numret kommer vid midnatt. Bläddra till husmötet, kontorens arbetstider och energikollen.");
            }
        }

        public string Decide(string action)
        {
            if (string.IsNullOrEmpty(action)) return "Välj en åtgärd.";
            if (action.StartsWith("post-", StringComparison.Ordinal)) return Reply(action);
            if (action == "controls" && House(3).Action == action)
            {
                string error = CheckFunds(ControlsPrice);
                if (error.Length != 0) return error;
                Cash -= ControlsPrice;
                Controls = true;
                Note("Nattstyrningen slår till klockan 21.");
                return "";
            }
            if ((action == "flex-on" || action == "flex-off") && House(2).Action == action)
            {
                Flex = !Flex;
                Note(Flex ? "Kontoren inför flex." : "Kontoren återgår till gemensamma tider.");
                return "";
            }
            int id = UnlinedHome();
            if (id < 0 || action != "line-" + id) return "Förslaget gäller inte längre.";
            string missing = CheckFunds(LiningPrice);
            if (missing.Length != 0) return missing;
            Cash -= LiningPrice;
            rooms[id].Lined = true;
            RefreshRents();
            foreach (Person p in people)
                if (p.Origin == id)
                {
                    p.Happiness = Math.Min(100, p.Happiness + 6);
                    p.Remember(Day, "Vi fick gehör på husmötet. Nu är väggarna isolerade.");
                }
            Note("Grannarna på plan " + id/2 + " fick ljudisolering.");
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
