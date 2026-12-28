using System;

namespace Floor.Simulation
{
    public enum CaseKind { None, Pads, Rush, Baking, Shelf }

    public sealed partial class Tower
    {
        public const int CaseCard = 5;
        public CaseKind Case { get; private set; }
        private int caseDay, speaker, evidence, nextCaseDay;
        private CaseKind lastCase;
        private int lastSpeaker, answerDay, sales;
        private bool backed;
        public bool Pending => Case != CaseKind.None;
        public Person? Author => Pending ? people.Find(p => p.Id == speaker) : null;
        public string CaseKey => Pending ? $"case-{caseDay}-{(int)Case}-{speaker}" : "";
        public string CaseScene => Pending ? $"{Topic(Case)}:{(int)Response}:{speaker % 3}" : "";
        private int Response => lastCase != Case ? 0 : backed ? 1 : 2;
        private static string Topic(CaseKind kind) => kind switch
        {
            CaseKind.Pads => "pads", CaseKind.Rush => "rush", CaseKind.Baking => "bake", _ => "shelf"
        };
        private static int Cost(CaseKind kind) => kind switch
        {
            CaseKind.Pads => 180, CaseKind.Rush => 240, CaseKind.Baking => 120, _ => 160
        };
        private static string Title(CaseKind kind) => kind switch
        {
            CaseKind.Pads => "The upstairs chairs", CaseKind.Rush => "The morning crush",
            CaseKind.Baking => "A second batch", _ => "The lending shelf"
        };
        public string Alert => Pending ? "Tower · " + Title(Case) + ". A neighbour needs your decision." : "";
        public bool TrialShifts => Active(CaseKind.Rush) && Day > answerDay;
        private bool Active(CaseKind kind) => backed && lastCase == kind && Day <= answerDay + 2;
        private bool HasPads(int id) => Active(CaseKind.Pads) && people.Exists(p => p.Id == lastSpeaker && p.Origin == id);
        private bool ExtraBatch(Person p) => Active(CaseKind.Baking) && Day > answerDay &&
            people.Exists(other => other.Id == lastSpeaker && other.Origin == p.Origin);

        // Only a simulation tick can raise a case. Looking at the card, asking for
        // a second opinion and reloading do not reroll the speaker or the price.
        private void Observe()
        {
            if (Pending || Day < nextCaseDay || Minute < 600 || Minute > 1140 || Minute % 60 != 0) return;
            int noisy = UnlinedHome();
            var resident = noisy < 0 ? null : people.Find(p => p.Origin == noisy);
            var worker = !Flex && MaxWait >= 8 ? people.Find(p => p.Role == RoomKind.Office) : null;
            var baker = people.Find(p => p.Role == RoomKind.Cafe && !p.Visitor && rooms[p.Origin].Visits >= 2);
            var host = people.Find(p => !p.Visitor && p.FriendId > 0) ?? people.Find(p => !p.Visitor);
            if (host == null) return;
            // Rotate the request when several needs compete. A quiet house can
            // still propose a project, but needn't ask for a shelf every day.
            if (resident != null && lastCase != CaseKind.Pads) Offer(CaseKind.Pads, resident, noisy);
            else if (worker != null && lastCase != CaseKind.Rush) Offer(CaseKind.Rush, worker, MaxWait);
            else if (baker != null && lastCase != CaseKind.Baking) Offer(CaseKind.Baking, baker, rooms[baker.Origin].Visits);
            else if (lastCase != CaseKind.Shelf || Day >= caseDay + 6) Offer(CaseKind.Shelf, host, 0);
        }

        private void Offer(CaseKind kind, Person person, int facts)
        {
            Case = kind;
            caseDay = Day;
            speaker = person.Id;
            evidence = facts;
            Note(person.Name + " wrote to the tower. " + Title(kind) + ".");
        }

        private bool StillRelevant(Person? person)
        {
            if (person == null || person.Visitor || Day > caseDay + 1) return false;
            return Case switch
            {
                CaseKind.Pads => person.Resident && person.Origin == evidence &&
                    rooms[evidence].Noise >= 12 && !rooms[evidence].Lined,
                CaseKind.Rush => person.Role == RoomKind.Office && !Flex && evidence >= 8,
                CaseKind.Baking => person.Role == RoomKind.Cafe && evidence >= 2,
                CaseKind.Shelf => evidence == 0,
                _ => false
            };
        }

        private void Revisit()
        {
            if (!Pending || StillRelevant(Author)) return;
            Note(Title(Case) + (Day > caseDay + 1 ? " closed without a vote." : " withdrawn as things changed."));
            ClearCase();
        }

