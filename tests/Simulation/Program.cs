using System;
using System.Linq;
using Floor.Simulation;
using Floor.Network;
using static Floor.Simulation.RoomKind;

static void Require(bool ok, string description)
{
    if (!ok) throw new InvalidOperationException(description);
}

static void Ok(string error) => Require(error == "", error);

static void Until(Tower t, int time)
{
    int n = (time - t.Minute + 1440) % 1440;
    for (int i = 0; i < n; i++) t.Tick();
}

static Tower Build(params RoomKind[] kinds)
{
    var t = new Tower();
    Ok(t.Build(Lobby, 0));
    for (int i = 0; i < kinds.Length; i++)
        if (kinds[i] != Empty) Ok(t.Build(kinds[i], 1 + i / 2, i % 2));
    return t;
}

static void NoOp(Tower t, Func<string> rejected)
{
    string before = t.Save();
    Require(rejected().Length > 0 && before == t.Save(), "A rejected command changed the tower");
}

static void Construction()
{
    var t = new Tower();
    Require(t.Top == -1 && t.Minute == 390, "An empty lot in the early morning");
    t.Tick();
    Require(t.Minute == 390, "Time starts on construction");
    NoOp(t, () => t.Build(Office, 1));
    NoOp(t, () => t.Build(Lobby, 1));
    NoOp(t, t.AddLift);
    Ok(t.Build(Lobby, 0, 1));
    NoOp(t, () => t.Build(Lobby, 0));
    NoOp(t, () => t.Build(Office, 2));
    NoOp(t, () => t.Build(Home, -1));
    NoOp(t, () => t.Build(Home, 1, 2));
    NoOp(t, () => t.Build(Empty, 1));
    NoOp(t, () => t.Build((RoomKind)26, 1));
    NoOp(t, () => t.Build(Home, 0));
    NoOp(t, () => t.SetExpress(true));
    Ok(t.Build(Home, 1, 1));
    Ok(t.Build(Home, 2));
    NoOp(t, () => t.Build(Office, 2));
    Require(t.KindAt(0, 0) == Lobby && t.KindAt(0, 1) == Lobby &&
        t.Cash == 12000 - Tower.Price(Home) - Tower.Price(Home) - Tower.Price(Lobby),
        "Construction charges and full-width lobby");
    Ok(t.AddLift());
    Ok(t.UpgradeLift());
    Require(t.Cash == 12000 - 1600 - 1800 - 1800 - 4200 - 2400, "Cash matches construction costs");
    NoOp(t, () => t.Build(Home, 1, 0));
    NoOp(t, t.AddLift);
    NoOp(t, t.UpgradeLift);
}

static void Economy()
{
    var t = Build(Shop, Cafe, Home, Office);
    int cash = t.Cash;
    Until(t, 1380);
    Require(t.RoomAt(1, 1).Visits > 10, "Office workers spend their lunch money at the café");
    Require(t.RoomAt(1, 0).Visits > 10, "Commuters bring extra customers to the shop");
    Require(t.DailyIncome > t.DailyCosts, "Mixed-use tower has a path to positive cash flow");
    Until(t, 0);
    Require(t.Day == 2 && t.Minute == 0 && t.Cash == cash + t.LastNet &&
        t.LastNet == t.LastIncome - t.LastExpenses, "Daily settlement exactly once");
    Require(t.RoomAt(1, 1).LastRevenue > 0 && t.RoomAt(1, 1).Visits == 0 &&
        t.Trips == 0 && t.MeanWait == 0, "Carry over balances and reset metrics");
    var quiet = Build(Home, Empty, Empty, Shop);
    Require(quiet.RoomAt(1, 0).Noise == 0, "Diagonal room does not share a wall");
    var loud = Build(Home, Shop);
    int before = loud.RoomAt(1, 0).Revenue;
    Require(loud.RoomAt(1, 0).Noise > 0, "Shared walls carry noise");
    Ok(loud.Build(Garden, 2));
    Require(loud.RoomAt(1, 0).Noise == 0 && loud.RoomAt(1, 0).Revenue > before,
        "An adjacent winter garden buffers a noisy shop");
    foreach (var kind in new[] { Home, Office, Shop, Cafe })
    {
        Tower single = Build(kind);
        Until(single, 0);
        for (int i = 0; i < 1440; i++) single.Tick();
        Require(single.LastNet > 0, "Viable first tenant " + kind);
    }
    var empty = Build();
    for (int i = 0; i < 1440 * 8; i++) empty.Tick();
    Require(empty.Cash == 10400, "Empty-shell safeguard");
}

static void Snapshots()
{
    var t = Build(Office, Home, Cafe, Shop);
    Until(t, 463);
    string save = t.Save();
    var clone = Tower.Load(save);
    Require(save == clone.Save(), "Preserve exact morning state");
    for (int i = 0; i < 4320; i++)
    {
        t.Tick();
        clone.Tick();
        if (i % 67 == 0)
        {
            Require(t.Save() == clone.Save(), "Replay after reload diverged at " + i);
            clone = Tower.Load(clone.Save());
        }
    }
    var bad = Convert.FromBase64String(save);
    bad[21] ^= 0x40;
    foreach (var invalid in new[] { "", "###", save.Substring(0, 100), Convert.ToBase64String(bad), new string('a', 200000) })
    {
        try { Tower.Load(invalid); }
        catch (FormatException) { continue; }
        throw new Exception("Invalid save accepted");
    }
}

static void Rush()
{
    var starter = Build(Office, Office, Home);
    var upgraded = Tower.Load(starter.Save());
    Ok(upgraded.UpgradeLift());
    var two = Tower.Load(starter.Save());
    Ok(two.AddLift());
    Until(starter, 630); Until(upgraded, 630); Until(two, 630);
    Console.WriteLine($"Morning waits, mean/peak minutes. Single {starter.MeanWait}/{starter.MaxWait}, upgraded {upgraded.MeanWait}/{upgraded.MaxWait}, two {two.MeanWait}/{two.MaxWait}");
    Require(starter.Trips >= 16 && starter.MaxWait >= 6, "A tangible morning peak");
    Require(upgraded.MaxWait < starter.MaxWait && two.MaxWait < starter.MaxWait,
        "Lift interventions ease congestion");
    Require(starter.People.Any(p => p.FriendId > 0), "Some neighbours meet while waiting");
    Require(starter.People.Where(p => p.Role == Office).All(p => p.State == Activity.Working),
        "All office workers reached their offices");
    Until(starter, 1300);
    Require(starter.People.Where(p => p.Role == Home).All(p => p.State == Activity.Home),
        "Residents got home in the evening");
}

static void Conversion()
{
    var t = Build(Office, Home, Shop);
    NoOp(t, () => t.Convert(1, 1));
    NoOp(t, () => t.Convert(9, -1));
    for (int i = 0; i < 150 && t.Lifts[0].Load == 0; i++) t.Tick();
    Require(t.Lifts[0].Load > 0, "Conversion while workers are in transit");
    var old = t.People.Where(p => p.Role == Office).Select(p => p.Id).ToHashSet();
    int cash = t.Cash;
    Ok(t.Convert(1, 0));
    Require(!t.People.Any(p => old.Contains(p.Id)) && t.KindAt(1, 0) == Home &&
        t.Cash == cash - Tower.ConversionPrice, "Lease converted in place");
    CheckTransit(t);
    t = Tower.Load(t.Save());
    Until(t, 0);
    Require(t.LastIncome > 0, "Conversion did not invalidate settlement");
}

static void CheckTransit(Tower t)
{
    Require(t.Waiting == t.People.Count(p => p.State == Activity.Waiting), "Queue mismatch");
    Require(t.Lifts.All(l => l.Load <= t.Capacity && l.Y >= 0 && l.Y <= t.Top), "Lift bounds");
    Require(t.Lifts.Sum(l => l.Load) == t.People.Count(p => p.State == Activity.Riding), "Missing passenger");
    foreach (var p in t.People)
    {
        Require(p.Happiness >= 0 && p.Happiness <= 100, "Happiness bounds");
        Require(p.X >= 0 && p.X <= 1 && p.Y >= 0 && p.Y <= t.Top, "Person outside tower");
        if (p.State == Activity.Riding) Require(t.Lifts.Any(l => l.X == p.X && l.Y == p.Y), "Floating passenger");
    }
}

