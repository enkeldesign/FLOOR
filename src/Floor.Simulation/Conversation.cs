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
                if (friend != null) reason = $"Vänner sedan dag {speaker.MetDay}.";
                return friend;
            }
            if (speaker.Visitor) return null;
            var votes = new int[(int)RoomKind.Garden];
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
                reason = votes[(int)pick.Role] > 0 ? "Jag fick idén av ett annat kompispar här i huset."
                    : pick.Floor == speaker.Floor ? "Vi håller till på samma plan."
                    : $"Vi håller till på plan {speaker.Floor} och {pick.Floor}.";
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
            return new Conversation(p, topic, line, detail, other, reason);
        }

        private (string, string, string) Voice(Person p, Room room)
        {
            string Variant(string a, string b) => (Day + p.Id) % 2 == 0 ? a : b;
            if (p.State == Activity.Waiting && p.Wait >= 7)
                return ("queue", Variant("Jag har hunnit lära mig mönstret i mattan. Ska vi ta varannan ruta på vägen ut?",
                    "Vet du vad som är värre än att vänta? När det plingar och ingen får plats."),
                    $"Har väntat {p.Wait} minuter på hissen.");
            if (EveningDay == Day && Minute >= 1140)
            {
                if (IsLit && !p.Visitor)
                    return ("lanterns", Variant("Titta tvärs över vattnet. Där nere har vi ett helt hus till, fast upp och ner.",
                        "Jag tänkte släcka tidigt. Nu vill jag vänta tills den sista lyktan slocknar."), "Det är lyktkväll på Solkajen.");
                if (Evening == Gathering.Postcards && p.memories.Exists(s => s.StartsWith($"Dag {Day} · Fick ett vykort", StringComparison.Ordinal)))
                    return ("postcard", "Jag satt länge och tittade på handstilen. Det är märkligt att känna någons röst men aldrig ha sett hur de skriver.",
                        "Fick ett vykort i kväll.");
            }
            if (p.Resident && room.Noise >= 12)
                return ("noise", Variant("Jag hör när de drar ut en stol. Det är när jag väntar på att de ska skjuta in den igen som jag inte kan somna.",
                    "Ibland sänker jag ljudet här hemma för att höra vad som låter. Det brukar vara grannarna."),
                    $"Ljudet från grannarna stör på plan {p.Floor}.");
            if (p.Resident && room.Lined)
                return ("quiet", Variant("Nu hör jag väggklockan igen. Jag trodde faktiskt att den hade stannat.",
                    "Jag har börjat öppna fönstret på kvällen. Då får jag välja själv vad jag vill höra."),
                    "Bostaden har fått ljudisolering.");
            if (p.State == Activity.Resting)
                return ("garden", "Om jag sitter riktigt stilla här bland bladen glömmer jag nästan vilken våning jag är på.", "Vilar i vinterträdgården.");
            if (p.State == Activity.Stairs)
                return ("stairs", "Jag räknar stegen. Alltid lika många, men de känns färre på väg ner.", "Tar trappan just nu.");
            if (p.Visitor)
                return ("visit", p.Role == RoomKind.Cafe ? "Jag hoppas fönsterbordet är ledigt. Man får så bra sällskap av älven."
                    : "Jag letar efter en present som får någon att skratta redan innan papperet är av.", $"Brukar besöka {(p.Role == RoomKind.Cafe ? "kaféet" : "butiken")} på plan {p.Floor}.");
            if (p.Role == RoomKind.Office)
                return ("office", Flex ? "Jag tycker om att vi kan börja lite olika. Någon hinner sakna en innan man ens är sen."
                    : Variant("Tänk om vi kunde börja lite olika tider. Då skulle jag kanske hinna säga hej på riktigt.",
                              "Det känns som om alla tänker samma sak på morgonen. Hinner jag före de andra till hissen?"),
                    Flex ? "Kontoret har infört flex." : "Kontoret har gemensamma arbetstider.");
            if (p.Role == RoomKind.Cafe)
                return ("cafe", Variant("Jag vill lära mig allas beställningar. Tänk att få höra någon säga det vanliga för första gången.",
                    "Jag brukar fundera på vem som behöver en kopp kaffe och vem som bara behöver sitta en stund."),
                    $"Arbetar i kaféet på plan {p.Floor}.");
            if (p.Role == RoomKind.Shop)
                return ("shop", Variant("Den bästa sortens kund? Den som ska köpa en present och börjar berätta om sin vän.",
                    "Jag skulle vilja ha en liten stol vid disken för folk som bara vill prata en stund."), $"Arbetar i butiken på plan {p.Floor}.");
            if (p.Id % 3 == 0)
                return ("home", "Jag jobbar hemma. Ibland går jag ut och in genom dörren bara för att arbetsdagen ska ta slut.", "Arbetar hemifrån.");
            return ("commute", Variant("Jag undrar hur det ser ut i våra fönster från andra sidan älven. Jag ska försöka hitta mitt.",
                "Jag tycker bäst om ögonblicket när jag får syn på huset på väg hem. Då släpper jag jobbet."), "Pendlar till andra sidan älven.");
        }

        public string Introduce(int speakerId, int otherId, int day)
        {
            var talk = Talk(speakerId);
            if (day != Day || talk == null || !talk.CanIntroduce || talk.Other?.Id != otherId)
                return "Förslaget gäller inte längre.";
            var a = talk.Speaker;
            var b = talk.Other!;
            a.FriendId = b.Id;
            b.FriendId = a.Id;
            a.MetDay = b.MetDay = Day;
            a.Remember(Day, $"Blev presenterad för {b.Name} av husvärden.");
            b.Remember(Day, $"Lärde känna {a.Name} tack vare husvärden.");
            Note($"{a.Name} och {b.Name} blev vänner.");
            return "";
        }
    }
}
