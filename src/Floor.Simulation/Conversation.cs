using System;

namespace Floor.Simulation
{
    // One moment in the tower. Names, decisions and memory text stay in the simulation.
    public sealed class Conversation
    {
        public readonly Person Speaker;
        public readonly Person? Other;
        public readonly string Topic, Line, Detail, Reason;
        public bool CanIntroduce => Other != null && Speaker.LinkTo(Other.Id) == null;
        public Conversation(Person speaker, string topic, string line, string detail, Person? other, string reason)
        {
            Speaker = speaker;
            Topic = topic;
            Line = line;
            Detail = detail;
            Other = other;
            Reason = reason;
        }
    }

    public sealed partial class Tower
    {
        // Learn from the friendships in this tower, including spontaneous encounters.
        // Each existing pair casts one vote in each direction. No separate save or
        // player profile. Departures immediately remove the corresponding evidence.
        private Person? Suggest(Person speaker, out string reason, bool additional = false)
        {
            reason = "";
            if (!additional && speaker.FriendId != 0)
            {
                var friend = people.Find(p => p.Id == speaker.FriendId && p.LinkTo(speaker.Id)?.Friendly == true);
                if (friend != null) reason = $"Friends since day {speaker.MetDay}.";
                return friend;
            }
            if (speaker.Visitor || speaker.ActiveLinks >= LinkLimit || speaker.MetDay == Day) return null;
            var votes = new int[(int)RoomKind.Library + 1];
            foreach (var other in people)
            {
                if (other.Visitor || other.Role != speaker.Role) continue;
                foreach (var link in other.Links)
                {
                    if (!link.Friendly) continue;
                    var match = people.Find(p => p.Id == link.Other(other.Id));
                    if (match == null || match.Visitor || (match.Role == other.Role && match.Id < other.Id)) continue;
                    votes[(int)match.Role]++;
                }
            }
            int best = int.MinValue;
            Person? pick = null;
            foreach (var candidate in people)
            {
                if (candidate.Visitor || candidate.Origin == speaker.Origin || candidate.ActiveLinks >= LinkLimit ||
                    candidate.MetDay == Day || speaker.LinkTo(candidate.Id) != null) continue;
                int distance = Math.Abs(speaker.Floor - candidate.Floor);
                int score = 3 * Math.Min(3, votes[(int)candidate.Role]) - distance;
                if (candidate.Role != speaker.Role) score++;
                if (candidate.Visible && speaker.Visible && candidate.Y == speaker.Y) score += 2;
                if (score <= best) continue;
                best = score;
                pick = candidate;
            }
            if (pick != null)
            {
                reason = votes[(int)pick.Role] > 0 ? "Two friends here in the tower gave me the idea."
                    : pick.Floor == speaker.Floor ? "We’re on the same floor."
                    : $"I’m on floor {speaker.Floor} and they’re on floor {pick.Floor}.";
            }
            return pick;
        }

        public Conversation? Talk(int id)
        {
            var p = people.Find(a => a.Id == id);
            if (p == null) return null;
            var other = Suggest(p, out string reason);
            var concern = ConcernFor(p);
            if (concern != null)
                return new Conversation(p, "trouble", concern.Line, concern.Evidence, other, reason);
            var room = rooms[p.Origin];
            var (topic, line, detail) = Voice(p, room);
            string followUp = Reflection(p);
            if (followUp != "") line = followUp;
            else if (topic != "noise" && topic != "quiet" && topic != "queue" && !p.Seeking)
            {
                var change = p.links.Find(a => a.Ended == 0 && a.LastDay == Day &&
                    (a.Last == Encounter.Argument || a.Last == Encounter.Reconciliation || a.Last == Encounter.Together));
                if (change != null)
                {
                    string name = NameFor(change.Other(p.Id)).Split(' ')[0];
                    line = change.Last switch
                    {
                        Encounter.Argument => $"I said I was here first. {name} said that was yesterday. The lift came and neither of us got in.",
                        Encounter.Reconciliation => $"I apologised to {name} for making such a fuss about the lift. We laughed about it in the end.",
                        _ => $"{name} and I said we’d tell everyone together. You’re the first to know. We’re a couple."
                    };
                }
                else if (p.FriendId != 0 && p.MetDay == Day)
                    line = $"I met {NameFor(p.FriendId)} today. It feels different coming in when someone knows your name.";
            }
            return new Conversation(p, topic, line, detail, other, reason);
        }