static void FullTower()
{
    var t = Build(Shop, Cafe, Home, Office);
    for (int i = 0; i < 1440 * 25; i++) t.Tick();
    for (int f = 3; f <= 8; f++)
    {
        Ok(t.Build(f == 3 ? Garden : Home, f));
        Ok(t.Build(f % 3 == 0 ? Shop : Office, f, 1));
    }
    NoOp(t, () => t.Build(Office, 9));
    Ok(t.AddLift());
    for (int i = 0; i < 1440 * 3; i++)
    {
        if (i == 83) Ok(t.UpgradeLift());
        if (i % 59 == 0) Ok(t.SetExpress(!t.Express));
        if (i % 101 == 0) t = Tower.Load(t.Save());
        t.Tick();
        CheckTransit(t);
    }
    Ok(t.SetExpress(true));
    Until(t, 1410);
    Console.WriteLine($"Express. Trips {t.Trips}, mean {t.MeanWait}, peak {t.MaxWait}, net {t.LastNet}, stars {t.Stars}, save {t.Save().Length:N0} chars");
    Require(t.Waiting == 0 && t.Lifts.All(l => l.Load == 0), "Express clears evening traffic");
    Require(t.People.All(p => p.State == (p.Role == Home ? Activity.Home : Activity.Away)),
        "Even cross-zone journeys are complete before midnight");
    Ok(t.SetExpress(false));
    Until(t, 0);
    for (int i = 0; i < 1410; i++) t.Tick();
    Console.WriteLine($"All stop. Trips {t.Trips}, mean {t.MeanWait}, peak {t.MaxWait}, net {t.LastNet}, stars {t.Stars}");
    Require(t.LastNet >= 1600, "Can sustain 16 rooms");
}

static void Grow()
{
    var t = Build(Shop, Cafe, Home, Office);
    for (int i = 0; i < 1440 * 20; i++) t.Tick();
    Ok(t.AddLift()); Ok(t.UpgradeLift());
    Ok(t.Build(Garden, 3));
    for (int f = 4; f <= 8; f++) Ok(t.Build(Office, f, 1));
    var allStop = Tower.Load(t.Save());
    Ok(t.SetExpress(true));
    Until(allStop, 1410);
    Until(t, 1410);
    Console.WriteLine($"Upper offices. All stop {allStop.MeanWait} min, express {t.MeanWait} min");
    Require(t.MeanWait < allStop.MeanWait, "Express reduces mean wait in an upper-office tower");
    int high = t.MeanWait;
    Until(t, 0);
    for (int f = 4; f <= 8; f++) Ok(t.Convert(f, 1));
    Until(t, 1410);
    Console.WriteLine($"After residential conversion. Mean {t.MeanWait}, peak {t.MaxWait}, net {t.DailyIncome-t.DailyCosts}");
    Require(t.MeanWait < high, "Residential conversion reduces mean wait");
    Until(t, 0);
    Require(t.Stars == 5 && t.LastNet >= 1600, "Five stars achievable");
}

static void Rebuild()
{
    var t = Build(Office, Cafe, Shop, Home);
    Until(t, 739);
    NoOp(t, () => t.Remove(0, 0));
    NoOp(t, () => t.Remove(9, 1));
    int cash = t.Cash;
    Ok(t.Remove(1, 1));
    Require(t.Cash == cash + Tower.Price(Cafe) / 2 && t.KindAt(1, 1) == Empty,
        "Return half the fit-out on removal");
    NoOp(t, () => t.Remove(1, 1));
    Require(t.People.All(p => p.Role != Cafe), "Café customers leave");
    t = Tower.Load(t.Save());
    Until(t, 1400);
    CheckTransit(t);
    Require(t.People.All(p => p.State == (p.Role == Home ? Activity.Home : Activity.Away)),
        "Visitors reroute after a midday café closure");
    Ok(t.Remove(1, 0));
    t = Tower.Load(t.Save());
    Require(t.Top == 2, "Unoccupied slab remains");
    Ok(t.Build(Home, 1));
    CheckTransit(t);
}

static void HouseLife()
{
    var t = Tower.Load(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "tower-v1.txt")).Trim());
    Require(t.Day == 1 && t.People.Count == 9 && t.Cash == 7200 && t.RecommendedCard == 1,
        "An original web save with a café next to a home migrates");
    int rent = t.RoomAt(1, 0).Revenue;
    string action = t.House(1).Action;
    Require(action == "line-2" && t.House(1).Text.Contains(t.People[0].Name), "Proposal is tied to a real neighbour");
    NoOp(t, () => t.Decide("line-3"));
    Ok(t.Decide(action));
    NoOp(t, () => t.Decide(action));
    Require(t.RoomAt(1, 0).Noise == 0 && t.RoomAt(1, 0).Revenue > rent &&
        t.Cash == 7200 - Tower.LiningPrice && t.People[0].Memories.Count == 1, "Noise, rent and resident history");
    Ok(t.Decide("controls"));
    NoOp(t, () => t.Decide("controls"));
    Until(t, 1380);
    t = Tower.Load(t.Save());
    Require(t.SavedToday == 4 && t.Controls && t.RoomAt(1, 0).Lined, "Only two hours of actual savings");
    Until(t, 0);
    Require(t.LastSaving == 6 && t.SavedToday == 0 && t.Paper.Contains("Day 1") &&
        t.Paper.Contains(t.LastNet + " kr"), "Report describes the closed books");
    for (int i = 0; i < 1440; i++) t.Tick();
    Require(t.LastSaving == 18 && t.LastEnergy > 0, "One full night of controls");
    Ok(t.Remove(1, 0));
    Ok(t.Build(Home, 1));
    Require(!t.RoomAt(1, 0).Lined, "New fit-out does not inherit insulation");
    var second = Build(Office, Office, Home);
    Until(second, 630);
    var baseline = Tower.Load(second.Save());
    Ok(second.Decide("flex-on"));
    NoOp(second, () => second.Decide("flex-on"));
    Until(second, 0); Until(baseline, 0);
    for (int i = 0; i < 1440; i++) { second.Tick(); baseline.Tick(); }
    Require(second.LastExpenses == baseline.LastExpenses + Tower.FlexCost, "Flex costs exactly once");
    Require(second.LastPeak < baseline.LastPeak, "Staggered starts reduce the peak");
    Require(second.People.Any(p => p.Memories.Any(m => m.Contains("queue"))), "New friends outlast a change in activity");
    Ok(second.Decide("flex-off"));
    var stale = Build(Home, Cafe);
    string request = stale.House(1).Action;
    Ok(stale.Remove(1, 1));
    NoOp(stale, () => stale.Decide(request));
    var poor = Build(Home, Cafe, Office, Office, Office);
    NoOp(poor, () => poor.Decide("controls"));
    NoOp(poor, () => poor.Decide("line-2"));
}

static void Transfer()
{
    var t = Build(Home, Office, Cafe);
    Until(t, 22 * 60 + 50);
    string original = t.Save();
    var file = TowerTransfer.Capture(t);
    Require(TowerTransfer.OpenFile(file).Save() == original, "Portable file round trip");
    var cloud = new Snapshot {
        revision = 2, day = file.day, floors = file.floors, people = file.people,
        waitMinutes = file.waitMinutes, trigger = file.trigger, save = file.save,
        catchupMinutes = 120, story = "Dela ut pengar."
    };
    Tower next = TowerTransfer.Resume(cloud, 2);
    Require(next.Save() == TowerTransfer.Resume(cloud, 1).Save(), "Reopen replays once");
    Require(t.Save() == original, "Inspecting a save altered the current game");
    for (int i = 0; i < 120; i++) t.Tick();
    Require(t.Day == 2 && next.Save() == t.Save(), "Only simulation steps may advance the state");
    static bool Rejected(Func<Tower> f)
    {
        try { f(); return false; }
        catch (FormatException) { return true; }
    }
    Require(Rejected(() => TowerTransfer.Resume(cloud, 3)), "Stale version");
    cloud.catchupMinutes = 150;
    Require(Rejected(() => TowerTransfer.Resume(cloud, 1)), "Too much elapsed time");
    file.people++;
    Require(Rejected(() => TowerTransfer.OpenFile(file)), "Invalid census");
    Require(Rejected(() => TowerTransfer.OpenFile(TowerTransfer.Capture(t, 1))), "File cannot select cloud revision");
}

