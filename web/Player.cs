using System;
using System.Collections.Generic;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using System.Text.Json.Serialization;
using Floor.Host;
using Floor.Network;
using Floor.Simulation;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("browser")]

namespace Floor.Web;

// The browser and Unity share both the simulation and the game controller.
// Keep DOM focus, browser storage and frame scheduling on the JS side.
internal static partial class Player
{
    static GameView view;
    static readonly Drawing surface = new();
    static readonly List<Hit> previous = new();
    static string announced;

    public static void Main() {}

    [JSExport]
    public static void Start(string save, bool reducedMotion)
    {
        view = new GameView(save, reducedMotion) { ShowAccess = true };
    }

    [JSExport] public static void Invoke(string id) => view.Invoke(id);
    [JSExport] public static void Key(string key) => view.Key(key);
    [JSExport] public static void Tap(double x, double y) => view.Tap((float)x, (float)y);
    [JSExport] public static void Scroll(double delta) => view.Scroll((float)delta);
    [JSExport] public static bool Fits() => view.FitTower;
    [JSExport] public static void SetFit(bool value) => view.FitTower = value;
    [JSExport] public static bool IsProposal() => view.DirectorScene;
    [JSExport] public static void Reading(bool value) => view.Reading = value;
    [JSExport] public static string Save() => view.Save();
    [JSExport] public static void ConnectNeighbours(int id, int other, int day) => view.ConnectNeighbours(id, other, day);
    [JSExport] public static string ChangeLife(int id, string choice, int target) => view.ChangeLife(id, choice, target);

    [JSExport] public static void EnableLibrary() => view.CanManage = true;
    [JSExport] public static string TowerName() => view.Tower.Name;
    [JSExport] public static bool Rename(string name) => view.Tower.Rename(name);
    [JSExport]
    public static string NewSave(string name)
    {
        var t = new Tower();
        return t.Rename(name) ? t.Save() : "";
    }

    [JSExport]
    public static string InspectTower(string save)
    {
        try
        {
            var t = Tower.Load(save);
            var info = new TowerInfo(t.Name, t.Day, t.Top + 1, t.People.Count);
            return JsonSerializer.Serialize(info, WebJson.Default.TowerInfo);
        }
        catch (FormatException) { return ""; }
    }

    [JSExport] public static void EnableVoices(bool demo) { view.CanNarrate = true; view.IsDemo = demo; }
    [JSExport] public static string VoiceName() => view.DirectorScene ? view.ActiveCard.Title : view.Talking?.Speaker.Name ?? "";
    [JSExport] public static string VoiceDetail() => view.DirectorScene ? view.ActiveCard.Text : view.Talking?.Detail ?? "";
    [JSExport] public static string VoiceLocal() => view.DirectorScene ? view.Tower.LocalDebate : view.ConversationText;
    [JSExport] public static string LiningLabel() =>
        view.LiningAction == "" ? "" : $"Soundproof the flat · {Tower.LiningPrice} kr";
    [JSExport]
    public static string VoiceScene()
    {
        if (view.CanNarrate && view.DirectorScene) return view.Tower.CaseScene;
        var talk = view.Talking;
        if (!view.CanNarrate || talk == null) return "";
        return $"{talk.Topic}:{talk.Speaker.Id}";
    }