        private void ClearCase()
        {
            Case = CaseKind.None;
            speaker = evidence = 0;
            nextCaseDay = Day + 1;
        }

        private string Situation(Person p) => Case switch
        {
            CaseKind.Pads => $"“We hear every chair on floor {p.Floor}. Could we try felt pads before we line the walls?”",
            CaseKind.Rush => $"“Our longest wait hit {evidence} min. Could we try spreading office hours for two days?”",
            CaseKind.Baking => $"“We’ve had {evidence} café sales. Shall I bake a second batch for the evening crowd?”",
            _ => p.FriendId == 0 ? "“Could we build a book swap in the lobby? I know the books better than my neighbours.”" :
                $"“{NameFor(p.FriendId)} and I could start a lending shelf in the lobby. Will you help?”"
        };

        private HouseCard CurrentCase()
        {
            Person? p = Author;
            if (p == null) return new HouseCard("The Director", answerDay == 0 ?
                "From 10:00, look out for letters from the people who live or work here. Each one stays open until the end of the next day." :
                $"Day {answerDay} · {Outcome()}");
            return new HouseCard(Title(Case), p.Name + " · " + Situation(p),
                CaseKey + "-a", $"Back it · {Cost(Case)} kr", CaseKey + "-b", "Pass");
        }

        public string CaseTerms(bool pass)
        {
            if (pass) return "Spend nothing. The proposal closes and the writer will remember your answer.";
            switch (Case)
            {
                case CaseKind.Pads: return "Reduce noise by 12 in this home until the end of day " + (Day + 2) + ". Permanent lining is still available if needed.";
                case CaseKind.Rush: return "Stagger office hours for the next two days. Compare the longest wait in Tower. Your regular flexitime policy stays unchanged.";
                case CaseKind.Baking: return "Invite five regulars back to this café each of the next two evenings. Only customers who reach a staffed counter pay.";
                default: return "Gain one idea for Plans. Every resident and employee gets 4 happiness points for sharing books.";
            }
        }

        private string Outcome()
        {
            if (!backed) return Title(lastCase) + " · The proposal was turned down.";
            return lastCase switch
            {
                CaseKind.Pads => "Felt pads fitted until the end of day " + (answerDay + 2) + ".",
                CaseKind.Rush => "Trial shifts on days " + (answerDay + 1) + " and " + (answerDay + 2) + ".",
                CaseKind.Baking => $"Second batch · {sales} extra sales by day {Math.Min(Day,answerDay+2)}.",
                _ => "The new shelf brought the neighbours together."
            };
        }

        private string Resolve(string action)
        {
            Person? author = Author;
            if (author == null || !StillRelevant(author) || (action != CaseKey + "-a" && action != CaseKey + "-b"))
                return "This proposal has expired.";
            bool accept = action == CaseKey + "-a";
            if (accept)
            {
                string error = CheckFunds(Cost(Case));
                if (error != "") return error;
                Cash -= Cost(Case);
            }
            lastCase = Case;
            answerDay = Day;
            lastSpeaker = speaker;
            backed = accept;
            sales = 0;
            if (backed && Case == CaseKind.Shelf)
            {
                Ideas = Math.Min(9, Ideas + 1);
                foreach (var p in people)
                    if (!p.Visitor) p.Happiness = Math.Min(100, p.Happiness + 4);
            }
            author.Remember(Day, (backed ? "The tower backed my idea. " : "We decided to leave it this time. ") + Title(Case) + ".");
            ClearCase();
            nextCaseDay = Day + 3;
            RefreshRents();
            Note(Outcome());
            return "";
        }

        private string FollowUp => Day == answerDay && answerDay > 0 ? Outcome() :
            TrialShifts ? $"Trial shifts · longest wait {LastPeak} min." :
            Active(CaseKind.Baking) && Day > answerDay ? Outcome() :
            Active(CaseKind.Pads) && Day == answerDay + 2 ? "The borrowed felt pads go back tonight." : "";

        private string Reflection(Person person)
        {
            if (person.Id != lastSpeaker || Day > answerDay + 2) return "";
            if (!backed) return "I’m glad you heard me out. I’ll put my idea away for a bit.";
            return lastCase switch
            {
                CaseKind.Pads => "I’d forgotten what the river sounds like through an open window.",
                CaseKind.Baking => sales > 0 ? $"We sold {sales} more buns. I kept the floury paper bags to count them." : "I’ll put another tray in. Let’s see who comes back.",
                CaseKind.Rush => TrialShifts ? "It’s odd leaving at a different time. I keep thinking I’ve missed something." : "I’ve set my alarm for the trial. Twice, just in case.",
                _ => "The first book I put on the shelf has gone. I wish I knew who took it home."
            };
        }
    }
}