static Tower AtCapacity()
{
    var t = Build(Shop, Cafe, Home, Office);
    for (int i = 0; i < 1440 * 70; i++) t.Tick();
    Ok(t.AddLift()); Ok(t.UpgradeLift());
    for (int floor = 3; floor <= 8; floor++)
    {
        Ok(t.Build(Home, floor));
        Require(t.Mail == Letter.None, "Wait until the last room is built");
        Ok(t.Build(Office, floor, 1));
    }
    return t;
}

static void Letters()
{
    var t = AtCapacity();
    int cash = t.Cash;
    var proposal = t.House(Tower.PostCard);
    Require(t.Mail == Letter.Transit && t.RecommendedCard == Tower.PostCard, "Offer expansion on a full floor eight");
    var wide = Tower.Load(t.Save());
    Ok(wide.Decide(proposal.Action));
    Require(wide.Cash == cash - 6400 && wide.Capacity == 8 && wide.FloorLimit == 10, "Larger cabins");
    NoOp(wide, () => wide.Decide(proposal.Alternative));
    for (int i = 0; i < 600; i++)
    {
        wide.Tick();
        if (i % 7 == 0) wide = Tower.Load(wide.Save());
        CheckTransit(wide);
    }
    Ok(t.Decide(proposal.Alternative));
    Require(t.Cash == cash - 3800 && t.Capacity == 6 && t.FloorLimit == 10, "Install stairs");
    NoOp(t, () => t.Decide(proposal.Action));
    bool walking = false;
    for (int i = 0; i < 1440; i++)
    {
        t.Tick();
        if (!walking && t.StairTrips > 0 && t.People.Any(p => p.State == Activity.Stairs && p.Y % 1 != 0))
        {
            walking = true;
            t = Tower.Load(t.Save());
        }
        CheckTransit(t);
    }
    Require(walking, "Short journeys by foot");
    for (int f = 9; f <= 10; f++) { Ok(t.Build(Home, f)); Ok(t.Build(Office, f, 1)); }
    Require(t.Mail == Letter.Roof, "Second letter");
    NoOp(t, () => t.Build(Garden, 11));
    var roof = t.House(Tower.PostCard);
    var sun = Tower.Load(t.Save());
    Ok(t.Decide(roof.Action)); Ok(sun.Decide(roof.Alternative));
    Require(t.Roof == RoofPlan.Glasshouse && sun.Roof == RoofPlan.Solar && t.Cash == sun.Cash + 1600, "Roof choice");
    Until(t, 0); Until(sun, 0);
    for (int i = 0; i < 1440; i++) { t.Tick(); sun.Tick(); }
    Require(t.LastEnergy - sun.LastEnergy == 64 && sun.LastSaving == 64, "Only daylight hours produce power");
    for (int f = 11; f <= 12; f++) { Ok(t.Build(Garden, f)); Ok(t.Build(Office, f, 1)); }
    NoOp(t, () => t.Build(Home, 13));
    Require(t.Mail == Letter.Neighbours && t.Top == 12, "Friends write again");
    var invitation = t.House(Tower.PostCard);
    var cards = Tower.Load(t.Save());
    cash = cards.Cash;
    Ok(cards.Decide(invitation.Alternative));
    Require(cards.Cash == cash, "Free postcards");
    Until(cards, 1140);
    Require(!cards.IsLit && cards.EveningCount > 0 && cards.People.Any(p => p.Memories.Any(s => s.Contains("postcard"))),
        "Friends receive postcards");
    Until(t, 1140);
    Ok(t.Decide(t.House(Tower.PostCard).Action));
    Require(t.EveningDay == t.Day + 1 && !t.IsLit, "Too late for tonight");
    Until(t, 1139);
    var clone = Tower.Load(t.Save());
    t.Tick(); clone.Tick();
    Require(t.IsLit && t.EveningCount > 0 && clone.Save() == t.Save(), "One celebration after restoring");
    Until(t, 0);
    Require(!t.IsLit && t.Paper.Contains("Lantern night") && t.Mail == Letter.None, "Evening paper and cooldown");
    for (int i = 0; i < 1440 * 3; i++) t.Tick();
    Require(t.Mail == Letter.Neighbours, "Another invitation");
    NoOp(t, () => t.Decide(invitation.Action));
    Require(TowerTransfer.OpenFile(TowerTransfer.Capture(t)).Save() == t.Save(), "Full-size tower file");
}

static void Conversation()
{
    // Generated with bcc69c2's published WebAssembly on a clean synthetic tower.
    var old = Tower.Load(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "tower-v2.txt")).Trim());
    Require(old.Day == 17 && old.People.Count == 22 && old.Talk(1)!.Topic == "quiet" &&
        TowerTransfer.OpenFile(TowerTransfer.Capture(old)).Save() == old.Save(), "V2 residents and insulation survive migration");

    Require(old.Paper.StartsWith("Day 16 · ") && old.People.SelectMany(p => p.Memories).All(m => m.StartsWith("Day ")),
        "Translate the old newspaper and dated memories");

    // c89606c, two neighbours introduced in the previous browser release.
    var prior = Tower.Load(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "tower-v3.txt")).Trim());
    Require(prior.Day == 2 && prior.Talk(1)!.Other!.Id == 4 && prior.Talk(1)!.Topic == "quiet" &&
        prior.People[0].Memories[1] == "Day 1 · The caretaker introduced me to Inez Lund." &&
        prior.People[3].Memories[0] == "Day 1 · Got to know Alva Lind thanks to the caretaker." &&
        prior.People[0].Story == "Home at last. Time to put the kettle on." &&
        prior.Journal[4].EndsWith("Café opens on floor 1.") &&
        prior.Paper == "Day 1 · Alva Lind and Inez Lund became friends. Net 379 kr. Energy 157 kWh." &&
        prior.Save() == Tower.Load(prior.Save()).Save(), "V3 history survives in English and migrates once");

    var t = Build(Home);
    Require(t.Talk(1)!.Other == null, "Don't introduce flatmates");
    Ok(t.Build(Office, 1, 1));
    var before = t.Save();
    var talk = t.Talk(1)!;
    Require(talk.CanIntroduce && talk.Other!.Id == 4 && t.Save() == before, "Read without changing the world");
    NoOp(t, () => t.Introduce(1, 2, t.Day));
    NoOp(t, () => t.Introduce(1, 4, t.Day - 1));
    Ok(t.Introduce(1, 4, t.Day));
    Require(t.NewFriendshipToday && t.Talk(4)!.Other!.Id == 1, "Introductions are mutual");
    NoOp(t, () => t.Introduce(1, 4, t.Day));
    NoOp(t, () => t.Introduce(2, 4, t.Day));
    t = TowerTransfer.OpenFile(TowerTransfer.Capture(t));
    Require(t.Talk(1)!.Speaker.Memories[0].Contains(t.Talk(4)!.Speaker.Name), "Remember the other person after import");
    Require(t.Talk(2)!.Reason.Contains("Two friends"), "An existing pair informs the next suggestion");
    Ok(t.Remove(1, 1));
    NoOp(t, () => t.Introduce(2, 5, t.Day));
    Require(t.Talk(1)!.Other == null && t.Talk(4) == null, "Leaving friends cannot be followed");
    Ok(t.Build(Cafe, 1, 1));
    Require(t.Talk(1)!.Topic == "noise" && t.Talk(12)!.Topic == "visit" && !t.Talk(12)!.CanIntroduce, "Real conditions, no visitor proposals");
    var lines = t.People.Where(p => p.Resident).Select(p => t.Talk(p.Id)!.Line).ToArray();
    Require(lines.Distinct().Count() == 3 && lines.Any(line => line.Contains(t.RoomAt(1, 1).PlaceName)),
        "Flatmates describe the actual café differently");
    Ok(t.Decide("line-2"));
    Require(t.Talk(1)!.Topic == "quiet", "The resident responds to soundproofing");
    var full = AtCapacity();
    int balance = full.Cash;
    foreach (var p in full.People)
    {
        var c = full.Talk(p.Id)!;
        if (c.CanIntroduce) Ok(full.Introduce(p.Id, c.Other!.Id, full.Day));
    }
    Require(full.Cash == balance && Tower.Load(full.Save()).Save() == full.Save(), "Safe full-tower conversations");
}