    // Only read on Ask more. Names, floors and ids stay in the local renderer.
    [JSExport]
    public static string VoiceContext()
    {
        var talk = view.Talking;
        var t = view.Tower;
        var p = talk.Speaker;
        static string Given(Person person) => person.Name.Split(' ')[0];
        string friend = talk.Other != null && talk.Other.Id == p.FriendId &&
            talk.Other.LinkTo(p.Id)?.Friendly == true ? Given(talk.Other) : "";
        var issue = t.ConcernFor(p);
        bool aboutHome = issue?.Kind == "noise" || issue?.Kind == "rest" || talk.Topic == "noise" || talk.Topic == "quiet" || talk.Topic == "home";
        int location = aboutHome && p.Resident ? p.HomeId : p.Floor * 2 + p.Wing;
        var customers = new List<Person>();
        var peers = new List<Person>();
        string clerk = "";
        foreach (var other in t.People)
        {
            if ((aboutHome ? other.HomeId : other.Floor * 2 + other.Wing) != location) continue;
            if (other.Visitor) customers.Add(other);
            else if (p.Visitor) clerk = Given(other);
            else if (other.Id != p.Id) peers.Add(other);
        }
        // Both sides of a counter recognise the same regular each day.
        var regular = customers.Count == 0 ? null : customers[(t.Day - 1) % customers.Count];
        string peer = peers.Count == 0 ? "" : Given(peers[(p.Id + t.Day) % peers.Count]);
        int Nearby(RoomKind kind)
        {
            int best = 0;
            for (int floor = 1; floor <= t.Top; floor++)
                if ((t.KindAt(floor, 0) == kind || t.KindAt(floor, 1) == kind) &&
                    (best == 0 || Math.Abs(floor - location / 2) < Math.Abs(best - location / 2))) best = floor;
            return best;
        }
        var facts = new VoiceFacts(p.Id, t.Day, t.Minute, talk.Topic, aboutHome ? "Home" : p.Role.ToString(), location / 2,
            p.Wait, p.Destination, friend, p.MetDay == t.Day, peer, clerk,
            regular == null ? "" : Given(regular), customers.IndexOf(p), customers.IndexOf(regular),
            Nearby(RoomKind.Cafe), Nearby(RoomKind.Shop), Nearby(RoomKind.Library), Nearby(RoomKind.Garden),
            t.SkyLobby ? t.Junction : 0,
            !p.Visitor && t.Day == t.EveningDay && t.Minute < 1140 ? t.Evening.ToString() : "",
            p.HomeId / 2, p.WorkId > 0 ? p.WorkId / 2 : 0, p.Seeking, p.LastSupport, issue, t.RoomAt(location / 2, location % 2).PlaceName);
        return JsonSerializer.Serialize(facts, WebJson.Default.VoiceFacts);
    }

    [JSExport]
    public static string ExportFile() =>
        JsonSerializer.Serialize(TowerTransfer.Capture(view.Tower), WebJson.Default.Checkpoint);

    [JSExport]
    public static string InspectFile(string file)
    {
        if (string.IsNullOrEmpty(file) || file.Length > TowerTransfer.Limit) return "";
        try
        {
            var tower = TowerTransfer.OpenFile(JsonSerializer.Deserialize(file, WebJson.Default.Checkpoint));
            return JsonSerializer.Serialize(TowerTransfer.Capture(tower), WebJson.Default.Checkpoint);
        }
        catch (Exception ex) when (ex is FormatException || ex is JsonException)
        {
            return "";
        }
    }

    [JSExport]
    public static string InspectBackup(string backup)
    {
        try
        {
            return JsonSerializer.Serialize(TowerTransfer.Capture(Tower.Load(backup)), WebJson.Default.Checkpoint);
        }
        catch (FormatException) { return ""; }
    }

    [JSImport("controls", "floor")] static partial void Controls(string json);
    [JSImport("announce", "floor")] static partial void Announce(string status);

    static bool TargetsChanged()
    {
        if (previous.Count != view.Targets.Count) return true;
        for (int i = 0; i < previous.Count; i++)
        {
            Hit a = previous[i], b = view.Targets[i];
            if (a.Id != b.Id || a.Label != b.Label || a.Selected != b.Selected ||
                a.X != b.X || a.Y != b.Y || a.W != b.W || a.H != b.H) return true;
        }
        return false;
    }

