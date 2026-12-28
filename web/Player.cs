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

    [JSExport] public static void EnableVoices(bool demo) { view.CanNarrate = true; view.IsDemo = demo; }
    [JSExport] public static string VoiceName() => view.DirectorScene ? view.ActiveCard.Title : view.Talking?.Speaker.Name ?? "";
    [JSExport] public static string VoiceDetail() => view.DirectorScene ? view.ActiveCard.Text : view.Talking?.Detail ?? "";
    [JSExport] public static string VoiceLocal() => view.DirectorScene ? view.Tower.CaseTerms(false) : view.ConversationText;
    [JSExport] public static string LiningLabel() =>
        view.LiningAction == "" ? "" : $"Soundproof demo flat · {Tower.LiningPrice} kr";
    [JSExport]
    public static string VoiceScene()
    {
        if (view.CanNarrate && view.DirectorScene) return view.Tower.CaseScene;
        var talk = view.Talking;
        if (!view.CanNarrate || talk == null) return "";
        var p = talk.Speaker;
        int history = p.FriendId == 0 ? 0 : p.MetDay == view.Tower.Day ? 1 : 2;
        return $"{talk.Topic}:{history}:{p.Id % 3}";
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
                string label = $"Floor {f}, {(w == 0 ? "left" : "right")} · {Tower.Label(r.Kind)}";
                rooms.Add(new RoomText("room-" + (f * 2 + w), label, r.Kind == RoomKind.Empty ? "" :
                    $"Today’s income {r.Revenue} kr. Visits today {r.Visits}. Daily upkeep {r.Cost} kr." +
                    (r.Kind == RoomKind.Hotel ? $" {r.Visits} of {t.Beds} check-ins. " +
                        (r.Ready ? "Ready for guests." : "Awaiting housekeeping.") : "")));
            }
        var people = new List<PersonText>();
        foreach (var p in t.People)
            people.Add(new PersonText(p.Id, p.Name, ActivityText(p), p.Happiness, p.Story, p.Role == RoomKind.Hotel ? (p.Visitor ? "Hotel guest" : "Housekeeper") : p.Visitor ? "Visitor" : Tower.Label(p.Role), p.Floor, p.Savings));
        var data = new Overview(t.Day, $"{t.Minute/60:00}:{t.Minute%60:00}", t.Cash, t.Stars, t.Hint,
            t.DailyIncome, t.DailyCosts, t.LastNet, t.Lifts.Count, t.Capacity, t.Waiting, t.MeanWait,
            t.MaxWait, t.Trips, t.Express, rooms, people, new List<string>(t.Journal),
            view.ActiveTab, view.ActiveSlot, view.ActivePerson, view.ActiveRoom, view.Paused,
            view.ActiveCard.Title + ". " + view.ActiveCard.Text, view.MemoryText, t.Paper, t.PostStatus, t.StairTrips, t.Transit == TransitPlan.Stairs, view.ConversationText,
            view.PlanSummary, t.SkyLobby, t.Transfers, t.Alert);
        return JsonSerializer.Serialize(data, WebJson.Default.Overview);
    }
}

internal record PersonText(int Id, string Name, string Activity, int Happiness, string Story, string Role, int Floor, int Savings);
internal record RoomText(string Id, string Name, string Details);
internal record Overview(int Day, string Time, int Cash, int Stars, string Hint, int Income, int Expenses,
    int Net, int Lifts, int Capacity, int Waiting, int MeanWait, int MaxWait, int Trips, bool Express,
    List<RoomText> Rooms, List<PersonText> People, List<string> Journal, int Tab, int Slot, int Person,
    int Room, bool Paused, string Card, string Memory, string Paper, string Mail, int StairTrips, bool Stairs, string Conversation,
    string Plans, bool SkyLobby, int Transfers, string Alert);

[JsonSerializable(typeof(List<Hit>))]
[JsonSerializable(typeof(Overview))]
[JsonSerializable(typeof(Checkpoint))]
[JsonSourceGenerationOptions(IncludeFields = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
internal partial class WebJson : JsonSerializerContext {}