static void Stress()
{
    var t = Build(Office, Cafe, Home, Shop);
    for (int i = 0; i < 1440 * 45; i++) t.Tick();
    for (int f = 3; f <= 8; f++)
    {
        Ok(t.Build(Office, f, 0));
        Ok(t.Build(Office, f, 1));
    }
    Ok(t.AddLift()); Ok(t.UpgradeLift());
    var rng = new Random(123456);
    for (int i = 0; i < 1440 * 8; i++)
    {
        if (i % 7 == 0) t.SetExpress(!t.Express);
        if (i % 59 == 0 && t.People.Count > 0)
        {
            var p = t.People[rng.Next(t.People.Count)];
            int slot = rng.Next(2, 18);
            if (t.KindAt(slot / 2, slot % 2) == Home) t.MoveHome(p.Id, slot);
            else if (p.Resident && i % 2 == 0) t.TakeJob(p.Id, slot);
            else if (p.WorksHere && p.Resident) t.MoveHome(p.Id, Person.Elsewhere);
        }
        if (i % 103 == 0)
        {
            int floor = rng.Next(1, 9);
            int wing = rng.Next(2);
            if (t.KindAt(floor, wing) == Office && rng.Next(2) == 1) t.Convert(floor, wing);
            else
            {
                t.Remove(floor, wing);
                t.Build((RoomKind)rng.Next(2, 7), floor, wing);
            }
        }
        t.Tick();
        if (i % 29 == 0)
        {
            string snapshot = t.Save();
            t = Tower.Load(snapshot);
            Require(t.Save() == snapshot, "Snapshot not canonical during renovations");
        }
        CheckTransit(t);
    }
}

static void DirectorCases()
{
    var t = Build(Home, Cafe);
    Until(t, 599);
    Require(!t.Pending, "Quiet first morning");
    t.Tick();
    Require(t.Case == CaseKind.Pads && t.Author!.Id == 1 && t.RecommendedCard == Tower.CaseCard,
        "An actual neighbour asks about noise");
    string saved = t.Save();
    var vote = t.House(Tower.CaseCard);
    Require(saved == t.Save() && vote.Text.Contains("Alva"), "Reading a case is free");
    var pass = Tower.Load(saved);
    Ok(pass.Decide(vote.Alternative));
    Require(pass.Cash == t.Cash && !pass.Pending && pass.Talk(1)!.Line.Contains("heard me"), "A free refusal is remembered");
    NoOp(pass, () => pass.Decide(vote.Action));
    var closed = Tower.Load(saved);
    Ok(closed.Decide("line-2"));
    NoOp(closed, () => closed.Decide(vote.Action));
    var moved = Tower.Load(saved);
    Ok(moved.Remove(1, 0));
    Ok(moved.Build(Home, 1));
    NoOp(moved, () => moved.Decide(vote.Action));
    var expired = Tower.Load(saved);
    for (int i = 0; i < 2880; i++) expired.Tick();
    NoOp(expired, () => expired.Decide(vote.Action));
    int cash = t.Cash;
    Ok(t.Decide(vote.Action));
    Require(t.Cash == cash - 180 && t.RoomAt(1, 0).Noise == 4 && t.Talk(1)!.Line.Contains("river"), "Pads reduce real noise");
    NoOp(t, () => t.Decide(vote.Action));
    Until(t, 0);
    Require(t.Paper.Contains("Felt pads"), "The vote made the paper");
    var clone = TowerTransfer.OpenFile(TowerTransfer.Capture(t));
    for (int i = 0; i < 2880; i++) { t.Tick(); clone.Tick(); }
    Require(t.Save() == clone.Save() && t.RoomAt(1, 0).Noise == 16, "Pads wear off once across saves");
    Until(t, 600);
    Require(t.Pending && t.Case != CaseKind.Pads, "Other concerns get a turn");
    Ok(t.Decide(t.House(Tower.CaseCard).Alternative));
    t = Tower.Load(t.Save());
    for (int i = 0; i < 4320; i++) t.Tick();
    Require(t.CaseScene.StartsWith("pads:1:", StringComparison.Ordinal) &&
        t.House(Tower.CaseCard).Text.Contains("again"), "Remember the last answer on this subject");

    var rush = Build(Office, Office, Home);
    Until(rush, 600);
    Require(rush.Case == CaseKind.Rush, "Offer flexible shifts after an observed rush");
    var firm = rush.Places().Single();
    Require(rush.Author == firm.Lead && rush.House(Tower.CaseCard).Text.Contains(firm.Name),
        "The manager speaks for both offices");
    var changed = Tower.Load(rush.Save());
    int lead = changed.Author!.Id;
    Ok(changed.MoveHome(lead, 4));
    Ok(changed.TakeJob(lead, 3));
    Require(changed.Pending, "The same manager can speak from the other wing");
    Ok(changed.Build(Office, 2, 1));
    Ok(changed.TakeJob(lead, 5));
    Require(!changed.Pending && Tower.Load(changed.Save()).Places().Count == 2,
        "A new employer cannot inherit a proposal from the old one");
    int morale = rush.Author!.Happiness;
    Ok(rush.Decide(rush.House(Tower.CaseCard).Action));
    Require(rush.People[0].Happiness == Math.Min(morale + 6, 100), "Paid cover helps staff immediately");
    Until(rush, 0);
    Require(rush.TrialShifts && !rush.Flex, "Trial leaves policy intact");
    Require(rush.Talk(3)!.Topic == "shifts" && rush.Talk(3)!.Detail.Contains("staggered shifts"),
        "Lo can talk about the trial instead of repeating an ordinary office reply");
    for (int i = 0; i < 2880; i++) rush.Tick();
    Require(!rush.TrialShifts && !rush.Flex, "Trial ends");
    Until(rush, 1);
    Require(rush.Talk(3)!.Topic == "office", "The trial conversation expires with the trial");

    var cafe = Build(Cafe);
    Until(cafe, 600);
    Require(cafe.Case == CaseKind.Baking, "Busy counter");
    var standard = Tower.Load(cafe.Save());
    Ok(cafe.Decide(cafe.House(Tower.CaseCard).Action));
    Until(cafe, 0); Until(standard, 0);
    Until(cafe, 1300); Until(standard, 1300);
    Require(cafe.RoomAt(1, 0).Visits > standard.RoomAt(1, 0).Visits && cafe.DailyIncome > standard.DailyIncome,
        "Extra evening visits require actual journeys and sales");
}

static void Innovations()
{
    var t = Build(Home, Office);
    NoOp(t, () => t.Research(PlanKind.Hotel));
    NoOp(t, () => t.Build(Hotel, 2));
    NoOp(t, () => t.Research((PlanKind)999));
    Until(t, 600);
    Require(t.Case == CaseKind.Shelf, "Small houses get a proposal too");
    Ok(t.Decide(t.House(Tower.CaseCard).Action));
    Require(t.Ideas == 1, "An accepted shelf gives one idea");
    Until(t, 0);
    Require(t.Stars == 2 && t.Ideas == 2, "Ideas from a profitable day");
    NoOp(t, () => t.Research(PlanKind.Laundry));
    Ok(t.Research(PlanKind.Hotel));
    NoOp(t, () => t.Research(PlanKind.Hotel));
    Ok(t.Research(PlanKind.Library));
    Ok(t.Build(Hotel, 2));
    Ok(t.Build(Library, 2, 1));
    int wallets = t.People.Where(p => p.Role == Hotel && p.Visitor).Sum(p => p.Savings);
    Until(t, 1380);
    Require(t.RoomAt(2, 0).Visits == 3 && t.RoomAt(2, 0).Revenue == 675 &&
        t.People.Count(p => p.State == Activity.Sleeping) == 3, "Only three guests pay and sleep");
    Require(wallets - t.People.Where(p => p.Role == Hotel && p.Visitor).Sum(p => p.Savings) == 675,
        "Each occupied bed has a paying guest");
    Require(t.RoomAt(2, 1).Visits > 0 && t.RoomAt(2, 1).Revenue == t.RoomAt(2, 1).Visits * 15, "Readers earn a grant");
    t = Tower.Load(t.Save());
    Until(t, 0);
    Require(!t.RoomAt(2, 0).Ready && t.RoomAt(2, 0).LastRevenue == 675, "Guests and linen across midnight");
    Until(t, 720);
    Require(t.RoomAt(2, 0).Ready && !t.People.Any(p => p.State == Activity.Sleeping), "Check-out and housekeeping");
    Ok(t.Build(Shop, 3));
    Until(t, 0);
    Ok(t.Research(PlanKind.Laundry));
    Until(t, 1380);
    Require(t.RoomAt(2, 0).Visits == 4, "A fourth guest can stay");
    Ok(t.Remove(2, 0));
    CheckTransit(Tower.Load(t.Save()));
    var tower = AtCapacity();
    Ok(tower.Research(PlanKind.Interchange));
    Ok(tower.SetExpress(true));
    Require(tower.SkyLobby, "Express interchange enabled");
    Until(tower, 1360);
    Require(tower.Transfers > 0 && tower.Waiting == 0, "Cross-zone trips can change at the sky lobby");
    Require(tower.Save() == Tower.Load(tower.Save()).Save(), "New routing persists");
}