    [JSExport]
    public static bool Render(double seconds, double width, double height, bool showPicture)
    {
        view.Update((float)seconds);
        surface.Begin(showPicture);
        view.Draw(surface, (float)width, (float)height);
        if (showPicture) surface.Flush();
        if (TargetsChanged())
        {
            previous.Clear();
            previous.AddRange(view.Targets);
            Controls(JsonSerializer.Serialize(previous, WebJson.Default.ListHit));
        }
        if (announced != view.Status) Announce(announced = view.Status);
        return view.NeedsSave;
    }

    static string Occupation(Person p) => p.Role switch
    {
        RoomKind.Hotel => p.Visitor ? "Hotel guest" : "Housekeeper",
        RoomKind.Shop => p.Visitor ? "Shop customer" : "Shopkeeper",
        RoomKind.Cafe => p.Visitor ? "Café guest" : "Barista",
        RoomKind.Office => "Office worker",
        _ => p.Seeking ? "Looking for work" : p.WorkId == Person.Remote ? "Works from home" : "Commuter"
    };

    static string ActivityText(Person person) => person.State switch
    {
        Activity.Away => "Outside the tower",
        Activity.Walking => "Walking to " + (person.Destination == 0 ? "the lobby" : $"floor {person.Destination}"),
        Activity.Waiting => $"Waiting for a lift for {person.Wait} min",
        Activity.Stairs => $"Taking the stairs to floor {person.Destination}",
        Activity.Riding => $"Riding to floor {person.Destination}",
        Activity.Home => "At home",
        Activity.Sleeping => "Staying overnight",
        Activity.Working => "Working",
        Activity.Shopping => "Shopping",
        Activity.Eating => "Eating",
        Activity.Resting => "Resting",
        _ => ""
    };

    static string BudgetDetails(Tower t)
    {
        int vacancies = 0, searching = 0, careful = 0, help = 0;
        for (int i = 2; i < (t.Top + 1) * 2; i++) vacancies += t.Vacancies(i);
        foreach (var p in t.People)
        {
            if (p.Seeking) searching++;
            if (p.CuttingBack) careful++;
            help += Math.Max(0, p.LastSupport);
        }
        string total = t.LastShortfall == 0 ? "" : $" Unpaid rent reduced yesterday’s income by {t.LastShortfall} kr.";
        if (help > 0) total += $" Neighbours shared {help} kr to cover bills.";
        if (careful > 0) total += $" {careful} cutting back on café and shop visits.";
        return $"Books close at midnight. {vacancies} job openings. {searching} looking for work." + total;
    }

