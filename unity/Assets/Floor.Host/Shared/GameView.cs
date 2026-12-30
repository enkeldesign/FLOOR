using System;
using System.Collections.Generic;
using System.Globalization;
using Floor.Simulation;

namespace Floor.Host
{
    // One controller for touch, keyboard and the text interface. The view owns
    // the camera and pause state. Only Tower owns changes to the simulation.
    public sealed partial class GameView
    {
        public Tower Tower { get; private set; }
        public int ActivePerson => tab == 2 && person < Tower.People.Count ? Tower.People[person].Id : -1;
        public int ActiveRoom => room;
        string reply = "";
        bool RequiresReply => card == Tower.PostCard || card == Tower.CaseCard || card == Tower.CityCard;
        public bool CanManage { get; set; }
        string SignName => Tower.Name.Length > 10 ? Tower.Name.Substring(0, 9) + "…" : Tower.Name;
        public HouseCard ActiveCard
        {
            get
            {
                var page = Tower.House(card);
                if (reply == "") return page;
                bool b = reply == page.Alternative;
                if (!b && reply != page.Action) return page;
                return new HouseCard(b ? page.OtherLabel : page.Label, card == Tower.CityCard ? Tower.CityTerms(b) :
                    card == Tower.CaseCard ? Tower.CaseTerms(b) : Tower.LetterTerms(b),
                    "post-back", "Back", "sign-" + reply, "Confirm");
            }
        }
        public string MemoryText
        {
            get
            {
                if (ActivePerson < 0 || memory < 0) return "";
                var entries = Tower.People[person].Memories;
                return memory < entries.Count ? entries[memory] : "";
            }
        }
        public int ActiveSlot => slot;
        public int ActiveTab => tab;
        public bool ShowingOverview { get; private set; }
        public bool FitTower { get; set; }
        public bool Reading { get; set; }
        public bool DirectorScene => tab == 4 && !ShowingOverview && card == Tower.CaseCard && Tower.Pending && reply == "";
        public bool Paused => Reading || paused || restart || reply != "" || Talking != null;
        public bool IsDemo { get; set; }
        public bool CanNarrate { get; set; }
        public Conversation Talking { get; private set; }
        bool connections;
        public string ConversationText
        {
            get
            {
                var talk = Talking;
                if (talk == null) return "";
                if (!connections) return $"“{talk.Line}”";
                var other = talk.Other;
                if (other == null) return talk.Speaker.Visitor
                    ? "I’m just visiting. Maybe I’ll meet someone in the queue on my way home."
                    : "I don’t know anyone here yet. Is someone in another room looking for a friend too?";
                if (!talk.CanIntroduce)
                {
                    if (talk.Speaker.LinkTo(other.Id)?.Kind == Bond.Partner)
                        return $"“{other.Name} and I are partners. We still leave each other little notes by the lift.”";
                    if (talk.Speaker.MetDay == Tower.Day) return $"“{other.Name} and I became friends today. Next time we meet I’ll know what to say.”";
                    return $"“{other.Name}? We’ve been friends since day {talk.Speaker.MetDay}. I wonder what they’re up to.”";
                }
                string job = other.Role == RoomKind.Home ? "lives" : "works";
                return $"“{other.Name} {job} on floor {other.Floor}. {talk.Reason} Would you introduce us?”";
            }
        }
        public string TalkAction => Talking?.Other == null ? "" :
            (Talking.CanIntroduce ? "introduce-" : "visit-") + Talking.Speaker.Id + "-" + Talking.Other.Id + "-" + Tower.Day;
        public string LiningAction
        {
            get
            {
                if (Talking?.Topic != "noise" || Tower.Cash < Tower.LiningPrice) return "";
                var p = Talking.Speaker;
                string action = "line-" + p.HomeId;
                return Tower.House(1).Action == action ? action : "";
            }
        }
        public string Status { get; private set; } = "";
        public bool NeedsSave { get; private set; }
        public bool ShowAccess { get; set; }
        public IReadOnlyList<Hit> Targets => targets;
        readonly List<Hit> targets = new List<Hit>(48);
        readonly bool quiet;
        static readonly string[] Titles = { "Build", "Lifts", "People", "Cash", "Tower", "Plans" };
        static readonly int[] Rates = { 1, 4, 12 };
        int card, memory = -1, plan = -1;
        bool catalogue;
        int speed, tab, slot = 2, person, room = -1;
        bool paused, restart, retiring, follow = true;
        float remainder, time, scroll, maxScroll, toastTime;
        string toast = "";
        float W, H, scale, stageW, stageTop, stageH, panelX, panelY, panelW, head, body;
        bool split;
        float unit, left, ground, level;
        ISurface surface;
        readonly List<(float X, float Y, int Person)> peopleAt = new List<(float, float, int)>();