static void QuayHotels()
{
    // Same mix and opening order as the playtest. The winter garden fills
    // the library's role here so the case and city votes can be left alone.
    var t = Build(Office, Cafe, Home, Home, Shop);
    Require(t.Rename("Söderport"), "Test tower");
    Require(t.HotelMarket.Bonus == 2, "Business and a high street each draw one guest");
    Ok(t.Build(Garden, 3, 1));
    Require(t.HotelMarket.Bonus == 3 && t.HotelMarket.Capacity == 0, "A day out attracts another visitor");
    Until(t, 0); t.Tick(); Until(t, 0);
    Ok(t.Research(PlanKind.Hotel));
    Ok(t.Build(Hotel, 4));
    Until(t, 1380);
    Require(t.Day == 3 && t.HotelMarket.Stays == 3, "The first hotel is viable");
    Until(t, 0);
    Require(t.HotelMarket.ReadyBeds == 0, "Used linen blocks the hotel");
    Ok(t.UpgradeLift());
    Until(t, 720);
    Require(t.HotelMarket.ReadyBeds == 3, "Housekeeping reopens beds");
    Until(t, 0);
    int demand = t.HotelMarket.Guests;
    Ok(t.Research(PlanKind.Laundry));
    Ok(t.Build(Hotel, 4, 1));
    Require(t.HotelMarket.Guests == demand && t.HotelMarket.Capacity == 8,
        "Building and Laundry add beds without generating bookings");
    Until(t, 1380);
    Require(t.HotelMarket.Stays == 8 && t.HotelMarket.Tomorrow == 4, "Music night and a quiet forecast");
    Until(t, 0);
    var pair = Tower.Load(t.Save());
    Ok(t.Build(Hotel, 5));
    Require(t.HotelMarket.Guests == 4 && t.HotelMarket.Capacity == 12, "Quiet quay, twelve beds");
    int wallets = GuestFunds(t);
    Until(t, 960);
    Require(t.HotelMarket.Stays == 0 && GuestFunds(t) == wallets &&
        t.People.Count(p => p.Visitor && p.Role == Hotel && p.State == Activity.Walking) == 2,
        "The first ferry makes real trips and earns nothing at departure");
    var resumed = Tower.Load(t.Save());
    Until(t, 1380); Until(resumed, 1380); Until(pair, 1380);
    Require(t.Save() == resumed.Save(), "An in-flight booking survives a reload exactly once");
    Require(GuestFunds(t) == wallets - 4 * Tower.NightRate &&
        t.People.Count(p => p.State == Activity.Sleeping) == 4, "Four wallets paid for four stays");
    Require(Net(pair) == 540 && Net(t) == 360, "The third hotel loses a day's upkeep on a quiet night");
    CheckMarket(t, 4);
    int tomorrow = t.HotelMarket.Tomorrow;
    Until(t, 0); Until(t, 1380);
    Require(tomorrow == 10 && Net(t) == 1710, "Boat show fills more beds at the same price");
    CheckMarket(t, tomorrow);

    // A hotel opening between ferries can take remaining requests. Turning
    // the same lights on after the last boat cannot manufacture more trips.
    Until(pair, 0); Until(pair, 1080);
    var late = Tower.Load(pair.Save());
    Ok(pair.Build(Hotel, 5));
    Until(pair, 1380);
    Require(pair.HotelMarket.Stays == tomorrow && pair.RoomAt(5, 0).Visits == 3,
        "A late opening takes only unclaimed bookings");
    Until(late, Tower.LastFerry);
    Ok(late.Build(Hotel, 5));
    Until(late, 1380);
    Require(late.HotelMarket.Stays == 8 && late.RoomAt(5, 0).Revenue == 0 &&
        late.RoomAt(5, 0).Cost == 180, "An empty hotel still costs money");

    static int GuestFunds(Tower t) => t.People.Where(p => p.Role == Hotel && p.Visitor).Sum(p => p.Savings);
    static int Net(Tower t) => t.Places().Where(p => p.Kind == Hotel).Sum(p => p.Income - p.Costs);
    static void CheckMarket(Tower t, int expected)
    {
        int[] stays = t.Places().Where(p => p.Kind == Hotel).Select(p => p.Visits).ToArray();
        Require(stays.Sum() == expected && stays.Max() - stays.Min() <= 1, "Share demand across ready hotels");
        Console.WriteLine($"Quay day {t.Day}, {expected}/{t.HotelMarket.Capacity} paid beds, {Net(t)} kr after upkeep");
    }
}

static void CityVisitors()
{
    var previous = Tower.Load(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "tower-v5.txt")).Trim());
    Require(previous.Name == "Solkajen" && previous.Minute == 774 && previous.People.Count == 9 &&
        previous.People[0].FriendId == 4 && previous.Case == CaseKind.Pads && previous.CityVisit,
        "An existing V5 friendship and pending vote coexist with the architect");
    string old = previous.Save();
    Require(Tower.Load(old).Save() == old, "Upgrading a personal tower is stable");
    var t = Build(Home, Office);
    Require(t.Rename("Höjden & Ån") && !t.Rename(" ") && !t.Rename("A\nB") &&
        !t.Rename(new string('x', 25)), "Tower name validation");
    t = TowerTransfer.OpenFile(TowerTransfer.Capture(t));
    Require(t.Name == "Höjden & Ån" && !t.CityVisit, "New name travels with a save");
    Until(t, 720);
    var first = t.House(Tower.CityCard);
    Require(first.Title == "Architect" && t.CityVisit, "First noon visit");
    var other = Tower.Load(t.Save());
    int cash = t.Cash;
    int mood = t.People[0].Happiness;
    Ok(t.Decide(first.Alternative));
    Require(t.Cash == cash - 220 && t.People[0].Happiness == Math.Min(100, mood + 9), "Lobby investment");
    t = Tower.Load(t.Save());
    NoOp(t, () => t.Decide(first.Action));
    Ok(other.Decide(first.Action));
    Require(other.Ideas == 1 && other.Cash == cash, "Free design idea");
    Until(t, 0);
    Require(t.Paper.Contains("reading nook") && !t.CityVisit, "Print the outcome and remember the decision");
    while (t.Day < 4) UntilNext(t);
    Until(t, 720);
    var drill = t.House(Tower.CityCard);
    Require(drill.Title == "Fire inspector", "Second season");
    var expired = Tower.Load(t.Save());
    NoOp(t, () => t.Decide(first.Action));
    cash = t.Cash;
    Ok(t.Decide(drill.Alternative));
    Require(t.Cash == cash - 160, "Smaller groups");
    while (expired.Day < 6) UntilNext(expired);
    NoOp(expired, () => expired.Decide(drill.Action));
    while (t.Day < 7) UntilNext(t);
    Until(t, 720);
    var fair = t.House(Tower.CityCard);
    Require(fair.Title == "Councillor", "A request from the council");
    cash = t.Cash;
    Ok(t.Decide(fair.Action));
    Require(t.Cash == cash + 360 && t.Save() == Tower.Load(t.Save()).Save(), "Council payment persists once");

    static void UntilNext(Tower tower) { tower.Tick(); Until(tower, 0); }
}

