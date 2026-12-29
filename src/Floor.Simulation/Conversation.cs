using System;

namespace Floor.Simulation
{
    // One moment in the tower. Names, decisions and memory text stay in the simulation.
    public sealed class Conversation
    {
        public readonly Person Speaker;
        public readonly Person? Other;
        public readonly string Topic, Line, Detail, Reason;
        public bool CanIntroduce => Other != null && Speaker.FriendId == 0;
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
        private Person? Suggest(Person speaker, out string reason)
        {
            reason = "";
            if (speaker.FriendId != 0)
            {
                var friend = people.Find(p => p.Id == speaker.FriendId && p.FriendId == speaker.Id);
                if (friend != null) reason = $"Friends since day {speaker.MetDay}.";
                return friend;
            }
            if (speaker.Visitor) return null;
            var votes = new int[(int)RoomKind.Library + 1];
            foreach (var other in people)
            {
                if (other.Visitor || other.FriendId == 0 || other.Role != speaker.Role) continue;
                var match = people.Find(p => p.Id == other.FriendId && p.FriendId == other.Id);
                if (match == null || match.Visitor || (match.Role == other.Role && match.Id < other.Id)) continue;
                votes[(int)match.Role]++;
            }
            int best = int.MinValue;
            Person? pick = null;
            foreach (var candidate in people)
            {
                if (candidate.Visitor || candidate.Origin == speaker.Origin || candidate.FriendId != 0) continue;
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
            var room = rooms[p.Origin];
            var (topic, line, detail) = Voice(p, room);
            string followUp = Reflection(p);
            if (followUp != "") line = followUp;
            else if (p.FriendId != 0 && p.MetDay == Day && topic != "noise" && topic != "quiet" && topic != "queue")
                line = $"I met {NameFor(p.FriendId)} today. It feels different coming in when someone knows your name.";
            return new Conversation(p, topic, line, detail, other, reason);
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
                        "I was going to bed early. Now I want to see the last lantern go out."), "It’s lantern night at Solkajen.");
                if (Evening == Gathering.Postcards && p.memories.Exists(s => s.StartsWith($"Day {Day} · Got a postcard", StringComparison.Ordinal)))
                    return ("postcard", "I kept looking at the handwriting. Funny how you can know a voice so well and never have seen the writing.",
                        "Got a postcard this evening.");
            }
            if (p.Resident && room.Noise >= 12)
                return ("noise", Variant("I hear them pull out a chair. It’s waiting for them to push it back in that keeps me awake.",
                    "Sometimes I turn the volume down to hear what that noise is. Usually it’s the neighbours."),
                    $"Noise from the neighbours is a problem on floor {p.Floor}.");
            if (p.Resident && room.Lined)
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
            if (p.Visitor)
                return ("visit", p.Role == RoomKind.Cafe ? "I hope the window seat is free. The river’s good company."
                    : "I’m looking for a present that’ll make someone laugh before they’ve even unwrapped it.", $"Often visits the {(p.Role == RoomKind.Cafe ? "café" : "shop")} on floor {p.Floor}.");
            if (p.Role == RoomKind.Office)
                return (TrialShifts ? "shifts" : p.FlexToday ? "flex" : "office", TrialShifts || p.FlexToday ? "I like starting at different times. Someone gets a chance to miss you before you’re even late."
                    : Variant("If we started at different times, I might get a chance to say a proper hello.",
                              "I bet we all wake up thinking the same thing. Can I beat the others to the lift?"),
                    TrialShifts ? "The office is trying staggered shifts." :
                        p.FlexToday ? "The office has flexible hours." : "Everyone in the office works the same hours.");
            if (p.Role == RoomKind.Cafe)
                return ("cafe", Variant("I want to learn everyone’s orders. Imagine the first time someone asks for the usual.",
                    "I wonder who needs a coffee and who just needs somewhere to sit for a bit."),
                    $"Works at the café on floor {p.Floor}.");
            if (p.Role == RoomKind.Shop)
                return ("shop", Variant("My favourite customer? Someone who comes in for a present and ends up telling me all about their friend.",
                    "I’d love a little chair by the till for people who just want a chat."), $"Works at the shop on floor {p.Floor}.");
            if (p.Id % 3 == 0)
                return ("home", "I work from home. Sometimes I go out and come back in just to mark the end of the working day.", "Works from home.");
            return ("commute", Variant("I wonder what our windows look like from across the river. I’ll try to spot mine.",
                "My favourite bit of the journey home is when the tower comes into view. That’s when work ends."), "Commutes across the river.");
        }

        public string Introduce(int speakerId, int otherId, int day)
        {
            var talk = Talk(speakerId);
            if (day != Day || talk == null || !talk.CanIntroduce || talk.Other?.Id != otherId)
                return "This suggestion has expired.";
            var a = talk.Speaker;
            var b = talk.Other!;
            a.FriendId = b.Id;
            b.FriendId = a.Id;
            a.MetDay = b.MetDay = Day;
            a.Remember(Day, $"The caretaker introduced me to {b.Name}.");
            b.Remember(Day, $"Got to know {a.Name} thanks to the caretaker.");
            Note($"{a.Name} and {b.Name} became friends.");
            return "";
        }
    }
}