        public GameView(string save, bool reducedMotion)
        {
            quiet = reducedMotion;
            if (!string.IsNullOrEmpty(save))
            {
                try { Tower = Tower.Load(save); }
                catch (FormatException) { Say("Could not read your save. A new game has started."); }
            }
            Tower ??= new Tower();
            slot = Next(1, 1);
            if (Status == "") Status = Tower.Hint;
        }

        public string Save()
        {
            string result = Tower.Save();
            NeedsSave = false;
            return result;
        }

        public void Update(float seconds)
        {
            float dt = Math.Max(0, Math.Min(seconds, .25f));
            time = (time + dt) % 3600;
            toastTime = Math.Max(0, toastTime - dt);
            if (Paused || Tower.Top < 0) return;
            remainder += dt * Rates[speed] * 4;
            while (remainder >= 1)
            {
                remainder -= 1;
                bool pending = Tower.Pending, visiting = Tower.CityVisit;
                Tower.Tick();
                if (!pending && Tower.Pending)
                {
                    NeedsSave = true;
                    Say(Tower.Alert);
                }
                if (!visiting && Tower.CityVisit) Say(Tower.VisitorTitle + " in the lobby. Review the invitation in Tower.");
                if (Tower.Minute % 60 == 0) NeedsSave = true;
                if (Tower.Minute == 0)
                    Say(Tower.Mail == Letter.Neighbours ? Tower.PostStatus :
                        "Day " + Tower.Day + "   ·   Yesterday’s net " + Signed(Tower.LastNet) + " kr");
                if (Tower.Minute == 1140 && Tower.EveningDay == Tower.Day)
                {
                    NeedsSave = true;
                    Say(Tower.PostStatus);
                }
            }
        }

        void Say(string message)
        {
            Status = toast = message;
            toastTime = 3.8f;
        }

        static string Num(int amount) => amount.ToString("#,0", CultureInfo.InvariantCulture);
        static string Signed(int value) => (value > 0 ? "+" : "") + Num(value);
        static string Side(int id) => id % 2 == 0 ? "left" : "right";
        static string Plan(int id) => "Floor " + (id / 2) + " · " + Side(id);
        static string Clock(int m) => (m / 60).ToString("00") + ":" + (m % 60).ToString("00");
        static float Clamp(float v, float min, float max) => Math.Max(min, Math.Min(v, max));

        int Next(int current, int dir)
        {
            int n = 2 * Math.Min(Tower.FloorLimit, Math.Max(1, Tower.Top + 1));
            for (int i = 1; i <= n; i++)
            {
                int k = 2 + ((current - 2 + dir * i + n * 2) % n);
                if (Tower.KindAt(k / 2, k % 2) == RoomKind.Empty) return k;
            }
            return -1;
        }

        public void Scroll(float deltaY)
        {
            if (FitTower) return;
            follow = false;
            scroll = Clamp(scroll + deltaY / scale, 0, maxScroll);
        }

        public void Key(string key)
        {
            switch (key)
            {
                case " ": case "p": case "P": Invoke("pause"); break;
                case "+": case "=": Invoke("speed"); break;
                case "-": speed = (speed + Rates.Length - 1) % Rates.Length; paused = false; break;
                case "1": case "2": case "3": case "4": case "5": case "6": Invoke("tab-" + (key[0] - '1')); break;
                case "z": case "Z": Invoke("fit"); break;
                case "ArrowLeft": Invoke("prev"); break;
                case "ArrowRight": Invoke("next"); break;
                case "ArrowUp": Scroll(level * scale); break;
                case "ArrowDown": Scroll(-level * scale); break;
                case "Home": Scroll(-100000); break;
                case "End": Scroll(100000); break;
                case "Escape": ShowingOverview = false; plan = -1; catalogue = false; Talking = null; reply = ""; memory = -1; restart = retiring = false; room = -1; toastTime = 0; Status = Tower.Hint; break;
            }
        }