        // Use the loudest actual neighbour along a shared wall, floor or
        // ceiling. A person working elsewhere still hears this from home.
        private string ThroughTheWall(Person p)
        {
            int home = p.HomeId, source = home ^ 1;
            if (home >= 4 && Noise(rooms[home - 2].Kind) > Noise(rooms[source].Kind)) source = home - 2;
            if (home + 2 < rooms.Length && Noise(rooms[home + 2].Kind) > Noise(rooms[source].Kind)) source = home + 2;
            var neighbour = rooms[source];
            string sound = neighbour.Kind switch
            {
                RoomKind.Cafe => "the coffee grinder",
                RoomKind.Shop => "the bell on the shop door",
                RoomKind.Office => "the printer",
                RoomKind.Hotel => "suitcases rolling in",
                _ => "every footstep"
            };
            string where = source / 2 == home / 2 ? "next door" : source < home ? "downstairs" : "upstairs";
            return ((p.Id + Day - 2) % 6) switch
            {
                0 => $"I wake up to {sound} at {neighbour.PlaceName}. I’d quite like my alarm clock to get a turn.",
                1 => $"I’ve moved my bed as far from {neighbour.PlaceName} as it’ll go. Now I can’t open the wardrobe.",
                2 => $"You can hear {sound} {where} from my pillow. Come round tonight. Bring earplugs.",
                3 => $"I put the radio on to drown out {sound} {where}. Now I’m worried about the flat next door.",
                4 => $"I know when it goes quiet at {neighbour.PlaceName}. That’s when I ring my mum. She likes to hear both halves of a sentence.",
                _ => $"I recorded {sound} {where} so you’d believe me. It’s louder in bed, I promise."
            };
        }