static void Connections()
{
    string legacy = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "tower-v7.txt")).Trim();
    var old = Tower.Load(legacy);
    var link = old.People[0].LinkTo(4);
    Require(link != null && link.Friendly && link == old.People[3].LinkTo(1) &&
        old.People[0].MetDay == link.Since && old.Save() == Tower.Load(old.Save()).Save(), "Upgrade the reciprocal friend once");

    var t = Build(Home, Office, Home);
    Ok(t.Introduce(1, 4, t.Day));
    NoOp(t, () => t.Introduce(1, 5, t.Day));
    Until(t, 0);
    var next = t.Introduction(1)!;
    Require(next != null && next.Id != 4, "A second introduction can be offered");
    Ok(t.Introduce(1, next!.Id, t.Day));
    var p = t.People[0];
    Require(p.LinkTo(4)!.Friendly && p.LinkTo(next.Id)!.Friendly, "Two independent friendships");
    string before = t.Save();
    for (int i = 0; i < 10; i++) { t.Talk(1); t.Introduction(1); }
    Require(t.Save() == before, "Asking for a story or a suggestion never creates a relationship");
    Ok(t.MoveHome(1, 4));
    Require(p.LinkTo(4)!.Friendly, "Moving within the tower retains the bond");
    Ok(t.MoveHome(1, 0));
    var after = TowerTransfer.OpenFile(TowerTransfer.Capture(t));
    var prior = after.People.First(a => a.Id == 4).LinkTo(1)!;
    Require(!prior.Friendly && prior.Ended == t.Day && after.Talk(4)!.Other?.Id != 1,
        "An earlier friendship remains visible without an active visit");

    var office = Build(Office, Office, Office, Office);
    var replay = Tower.Load(office.Save());
    bool dispute = false, colleagues = false, partner = false;
    for (int day = 0; day < 18; day++)
    {
        for (int i = 0; i < 1440; i++) { office.Tick(); replay.Tick(); }
        Require(office.Save() == replay.Save(), "Social replay diverged");
        replay = Tower.Load(replay.Save());
        foreach (var a in office.People)
        {
            Require(a.Links.Count <= 6 && a.Links.Count(l => l.Kind == Bond.Partner) <= 1, "Bounded social circle");
            foreach (var pair in a.Links)
            {
                var b = office.People.First(b => b.Id == pair.Other(a.Id));
                Require(pair == b.LinkTo(a.Id), "Both endpoints see the same relationship");
                if (pair.Kind == Bond.Dispute)
                {
                    Require(!pair.Friendly && a.FriendId != b.Id && pair.Strength < 0, "Arguments are distinct from friends");
                    dispute = true;
                }
                if (pair.Kind == Bond.Partner)
                {
                    Require(pair.Strength == 6 && pair.LastDay >= pair.Since + 4, "Partners choose after sustained friendship");
                    partner = true;
                }
                if (pair.Last == Encounter.Office)
                {
                    Require(a.WorkId == b.WorkId, "Shared office required");
                    colleagues = true;
                }
            }
        }
    }
    Require(dispute && colleagues && partner, $"Routine encounters. Dispute {dispute}, colleagues {colleagues}, partners {partner}");

    var pairHome = Build(Home, Office);
    Ok(pairHome.TakeJob(1, 3));
    Ok(pairHome.Remove(1, 1));
    Until(pairHome, 0);
    Until(pairHome, 385);
    Require(pairHome.People[0].LinkTo(2)?.Last == Encounter.Help, "A shared bill is remembered at home");
}

static void Community()
{
    // Saved by the shipped v6 WebAssembly player from the v5 test tower.
    string old = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "tower-v6.txt")).Trim();
    Tower previous = Tower.Load(old);
    var alva = previous.People[0];
    Require(alva.Name == "Alva Lind" && alva.HomeId == 2 && alva.WorkId == Person.Elsewhere &&
        alva.FriendId == 4 && alva.Savings == 160 && alva.Memories.Count > 0 &&
        previous.People[2].Savings == 139 && previous.People[2].WorkId == Person.Remote,
        "Migrate work, savings, names, history and introductions");
    Require(previous.Save() == Tower.Load(old).Save(), "Migration is deterministic");
    Require(previous.Rename("Gränden"), "Name the first tower");
    var original = TowerTransfer.Capture(previous);

    var t = Build(Home, Office, Home);
    Require(t.Rename("Annexet"), "Name the other tower");
    var p = t.People[0];
    Ok(t.Introduce(p.Id, 4, t.Day));
    Ok(t.TakeJob(p.Id, 3));
    NoOp(t, () => t.TakeJob(2, 3));
    Ok(t.MoveHome(p.Id, 4));
    Require(p.Id == 1 && p.Name == alva.Name && p.WorkId == 3 && p.HomeId == 4 && p.FriendId == 4 &&
        p.Memories.Any(m => m.Contains(t.People[3].Name)), "Move home without losing a job or friend");
    NoOp(t, () => t.MoveHome(2, 4));
    NoOp(t, () => t.ShareHousehold(1, 2));
    Ok(t.ShareHousehold(1, 11));
    Require(p.HouseholdId == t.People[10].HouseholdId && p.WorkId == 3, "Sharing bills is separate from work");
    Ok(t.ShareHousehold(1, 0));
    Until(t, 630);
    Require(p.State == Activity.Working && p.Y == 1, "Local commute to work");
    Ok(t.MoveHome(1, 0));
    Require(!p.Resident && p.WorkId == 3 && p.State == Activity.Working, "Commuter retains their desk");
    Until(t, 1310);
    Require(p.State == Activity.Away, "Commuter goes home outside");
    Ok(t.MoveHome(1, 4));
    Until(t, 1420);
    Require(p.State == Activity.Home && p.Y == 2, "Moves back in without building a room");
    var restored = TowerTransfer.OpenFile(TowerTransfer.Capture(t));
    Require(restored.Name == "Annexet" && restored.Save() == t.Save() &&
        TowerTransfer.OpenFile(original).Save() == previous.Save(), "Independent named towers and file round trip");
    Ok(t.Remove(2, 0));
    Require(!p.Resident && p.WorkId == 3, "Closing a home keeps the job");
    Ok(t.Convert(1, 1));
    Require(t.Former.Any(f => f.Id == 1 && f.Name == p.Name && f.Memory.Length > 0) &&
        !t.People.Any(a => a.Id == 1) && t.Save() == Tower.Load(t.Save()).Save(), "Former neighbours remain on file");
    CheckTransit(t);

    var moving = Build(Office, Empty, Home);
    var rider = moving.People.Last();
    Ok(moving.TakeJob(rider.Id, 2));
    while (rider.State != Activity.Riding && moving.Minute < 630) moving.Tick();
    Require(rider.State == Activity.Riding, "Board on the way to work");
    Ok(moving.Convert(1, 0));
    CheckTransit(moving);
    moving = Tower.Load(moving.Save());
    Until(moving, 850);
    Require(moving.People.Any(a => a.Id == rider.Id && a.Seeking && a.State == Activity.Home && a.Y == 2),
        "Finish promised lift leg before returning home");
}

static void CrowdedCommunity()
{
    var t = AtCapacity();
    Ok(t.Decide(t.House(Tower.PostCard).Alternative));
    for (int id = 18; id < 22; id++) Ok(t.Build(Office, id / 2, id % 2));
    Ok(t.Decide(t.House(Tower.PostCard).Action));
    for (int i = 0; i < 1440 * 8; i++) t.Tick();
    for (int id = 2; id < 25; id++)
    {
        if (t.KindAt(id / 2, id % 2) != Empty) Ok(t.Remove(id / 2, id % 2));
        Ok(t.Build(Office, id / 2, id % 2));
    }
    for (int id = 2; id < 25; id++)
    {
        if (t.Occupants(25) == 0)
        {
            if (t.KindAt(12, 1) != Empty) Ok(t.Remove(12, 1));
            Ok(t.Build(Home, 12, 1));
        }
        var resident = t.People.First(a => a.HomeId == 25);
        Ok(t.TakeJob(resident.Id, id));
        Ok(t.MoveHome(resident.Id, 0));
    }
    var host = t.People.First(a => a.HomeId == 25);
    foreach (var p in t.People.Where(a => a.WorksHere))
    {
        Ok(t.MoveHome(p.Id, 25));
        Ok(t.ShareHousehold(p.Id, host.Id));
        Ok(t.MoveHome(p.Id, 0));
    }
    Require(t.Former.Count == 48 && t.People.Count > 180, "Bounded history at full occupancy");
    var file = TowerTransfer.Capture(t);
    Require(file.save.Length <= 87384 && TowerTransfer.OpenFile(file).Save() == file.save,
        "Crowded histories fit the portable format");
    for (int i = 0; i < 1440; i++) { t.Tick(); CheckTransit(t); }
    Require(t.Save() == Tower.Load(t.Save()).Save(), "Crowded commutes survive a day");
}