        public void Tap(float x, float y)
        {
            for (int i = targets.Count - 1; i >= 0; i--)
            {
                Hit b = targets[i];
                if (x >= b.X && x < b.X + b.W && y >= b.Y && y < b.Y + b.H)
                {
                    Invoke(b.Id);
                    return;
                }
            }
            x /= scale; y /= scale;
            if (x > stageW || y < stageTop || y > stageTop + stageH || restart) return;
            if (FitTower && level < 43 && x >= left && x <= left + 440 * unit)
            {
                int selected = (int)Math.Floor((ground - y) / level);
                if (selected < 0 || selected > Tower.Top) return;
                FitTower = false;
                Invoke(selected == 0 ? "tab-1" : "room-" + (selected * 2 + (x > stageW / 2 ? 1 : 0)));
                if (selected == 0) { scroll = 0; follow = false; }
                return;
            }
            int closest = -1;
            float best = 19 * 19;
            foreach (var p in peopleAt)
            {
                float dx = x - p.X, dy = y - p.Y;
                if (dx * dx + dy * dy >= best) continue;
                best = dx * dx + dy * dy;
                closest = p.Person;
            }
            if (closest != -1) { person = closest; Invoke("tab-2"); return; }
            int floor = (int)Math.Floor((ground - y) / level);
            if (floor < 0 || floor > Tower.Top || x < left || x > left + unit * 440) return;
            if (floor == 0 || Math.Abs(x - stageW * .5f) < unit * 44) { Invoke("tab-1"); return; }
            Invoke("room-" + (floor * 2 + (x > stageW * .5f ? 1 : 0)));
        }

        public void ConnectNeighbours(int id, int other, int day)
        {
            if (id < 1 || ActivePerson != id || Reading || Talking != null) return;
            string error = Tower.Introduce(id, other, day);
            if (error == "")
            {
                NeedsSave = true;
                memory = -1;
                Say(Tower.Journal[0]);
            }
            else Say(error);
        }

        public string ChangeLife(int id, string choice, int target)
        {
            if (ActivePerson != id || id < 1 || Talking != null) return "Choose a neighbour first.";
            string name = Tower.People[person].Name;
            string error = choice switch
            {
                "home" => Tower.MoveHome(id, target),
                "job" => Tower.TakeJob(id, target),
                "share" => Tower.ShareHousehold(id, target),
                _ => "Choose a change."
            };
            if (error != "") return error;
            memory = -1;
            if (ActivePerson != id)
            {
                person = 0;
                Say(name + " has left the tower.");
            }
            else Say(name + " · " + Tower.People[person].Story);
            NeedsSave = true;
            return "";
        }

        private bool Route(string id)
        {
            string[] parts = id.Split('-');
            if (parts.Length < 2 || !int.TryParse(parts[1], out int key)) return false;
            string error, success;
            if (parts[0] == "service" && parts.Length == 3 && int.TryParse(parts[2], out int mode))
            {
                error = Tower.Schedule(key, mode);
                success = "Daily timetable updated.";
            }
            else if (parts[0] == "priority" && parts.Length == 2)
            {
                error = Tower.Call(key);
                success = key == 0 ? "Priority cleared." : "Next suitable lift requested.";
            }
            else if (parts[0] == "zone" && parts.Length == 2)
            {
                error = Tower.Zone(key);
                success = "Lift B starts at floor " + key + ".";
            }
            else return false;
            if (error == "") NeedsSave = true;
            Status = error == "" ? success : error;
            return true;
        }