    // An on-demand snapshot. No recurring speech for the clock or moving people.
    [JSExport]
    public static string Describe()
    {
        Tower t = view.Tower;
        var rooms = new List<RoomText>();
        for (int f = t.Top; f >= 1; f--)
            for (int w = 0; w <= 1; w++)
            {
                Room r = t.RoomAt(f, w);
                int id = f * 2 + w;
                string use = r.Kind == RoomKind.Home ? $" {t.Occupants(id)} of 4 places taken." :
                    r.Kind == RoomKind.Office ? $" {t.Vacancies(id)} of 8 desks available." :
                    r.Kind == RoomKind.Hotel || Tower.Sale(r.Kind) > 0 ? (t.Vacancies(id) > 0 ? " Hiring." : " Staff hired.") : "";
                string label = $"Floor {f}, {(w == 0 ? "left" : "right")} · {Tower.Label(r.Kind)}";
                if (r.Sign != 0) label += " · " + r.PlaceName;
                rooms.Add(new RoomText("room-" + id, label, r.Kind.ToString(), r.Style, r.Kind == RoomKind.Empty ? "" :
                    $"Today’s income {r.Revenue} kr. Visits today {r.Visits}. Daily upkeep {r.Cost} kr." + use +
                    (r.Kind == RoomKind.Hotel ? $" {r.Visits} of {t.Beds} check-ins. " +
                        (r.Ready ? "Ready for guests." : "Awaiting housekeeping.") : "")));
            }
        var people = new List<PersonText>();
        foreach (var p in t.People)
            people.Add(new PersonText(p.Id, p.Name, ActivityText(p), p.Happiness, p.Story, Occupation(p),
                p.Floor, p.Savings, p.Wing, p.FriendId, p.MetDay,
                p.HomeId, p.WorkId, p.VisitId, p.HouseholdId, p.CuttingBack, t.ConcernFor(p), p.BudgetReason));
        var departed = new List<FormerText>();
        if (view.ActiveTab == 2)
            foreach (var p in t.Former) departed.Add(new FormerText(p.Id, p.Name, p.Day, p.Address, p.Memory));
        var data = new Overview(t.Day, $"{t.Minute/60:00}:{t.Minute%60:00}", t.Cash, t.Stars, t.Hint,
            t.DailyIncome, t.DailyCosts, t.LastNet, t.Lifts.Count, t.Capacity, t.Waiting, t.MeanWait,
            t.MaxWait, t.Trips, t.Express, rooms, people, new List<string>(t.Journal),
            view.ActiveTab, view.ActiveSlot, view.ActivePerson, view.ActiveRoom, view.Paused,
            view.ActiveCard.Title + ". " + view.ActiveCard.Text, view.MemoryText, t.Paper, t.PostStatus, t.StairTrips, t.Transit == TransitPlan.Stairs, view.ConversationText,
            view.PlanSummary, t.SkyLobby, t.Transfers, t.Alert, departed, BudgetDetails(t), Circle(t), Directory(t), t.Name, t.Junction, Traffic(t), view.Status, view.ActiveCard.Title, view.ActiveCard.Text,
            t.HotelMarket, t.Minute >= Tower.LastFerry);
        return JsonSerializer.Serialize(data, WebJson.Default.Overview);
    }
}

internal record VoiceFacts(int Id, int Day, int Minute, string Topic, string Role, int Floor, int Wait,
    int DestinationFloor, string Friend, bool MetToday, string Peer, string Clerk, string Regular,
    int Customer, int RegularIndex, int Cafe, int Shop, int Library, int Garden, int Junction, string Tonight,
    int HomeFloor, int WorkFloor, bool Seeking, int Support, Concern Issue, string Place);
internal record TowerInfo(string Name, int Day, int Floors, int People);
internal record PersonText(int Id, string Name, string Activity, int Happiness, string Story, string Role, int Floor, int Savings, int Wing, int FriendId, int MetDay,
    int HomeId, int WorkId, int VisitId, int HouseholdId, bool CuttingBack, Concern Issue, string BudgetReason);
internal record FormerText(int Id, string Name, int Day, string Address, string Memory);
internal record RoomText(string Id, string Name, string Kind, int Style, string Details);
internal record Overview(int Day, string Time, int Cash, int Stars, string Hint, int Income, int Expenses,
    int Net, int Lifts, int Capacity, int Waiting, int MeanWait, int MaxWait, int Trips, bool Express,
    List<RoomText> Rooms, List<PersonText> People, List<string> Journal, int Tab, int Slot, int Person,
    int Room, bool Paused, string Card, string Memory, string Paper, string Mail, int StairTrips, bool Stairs, string Conversation,
    string Plans, bool SkyLobby, int Transfers, string Alert, List<FormerText> Former, string BudgetDetails, CircleText Circle, List<PlaceText> Places, string Name, int Junction, TrafficText Traffic, string Status, string Desk, string CardText,
    HotelForecast HotelMarket, bool LastFerryGone);

[JsonSerializable(typeof(List<Hit>))]
[JsonSerializable(typeof(Overview))]
[JsonSerializable(typeof(VoiceFacts))]
[JsonSerializable(typeof(LifeText))]
[JsonSerializable(typeof(Checkpoint))]
[JsonSerializable(typeof(TowerInfo))]
[JsonSourceGenerationOptions(IncludeFields = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
internal partial class WebJson : JsonSerializerContext {}