static void HouseholdBooks()
{
    var t = Build(Home, Office, Home, Shop, Office);
    Ok(t.TakeJob(1, 3));
    Ok(t.MoveHome(1, 4));
    var p = t.People[0];
    Until(t, 639);
    Ok(t.Remove(1, 1));
    Require(p.Seeking && p.CuttingBack && p.Resident, "Layoff keeps the home and cuts discretionary spending");
    Until(t, 0);
    Require(p.LastPay > 0 && p.LastPay < 200 && p.LastSpent == 0, "Paid only for the part of the shift worked");
    Until(t, 640);
    Require(p.WorkId == 6 && p.State == Activity.Working && t.Vacancies(6) == 0, "Rehired at a real vacant desk");
    var replay = Tower.Load(t.Save());
    for (int day = 0; day < 22; day++)
    {
        if (day == 3) { Ok(t.MoveHome(1, 2)); Ok(replay.MoveHome(1, 2)); }
        if (day == 4) { Ok(t.Remove(3, 0)); Ok(replay.Remove(3, 0)); }
        int cash = t.Cash;
        var before = t.People.Where(a => !a.Visitor).ToDictionary(a => a.Id, a => a.Savings);
        Until(t, 1439);
        Until(replay, 1439);
        var shop = t.RoomAt(2, 1);
        int sales = shop.Visits * Tower.Sale(Shop);
        int total = shop.Revenue;
        t.Tick(); replay.Tick();
        Require(t.Cash == cash + t.LastNet && t.People.Sum(a => a.LastSupport) == 0, "No extra payroll or household money");
        Require(t.People.Where(a => !a.Visitor).All(a => a.Savings == before[a.Id] + a.LastChange), "Every change of wallet explained");
        Require(t.People.Sum(a => a.LastRent * (a.Resident ? 1 : 0)) ==
            t.RoomAt(1, 0).LastRevenue + t.RoomAt(2, 0).LastRevenue, "Only collected rent reaches the tower");
        Require(sales > 0 && total == shop.LastRevenue && total - sales <= Tower.Rent(Shop), "Sales and lease post once");
        if (day == 5) Require(p.Seeking && p.LastPay == 0 && p.LastSpent == 0, "No invented earnings while unemployed");
        if (day > 6) Require(p.WorkId == Person.Elsewhere && p.LastPay > 0 && p.HomeId == 2, "Finds work across the river");
        CheckTransit(t);
        Require(replay.Save() == t.Save(), "Three weeks of deterministic jobs and bills");
        replay = TowerTransfer.OpenFile(TowerTransfer.Capture(replay));
    }

    var pair = Build(Home, Office);
    Ok(pair.TakeJob(1, 3));
    Ok(pair.Remove(1, 1));
    Until(pair, 0);
    var helped = pair.People[0];
    Require(helped.LastSupport > 0 && helped.LastSupport == -pair.People[1].LastSupport &&
        pair.People[2].LastSupport == 0 && helped.LastDue == helped.LastRent,
        "Only the person sharing bills covers a shortfall");
    Require(pair.Save() == Tower.Load(pair.Save()).Save(), "Shared budget carries over exactly once");

    var tight = Build(Home, Shop);
    Ok(tight.MoveHome(2, 0));
    Ok(tight.MoveHome(3, 0));
    for (int i = 0; i < 1440 * 8; i++) tight.Tick();
    var tenant = tight.People[0];
    Require(tenant.Resident && tenant.CuttingBack && tenant.LastSpent == 0 && tight.LastShortfall > 0 &&
        tight.RoomAt(1, 0).LastRevenue == tenant.LastRent, "One tenant on a tight budget skips purchases without eviction");
}

static void Places()
{
    var t = Build(Office, Office, Cafe, Shop);
    var firm = t.Places().Single(a => a.Kind == Office);
    Require(firm.Addresses.SequenceEqual(new[] {2, 3}) && firm.Staff == 14 && firm.Lead == t.People[0] &&
        t.RoomAt(1, 0).Style != t.RoomAt(1, 1).Style, "A shared company has distinct offices and one spokesperson");
    Require(t.Places().Select(a => a.Sign).Distinct().Count() == 3, "The café and shop have their own signs");
    Until(t, 900);
    foreach (var a in t.Places())
    {
        Require(a.Lead != null && a.Addresses.Contains(a.Lead.WorkId) && !a.Lead.Visitor, "A manager is on payroll");
        Require(a.Income == a.Addresses.Sum(id => t.RoomAt(id/2, id%2).Revenue) &&
            a.Sales == a.Visits * Tower.Sale(a.Kind), "Count actual transactions and leases separately");
    }
    Require(t.Rename("Night market"), "Renamed");
    var other = TowerTransfer.OpenFile(TowerTransfer.Capture(t));
    Require(t.Save() == other.Save() && other.RoomAt(1, 1).PlaceName == firm.Name, "Portable and rename-safe");
    Ok(other.Convert(1, 0));
    var survivor = other.Places().Single(a => a.Kind == Office);
    Require(survivor.Sign == firm.Sign && survivor.Staff == 7 && survivor.Lead?.WorkId == 3 &&
        other.RoomAt(1, 0).Sign == 0, "One wing survives a conversion and a colleague takes over");
    Ok(other.Remove(1, 1));
    Require(!other.Places().Any(a => a.Kind == Office), "Closed businesses leave the directory");

    foreach (var kind in new[] { Home, Office, Shop, Cafe })
    {
        var row = Build(kind, kind, kind, kind);
        Require(Enumerable.Range(2, 4).Select(id => row.RoomAt(id/2, id%2).Style).Distinct().Count() == 4,
            "The first four interiors of a kind all differ");
    }
    int combined = 0;
    for (char c = 'A'; c <= 'Y'; c++)
    {
        var pair = new Tower();
        Require(pair.Rename(c.ToString()), "Name a plot");
        Ok(pair.Build(Lobby, 0));
        Ok(pair.Build(Office, 1, 1));
        string original = pair.RoomAt(1, 1).PlaceName;
        Ok(pair.Build(Office, 1, 0));
        Require(pair.RoomAt(1, 1).PlaceName == original, "The first tenant keeps its name");
        if (pair.Places().Count == 1) combined++;
    }
    Require(combined == 20, "Four in five adjacent offices share a sign in either build order");
    var old = Tower.Load(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "tower-v8.txt")).Trim());
    Require(old.People.Count == 23 && old.People[0].LinkTo(4)?.Friendly == true &&
        old.Places().All(a => a.Lead != null) && old.Save() == Tower.Load(old.Save()).Save(),
        "The V8 roster, links and new furnishings survive upgrade");
    var garden = Build(Garden);
    Require(garden.Places().Single().Lead == null, "No imaginary host before anyone moves in");
    Ok(garden.Build(Home, 1, 1));
    Require(garden.Places().Single().Lead?.Resident == true && garden.Places().Single().Staff == 0, "Community host without a paid shift");
}

static void Services()
{
    var t = Tower.Load(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "tower-v9.txt")).Trim());
    Require(t.Name == "Testtorn" && t.Top == 2 && t.Junction == 4 && t.ServiceAt(0).Service == Service.Oldest,
        "An existing V9 tower keeps first-come service");
    NoOp(t, () => t.Zone(2));
    NoOp(t, () => t.Schedule(4, 0));
    NoOp(t, () => t.Call(999));
    t = Build(Office, Office, Home);
    int cash = t.Cash;
    Ok(t.Schedule(0, (int)Service.Lobby));
    Ok(t.Schedule(2, (int)Service.Down));
    for (int i = 0; t.Waiting == 0 && i < 250; i++) t.Tick();
    var next = t.People.First(p => p.State == Activity.Waiting);
    Ok(t.Call(next.Id));
    t = Tower.Load(t.Save());
    Require(t.PriorityCall == next.Id && t.CurrentShift == 0 && t.ServiceAt(2).Service == Service.Down && t.Cash == cash,
        "A free service pattern and a live request travel with the tower");
    Until(t, 630);
    Require(t.PriorityCall == 0 && t.ServiceAt(0).Trips == t.Trips && t.Trips >= 16, "Every boarding is counted once");
    Require(t.CallResult.Contains(next.Name) && t.CallResult.Contains("boarded lift"), "Report actual priority boarding");
    NoOp(t, () => t.Call(next.Id));
    var am = t.ServiceAt(0);
    int total = am.Trips, quick = am.Quick;
    Until(t, 0);
    Require(am.Trips == 0 && am.LastTrips >= total && am.LastQuick >= quick, "Compare morning service after midnight");
    t = AtCapacity();
    Ok(t.SetExpress(true));
    Ok(t.Research(PlanKind.Interchange));
    bool complaint = false;
    for (int i = 0; i < 1440; i++)
    {
        if (i % 41 == 0) Ok(t.Zone(2 + (i / 41) % 7));
        t.Tick();
        if (i % 60 == 0) t = Tower.Load(t.Save());
        if (!complaint)
        {
            var p = t.People.FirstOrDefault(a => t.ConcernFor(a)?.Kind == "queue");
            if (p != null)
            {
                Require(t.Talk(p.Id)!.Topic == "trouble" && t.Talk(p.Id)!.Detail.Contains(p.Wait + " min"), "A wait overrides other chat");
                complaint = true;
            }
        }
    }
    Require(complaint && t.Waiting == 0, "Changing express stops during journeys leaves no one stranded");
    Require(t.Save() == Tower.Load(t.Save()).Save(), "Service statistics round trip");

    var oldest = Tower.Load(t.Save());
    var nearest = Tower.Load(t.Save());
    for (int band = 0; band < 4; band++) Ok(nearest.Schedule(band, (int)Service.Nearest));
    Until(oldest, 1320);
    Until(nearest, 1320);
    Require(Enumerable.Range(0, 4).Any(i => oldest.ServiceAt(i).Minutes != nearest.ServiceAt(i).Minutes),
        "Dispatch strategy changes actual waits even with two upgraded cars");
    CheckTransit(nearest);
    CheckTransit(oldest);
}