        public void Invoke(string id)
        {
            if (string.IsNullOrEmpty(id) || Reading) return;
            if (id == "fit")
            {
                FitTower = !FitTower;
                follow = true;
                Status = FitTower ? "Whole tower view. Zoom adjusts as you build." : "Detailed view.";
                return;
            }
            if (tab == 2 && id.StartsWith("person-", StringComparison.Ordinal) && int.TryParse(id.Substring(7), out int selected))
            {
                for (int i = 0; i < Tower.People.Count; i++)
                {
                    if (Tower.People[i].Id != selected) continue;
                    person = i;
                    Talking = null;
                    memory = -1;
                    connections = false;
                    follow = true;
                    toastTime = 0;
                    Status = Tower.People[i].Name + ". " + Tower.People[i].Story;
                    break;
                }
                return;
            }
            bool wasPaused = Paused;
            if (Talking != null)
            {
                var talk = Talking;
                if (id == "line-home")
                {
                    if (connections || LiningAction == "") return;
                    string problem = Tower.Decide(LiningAction);
                    if (problem == "")
                    {
                        NeedsSave = true;
                        Talking = Tower.Talk(ActivePerson);
                    }
                    Status = problem == "" ? Tower.Journal[0] : problem;
                    return;
                }
                if (id == "connections" || id == "talk-back" && connections)
                {
                    connections = id == "connections";
                    Status = ConversationText;
                    return;
                }
                if (connections && talk.Other != null && id == TalkAction)
                {
                    if (talk.CanIntroduce)
                    {
                        string introError = Tower.Introduce(talk.Speaker.Id, talk.Other.Id, Tower.Day);
                        if (introError == "") NeedsSave = true;
                        Talking = Tower.Talk(ActivePerson);
                        Status = introError == "" ? Tower.Journal[0] : introError;
                        return;
                    }
                    for (int i = 0; i < Tower.People.Count; i++)
                        if (Tower.People[i].Id == talk.Other.Id) { person = i; break; }
                    follow = true;
                    id = "talk-back";
                }
                Talking = null;
                if (id == "talk-back")
                {
                    Status = Tower.People[person].Name + ". " + Tower.People[person].Story;
                    return;
                }
            }
            if (id == "talk" && ActivePerson > 0)
            {
                memory = -1;
                connections = false;
                Talking = Tower.Talk(ActivePerson);
                toastTime = 0;
                Status = Talking.Speaker.Name + ". " + ConversationText;
                return;
            }
            if (id == "meeting" && Tower.Pending) { Invoke("tab-4"); card = Tower.CaseCard; Status = ActiveCard.Title + ". " + ActiveCard.Text; return; }
            if (id == "city" && Tower.CityVisit) { Invoke("tab-4"); card = Tower.CityCard; Status = ActiveCard.Title + ". " + ActiveCard.Text; return; }
            if (id == "post") { Invoke("tab-4"); card = Tower.PostCard; Status = ActiveCard.Title + ". " + ActiveCard.Text; return; }
            if (reply != "")
            {
                string pending = reply;
                reply = "";
                if (id == "post-back") { Status = ActiveCard.Text; return; }
                if (id == "sign-" + pending)
                {
                    if (tab != 4 || !RequiresReply) return;
                    string problem = Tower.Decide(pending);
                    if (problem == "")
                    {
                        if (slot < 2) slot = Next(1, 1);
                        NeedsSave = follow = true;
                    }
                    Say(problem == "" ? Tower.Journal[0] : problem);
                    return;
                }
            }
            if (id.StartsWith("post-", StringComparison.Ordinal) || id.StartsWith("case-", StringComparison.Ordinal) || id.StartsWith("city-", StringComparison.Ordinal))
            {
                if (tab != 4 || !RequiresReply || (id != ActiveCard.Action && id != ActiveCard.Alternative)) return;
                reply = id;
                Status = ActiveCard.Title + ". " + ActiveCard.Text;
                return;
            }
            if (retiring && id == "back") { retiring = false; Status = "Demolition cancelled"; return; }
            if (id != "confirm-remove") retiring = false;
            if (restart && id != "confirm" && id != "cancel") restart = false;
            toastTime = 0;
            if (id == "tab-stats" || id == "tower-summary")
            {
                Invoke("tab-4");
                ShowingOverview = true;
                Status = "Tower overview";
                return;
            }
            if (id == "tower-desk" && tab == 4)
            {
                ShowingOverview = false;
                Status = ActiveCard.Title + ". " + ActiveCard.Text;
                return;
            }
            if (tab == 1 && Route(id)) return;
            if (id.StartsWith("tab-", StringComparison.Ordinal) && int.TryParse(id.Substring(4), out int t) && t >= 0 && t < Titles.Length)
            {
                ShowingOverview = false;
                tab = t; plan = room = memory = -1; catalogue = false; follow = true;
                if (tab == 4) card = Tower.RecommendedCard;
                if (tab == 5) { Status = PlanSummary; return; }
                Status = Titles[tab] + ". " + (tab == 4 ? ActiveCard.Title + ". " + ActiveCard.Text : Tower.Hint);
                return;
            }
            if (tab == 5)
            {
                if (id.StartsWith("plan-", StringComparison.Ordinal) && int.TryParse(id.Substring(5), out int pick)
                    && pick >= 0 && pick < Tower.PlanCount)
                {
                    plan = pick;
                    Status = PlanSummary;
                    return;
                }
                if (id == "plans-back") { plan = -1; Status = PlanSummary; return; }
                if (plan >= 0 && id == "unlock-" + plan)
                {
                    string problem = Tower.Research((PlanKind)plan);
                    if (problem == "") NeedsSave = true;
                    Say(problem == "" ? Tower.Journal[0] : problem);
                    return;
                }
                if (id == "to-catalogue") { Invoke("tab-0"); catalogue = true; return; }
            }
            if (id.StartsWith("room-", StringComparison.Ordinal) && int.TryParse(id.Substring(5), out int k)
                && k >= 2 && k / 2 <= Math.Min(Tower.FloorLimit, Tower.Top + 1))
            {
                tab = 0; follow = true;
                var kind = Tower.KindAt(k / 2, k % 2);
                room = kind == RoomKind.Empty ? -1 : k;
                if (room < 0) slot = k;
                Status = Plan(k) + ". " + Tower.Label(kind);
                return;
            }
            if (id == "next" || id == "prev")
            {
                int d = id == "next" ? 1 : -1;
                follow = true;
                if (tab == 2 && Tower.People.Count > 0)
                {
                    memory = -1;
                    person = (person + d + Tower.People.Count) % Tower.People.Count;
                    Status = Tower.People[person].Name + ". " + Tower.People[person].Story;
                }
                else if (tab == 4)
                {
                    ShowingOverview = false;
                    card = (card + d + Tower.CardCount) % Tower.CardCount;
                    var page = ActiveCard;
                    Status = page.Title + ". " + page.Text;
                }
                else if (tab == 0 && slot >= 2)
                {
                    room = -1; slot = Next(slot, d); Status = Plan(slot);
                }
                return;
            }
            string error, result;
            if (id.StartsWith("decide-", StringComparison.Ordinal))
            {
                if (tab != 4 || RequiresReply || id != "decide-" + ActiveCard.Action) return;
                error = Tower.Decide(id.Substring(7));
                if (error == "") NeedsSave = true;
                Say(error == "" ? Tower.Journal[0] : error);
                return;
            }
            switch (id)
            {
                case "memory":
                    if (ActivePerson < 0) return;
                    var neighbour = Tower.People[person];
                    memory = memory + 1 < neighbour.Memories.Count ? memory + 1 : -1;
                    Status = neighbour.Name + ". " + (memory < 0 ? neighbour.Story : MemoryText);
                    return;
                case "catalogue":
                    if (tab == 0 && room < 2)
                    {
                        catalogue = !catalogue;
                        Status = catalogue ? "New rooms. Unlock designs in Plans." : "Standard rooms.";
                    }
                    return;
                case "build-menu": Invoke("tab-0"); return;
                case "tab-plans": Invoke("tab-5"); return;
                case "tab-cash": Invoke("tab-3"); return;
                case "tab-lifts": Invoke("tab-1"); return;
                case "pause": paused = !wasPaused; Status = paused ? "Paused" : "Game resumed"; return;
                case "speed": speed = (speed + 1) % Rates.Length; paused = false; Status = "Speed " + Rates[speed]; return;
                case "up": Scroll(level * scale * 1.5f); return;
                case "down": Scroll(-level * scale * 1.5f); return;
                case "back": room = -1; follow = true; Status = Tower.Hint; return;
                case "reset": restart = true; Status = IsDemo ? "Restart your visit?" : "Replace your saved tower?"; return;
                case "cancel": restart = false; Status = "You kept your tower."; return;
                case "confirm":
                    if (!restart) return;
                    Tower = new Tower(); restart = paused = false; speed = tab = person = 0;
                    plan = room = memory = -1; catalogue = false; slot = 2; remainder = scroll = 0; follow = true;
                    NeedsSave = true; Status = Tower.Hint; return;
                case "upgrade": error = Tower.UpgradeLift(); result = Tower.Capacity == 6 ? "The lifts are faster and now hold six people." : "The lifts are faster and now hold eight people."; break;
                case "lift": error = Tower.AddLift(); result = "A second lift is running."; break;
                case "express": error = Tower.SetExpress(!Tower.Express); result = Tower.Express ? "Lift B runs express to the upper floors." : "Both lifts stop on every floor."; break;
                case "remove":
                    if (room < 2) return;
                    retiring = true;
                    Status = "Remove " + Tower.Label(Tower.KindAt(room / 2,room % 2)) +
                        " on " + Plan(room) + "? " + ClosureWarning();
                    return;
                case "confirm-remove":
                    if (!retiring || room < 2) return;
                    retiring = false;
                    error = Tower.Remove(room / 2, room % 2);
                    result = "Room cleared. Half the build cost refunded.";
                    if (error == "") { slot = room; room = -1; }
                    break;
                case "convert":
                    if (room < 2) return;
                    error = Tower.Convert(room / 2, room % 2); result = "The office is now a home.";
                    break;
                case "lobby":
                    error = Tower.Build(RoomKind.Lobby, 0); result = "Lobby ready. Choose your first room.";
                    break;
                default:
                    if (slot < 2 || !id.StartsWith("build-", StringComparison.Ordinal) ||
                        !int.TryParse(id.Substring(6), out int i) || i < 2 || i > (int)RoomKind.Library) return;
                    var kind = (RoomKind)i;
                    error = Tower.Build(kind, slot / 2, slot % 2);
                    result = Tower.Label(kind) + "   ·   " + Plan(slot);
                    if (error == "") slot = Next(slot, 1);
                    break;
            }
            if (error != "") { Say(error); return; }
            if (person >= Tower.People.Count) person = 0;
            follow = NeedsSave = true;
            Say(result);
        }