        private (string, string, string) Voice(Person p, Room room)
        {
            string Variant(string a, string b) => (Day + p.Id) % 2 == 0 ? a : b;
            if (p.State == Activity.Waiting && p.Wait >= 7)
                return ("queue", Variant("I know the carpet pattern by heart now. Shall we hop every other square on the way out?",
                    "You know what’s worse than waiting? Hearing the bell and finding there’s no room."),
                    $"Waiting {p.Wait} minutes for the lift.");
            if (EveningDay == Day && Minute >= 1140)
            {
                if (IsLit && !p.Visitor)
                    return ("lanterns", Variant("Look down at the water. There’s a whole other tower down there, upside down.",
                        "I was going to bed early. Now I want to see the last lantern go out."), $"It’s lantern night at {Name}.");
                if (Evening == Gathering.Postcards && p.memories.Exists(s => s.StartsWith($"Day {Day} · Got a postcard", StringComparison.Ordinal)))
                    return ("postcard", "I kept looking at the handwriting. Funny how you can know a voice so well and never have seen the writing.",
                        "Got a postcard this evening.");
            }
            if (p.Resident && rooms[p.HomeId].Noise >= 12)
                return ("noise", ThroughTheWall(p),
                    $"Noise from the neighbours is a problem on floor {p.HomeId / 2}.");
            if (p.Resident && rooms[p.HomeId].Lined)
                return ("quiet", Variant("I can hear the clock on the wall again. I honestly thought it had stopped.",
                    "I’ve started opening the window in the evening. Now I get to choose what I hear."),
                    "The flat has been soundproofed.");
            if (p.Role == RoomKind.Hotel)
            {
                if (!p.Visitor)
                    return ("linen", room.Ready ? "The corners of those sheets could cut paper. I’m rather proud of them." :
                        "It’s a race up here between the last suitcase going out and the first one coming in.", $"Housekeeping on floor {p.Floor}.");
                return ("stay", p.State == Activity.Sleeping ? "I left the curtains open a crack. I want to wake up with the river." :
                    "I always unpack, even for one night. Otherwise the room never feels like mine.", $"Hotel guest on floor {p.Floor}.");
            }
            if (p.State == Activity.Resting && rooms[p.Target].Kind == RoomKind.Library)
                return ("read", "I meant to read one page. There’s a bookmark in here from someone who stopped at the very same line.", "Taking a break in the library.");
            if (p.State == Activity.Resting)
                return ("garden", "If I sit very still among the leaves, I almost forget which floor I’m on.", "Taking a break in the winter garden.");
            if (p.State == Activity.Stairs)
                return ("stairs", "I count the steps. Always the same number, but there seem to be fewer on the way down.", "Taking the stairs.");
            var colleague = people.Find(a => a.Id != p.Id && a.Origin == p.Origin && !a.Visitor);
            string who = colleague?.Name.Split(' ')[0] ?? "someone";
            int turn = (p.Id + Day - 2) % 5;
            if (p.Visitor)
            {
                bool cafe = p.Role == RoomKind.Cafe;
                string place = cafe ? "café" : "shop";
                string line = turn switch
                {
                    0 => $"I press the button for floor {p.Floor} without thinking. Even when I’m meant to be going home.",
                    1 => cafe ? $"{who} starts pouring as soon as the lift goes ping. One day it’ll be somebody else." :
                        $"{who} knows what I’m after before I’ve even got my coat off. I must be easy to read.",
                    2 => cafe ? "I said I’d only stay for a cup. Then out came a fresh tray of buns." :
                        "I’ve got a very short shopping list. I’ve written it on the back of a very long receipt.",
                    3 => $"I told them I was popping into the {place} on floor {p.Floor}. That was the plan, anyway.",
                    _ => cafe ? "I’ve got a favourite table here. If it’s taken I pretend I’m waiting for somebody." :
                        "I come here for birthday presents. Somehow I always end up with a little something for myself."
                };
                return ("visit", line, $"Often visits the {place} on floor {p.Floor}.");
            }
            if (p.Role == RoomKind.Office)
            {
                string line = turn switch
                {
                    0 => $"I can pick out {who}’s footsteps from the far end of our office on floor {p.Floor}.",
                    1 => $"I’m meant to be taking minutes. I’ve drawn the view from floor {p.Floor} instead.",
                    2 => $"I told {who} I’d walk up to the office every morning. I’m hoping they’ve forgotten.",
                    3 => $"You can tell when it’s lunchtime on floor {p.Floor}. Every desk drawer opens at once.",
                    _ => $"There’s a plant on my desk. I thought I was keeping it alive. Turns out it’s {who}."
                };
                return (TrialShifts ? "shifts" : p.FlexToday ? "flex" : "office", line,
                    TrialShifts ? "The office is trying staggered shifts." :
                        p.FlexToday ? "The office has flexible hours." : "Everyone in the office works the same hours.");
            }
            if (p.Role == RoomKind.Cafe)
                return ("cafe", Variant($"My favourite bit of opening the café on floor {p.Floor} is turning all the cups the right way up.",
                    "I know who wants a coffee and who just wants somewhere to sit. I put water out for both."),
                    $"Works at the café on floor {p.Floor}.");
            if (p.Role == RoomKind.Shop)
                return ("shop", room.Visits > 0 ? $"I’ve had {room.Visits} {(room.Visits == 1 ? "sale" : "sales")} today. I’m even better at giving directions." :
                    $"I’d like a chair by the till on floor {p.Floor}. Some of my regulars come in for a good long chat.",
                    $"Works at the shop on floor {p.Floor}.");
            if (p.Seeking)
                return ("home", Variant("I’ve got my best shirt on. I’m going to ask around for work after lunch.",
                    "I’m taking sandwiches with me until I find another job."), "Looking for work.");
            if (p.WorkId == Person.Remote)
                return ("home", Variant($"I work from home on floor {p.Floor}. My walk to work is a lap of the lobby in my slippers.",
                    $"I told {who} to knock at six. If I’m still at my desk they’re to take my chair away."), "Works from home.");
            return ("commute", Variant($"On the way to work I look back at floor {p.Floor} to see if I’ve left the light on.",
                $"I take the long way back from work. From the bridge I can wave to {who}."), "Commutes across the river.");
        }

        public Person? Introduction(int id)
        {
            var p = people.Find(a => a.Id == id);
            return p == null ? null : Suggest(p, out _, true);
        }

        public string Introduce(int speakerId, int otherId, int day)
        {
            var a = people.Find(p => p.Id == speakerId);
            var b = Introduction(speakerId);
            if (day != Day || a == null || b == null || b.Id != otherId)
                return "This suggestion has expired.";
            Connect(a, b, Day, Bond.Friend, Encounter.Introduction);
            // After an overwhelming public event, meeting one person on
            // their own terms restores the points lost to that event once.
            foreach (var neighbour in new[] { a, b })
            {
                if (neighbour.Happiness >= 60 || neighbour.Relief ||
                    (neighbour.Loss != Trouble.Drill && neighbour.Loss != Trouble.Fair)) continue;
                neighbour.Relief = true;
                neighbour.Happiness = Math.Min(100, neighbour.Happiness + neighbour.Points);
            }
            a.Remember(Day, $"The caretaker introduced me to {b.Name}.");
            b.Remember(Day, $"Got to know {a.Name} thanks to the caretaker.");
            Note($"{a.Name} and {b.Name} became friends.");
            return "";
        }
    }
}