static void Journeys()
{
    var t = Build(Office);
    Until(t, 630);
    var morning = t.JourneysAt(0);
    var run = morning.Latest!;
    Require(run.Partial && morning.InProgress && morning.Before == null, "Day one starts partway through the morning");
    Require(run.Completed == 7 && run.Boardings == 7 && run.Transfers == 0 && run.Pending == 0 &&
        run.Minutes > run.Wait && run.Wait == t.ServiceAt(0).Minutes && run.SlowestFloor == 1 && run.FloorTrips == 7 &&
        run.FirstBoardings == 7 && run.FirstWait == run.Wait && run.Connections == 0,
        "Seven office doors reached, with walks included and queue time counted once");
    Until(t, 1320);
    Ok(t.Schedule(2, (int)Service.Down));
    Until(t, 1100);
    Require(t.JourneysAt(2).Before == null, "Never compare part of an evening to a full one");
    Until(t, 1260);
    var pair = t.JourneysAt(2);
    Require(pair.Before?.Service == Service.Oldest && pair.After?.Service == Service.Down &&
        pair.Before.Day == 1 && pair.After.Day == 2 && pair.Matched == 7, "Compare identical first routes on complete evenings");
    Until(t, 930);
    Ok(t.Schedule(2, (int)Service.Nearest));
    Until(t, 1260);
    pair = Tower.Load(t.Save()).JourneysAt(2);
    Require(pair.Latest!.Mixed && pair.Before?.Day == 1 && pair.After?.Day == 2,
        "Changing a rule mid-period keeps the last clean comparison");
    var booked = Build(Office, Office);
    while (booked.Lifts[0].Load == 0) booked.Tick();
    Ok(booked.Convert(1, booked.People.First(p => p.State == Activity.Riding).Wing));
    Require(booked.JourneysAt(0).Latest!.Abandoned > 0, "A removed commuter never becomes a completed trip");

    var legacy = Tower.Load(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "tower-v10.txt")).Trim());
    Require(legacy.Name == "Söderport" && legacy.Trips == 10 && legacy.Waiting == 1 &&
        legacy.ServiceAt(2).Service == Service.Down && legacy.JourneysAt(0).Latest == null,
        "V10 retains the live queue and timetable without guessing start times");
    Until(legacy, 630);
    Require(legacy.JourneysAt(0).Latest!.Partial && legacy.JourneysAt(0).Latest!.Completed < legacy.Trips,
        "Do not backfill trips already underway during upgrade");
}

static void ChangingLifts()
{
    var t = AtCapacity();
    Ok(t.Decide(t.House(Tower.PostCard).Alternative));
    Ok(t.SetExpress(true));
    Ok(t.Research(PlanKind.Interchange));
    var other = Tower.Load(t.Save());
    Ok(other.Schedule(1, (int)Service.Connections));
    Until(t, 1439);
    Until(other, 1439);
    Require(t.JourneysAt(0).Latest!.Stairs > 0 && t.JourneysAt(0).Latest!.Boardings > 0,
        "Short walks up the stairs contribute trips without boardings");
    Require(other.ServiceAt(1).Service == Service.Connections && other.ServiceAt(1).Minutes != t.ServiceAt(1).Minutes,
        "Letting connecting passengers go first changes real queues");
    var moving = t.People.First(p => p.HomeId == 4 && p.State == Activity.Home);
    var night = t.JourneysAt(3).Latest!;
    int completed = night.Completed, boarded = night.Boardings, transfers = night.Transfers, minutes = night.Minutes;
    int connections = night.Connections, firstWait = night.FirstWait, connectionWait = night.ConnectionWait;
    Ok(t.MoveHome(moving.Id, 14));
    t.Tick();
    Require(t.Minute == 0 && night.Pending == 1 && night.Completed == completed,
        "Midnight does not finish a trip across the building");
    var clone = TowerTransfer.OpenFile(TowerTransfer.Capture(t));
    int elapsed = 1;
    while (night.Pending > 0 && elapsed < 200)
    {
        if (moving.State == Activity.Waiting)
        {
            if (moving.Y == 2) firstWait++;
            else connectionWait++;
        }
        t.Tick(); clone.Tick(); elapsed++;
        if (elapsed % 3 == 0) clone = Tower.Load(clone.Save());
    }
    Require(t.Save() == clone.Save() && night.Day == t.Day - 1 && night.Pending == 0 &&
        night.Completed == completed + 1 && night.Boardings == boarded + 2 && night.Transfers == transfers + 1 &&
        night.Minutes == minutes + elapsed && night.Connections == connections + 1 &&
        night.FirstWait == firstWait && night.ConnectionWait == connectionWait,
        "Two different waits, one door-to-door clock across a saved midnight");
    Until(t, 300);
    Require(t.JourneysAt(3).After?.Day != night.Day, "One trip is too small for a comparison");
}

static void Setbacks()
{
    var t = Build(Home, Cafe, Cafe);
    for (int i = 0; i < 16 && !t.People.Any(p => t.ConcernFor(p)?.Kind == "noise"); i++)
    {
        t.Tick();
        Until(t, 0);
    }
    var a = t.People.First(p => t.ConcernFor(p)?.Kind == "noise");
    Require(a.Happiness < 60 && t.Talk(a.Id)!.Topic == "trouble" && t.Talk(a.Id)!.Detail.Contains("floor 1"),
        "A bad night is visible on the card and takes over the conversation");
    var copy = Tower.Load(t.Save());
    Require(copy.Talk(a.Id)!.Detail == t.Talk(a.Id)!.Detail, "The cause survives a reload");
    int before = a.Happiness;
    Ok(t.Decide(t.House(1).Action));
    Require(t.RoomAt(1, 0).Noise < 12 && a.Happiness > before && t.ConcernFor(a)?.Kind != "noise",
        "A real acoustic change removes the complaint");
    t.Tick();
    Until(t, 0);
    copy.Tick();
    Until(copy, 0);
    Require(a.Happiness > copy.People.First(p => p.Id == a.Id).Happiness, "A quieter night improves the outcome");
}

var tests = new (string Name, Action Run)[]
{
    (nameof(Journeys), Journeys), (nameof(ChangingLifts), ChangingLifts),
    (nameof(Services), Services), (nameof(Setbacks), Setbacks), (nameof(Places), Places), (nameof(Connections), Connections), (nameof(Community), Community), (nameof(HouseholdBooks), HouseholdBooks), (nameof(CrowdedCommunity), CrowdedCommunity),
    (nameof(CityVisitors), CityVisitors), (nameof(DirectorCases), DirectorCases), (nameof(Innovations), Innovations),
    (nameof(QuayHotels), QuayHotels),
    (nameof(Conversation), Conversation), (nameof(Letters), Letters), (nameof(Transfer), Transfer), (nameof(Construction), Construction), (nameof(Economy), Economy),
    (nameof(Snapshots), Snapshots), (nameof(Rush), Rush),
    (nameof(Conversion), Conversion), (nameof(FullTower), FullTower),
    (nameof(Grow), Grow), (nameof(Rebuild), Rebuild), (nameof(HouseLife), HouseLife), (nameof(Stress), Stress)
};
foreach (var test in tests)
{
    test.Run();
    Console.WriteLine("Passed " + test.Name);
}
Console.WriteLine($"{tests.Length} simulation scenarios passed");