        void Target(string id, string label, float x, float y, float w, float h, bool selected = false)
            => targets.Add(new Hit { X = x * scale, Y = y * scale, W = w * scale, H = h * scale,
                Id = id, Label = label, Selected = selected });

        public void Draw(ISurface target, float width, float height)
        {
            targets.Clear(); peopleAt.Clear();
            if (width <= 0 || height <= 0) return;
            surface = target;
            split = width > height * 1.25f || width >= 820;
            scale = Math.Min(1, Math.Min(width / (split ? 630 : 344), height / (split ? 340 : 536)));
            W = width / scale; H = height / scale;
            panelW = split ? Clamp(W * .33f, 340, 396) : W;
            panelX = W - panelW;
            head = H < 425 ? 98 : 108;
            body = split ? Clamp(H - head, 242, 310) : Clamp(H * .32f, 246, 289);
            if (ShowAccess && (tab == 2 || tab == 4 || (tab == 1 && Tower.Top >= 0)))
                body = split ? H - head : Clamp(H * .62f, 308, H - head - 122);
            panelY = split ? head : H - body;
            stageW = split ? panelX : W;
            stageTop = split ? 0 : head;
            stageH = split ? H : panelY - head;
            unit = Math.Min(Math.Min((stageW - 44) / 440, stageH / 202), 1.45f);
            float plaza = Math.Min(70, stageH * .15f);
            if (FitTower && Tower.Top >= 0)
            {
                // Both the solar roof and the construction guide must fit.
                // Keep the entire skyline stable when the player opens a panel.
                plaza = Math.Max(54, plaza);
                float above = Tower.Top < Tower.FloorLimit ? 77 : 40;
                unit = Math.Min(unit, Math.Min((stageH - plaza - 9) / ((Tower.Top + 1) * 77 + above),
                    (stageW - 104) / 440));
            }
            left = (stageW - unit * 440) * .5f;
            level = 77 * unit;
            int highest = slot >= 2 ? Math.Max(Tower.Top, slot / 2) : Tower.Top;
            maxScroll = Math.Max(0, (highest + 1.5f) * level + plaza + 29 - stageH);
            if (FitTower) scroll = maxScroll = 0;
            else if (follow)
            {
                if (tab == 0 && slot < 2 && room < 2) scroll = maxScroll;
                else if (tab == 0)
                    scroll = room >= 2 ? (room / 2 + 1.42f) * level + plaza + 24 - stageH : (slot / 2 + 1.42f) * level + plaza + 24 - stageH;
                else if (tab == 4 && card == Tower.PostCard) scroll = maxScroll;
                else if (tab == 2 && person < Tower.People.Count && Tower.People[person].Visible)
                    scroll = (Tower.People[person].Y + .5f) * level + plaza - stageH / 2;
            }
            scroll = Clamp(scroll, 0, maxScroll);
            ground = stageTop + stageH - plaza + scroll;
            DrawScene();
            Navigation();
            if (toastTime > 0) Toast();
            Dashboard();
        }
    }
}
