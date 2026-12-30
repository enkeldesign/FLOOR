using System;

namespace Floor.Simulation
{
    internal enum Trouble { None, Lift, Noise, Drill, Fair }

    public sealed partial class Person
    {
        internal Trouble Loss;
        internal int LossDay, LossMinute, Points, From, To, Delay;
        internal bool Relief;
    }

    public sealed class Concern
    {
        public readonly string Kind, Title, Evidence, Line;
        internal Concern(string kind, string title, string evidence, string line)
        {
            Kind = kind; Title = title; Evidence = evidence; Line = line;
        }
    }

    public sealed partial class Tower
    {
        // Remember the actual setback, not the most recent piece of flavour text.
        // Keep a major incident over a smaller one on the same day until relief.
        private void Lose(Person p, Trouble cause, int amount, int from = 0, int to = 0, int delay = 0)
        {
            int points = Math.Min(amount, p.Happiness);
            p.Happiness -= points;
            if (p.LossDay == Day && p.Points > points && !p.Relief && p.Happiness + points < 60) return;
            p.Loss = cause;
            p.Points = points;
            p.LossDay = Day;
            p.LossMinute = Minute;
            p.From = from;
            p.To = to;
            p.Delay = delay;
            p.Relief = false;
        }

        private static string Stop(int floor) => floor == 0 ? "the lobby" : $"floor {floor}";

        public Concern? ConcernFor(Person p)
        {
            bool waiting = p.State == Activity.Waiting && p.Wait > GoodWait;
            if (p.Happiness >= 60 && !waiting) return null;
            if (waiting)
                return new Concern("queue", "Stuck in the queue",
                    $"{p.Wait} min and counting · From {Stop(p.Height / 4)} to {Stop(NextLeg(p))}.",
                    $"I’ve been waiting {p.Wait} minutes here at {Stop(p.Height / 4)}. Is that lift ever coming?");
            string when = $"Day {p.LossDay} at {p.LossMinute / 60:00}:{p.LossMinute % 60:00}";
            string impact = p.Points > 0 ? $" · −{p.Points} happiness" : "";
            int voice = (p.Id + p.LossDay) % 3;
            if (p.Relief && (p.Loss == Trouble.Drill || p.Loss == Trouble.Fair))
                return new Concern("company", "Finding my feet", $"{when}{impact}. " +
                    (p.Loss == Trouble.Drill ? "Fire drill." : "Crowded fair.") + " Meeting a neighbour helped.",
                    "I’m still rattled by the crowd. It helped to get to know one person properly.");
            switch (p.Loss)
            {
                case Trouble.Lift:
                    string trip = $"from {Stop(p.From)} to {Stop(p.To)}";
                    return new Concern(p.Relief ? "ride" : "lift", p.Relief ? "Getting back on time" : "Long lift wait",
                        $"{when}{impact}. Waited {p.Delay} min {trip}." + (p.Relief ? " The last lift came within seven minutes." : ""),
                        p.Relief ? $"That last ride was better. I’m still leaving {p.Delay} minutes early, just in case." :
                        voice == 0 ? $"I could’ve walked into town in the {p.Delay} minutes I stood at {Stop(p.From)}. I just wanted to get to {Stop(p.To)}." :
                        voice == 1 ? $"I had to ring and say I’d be late. I was still at {Stop(p.From)} after {p.Delay} minutes." :
                        $"I waited {p.Delay} minutes to get {trip}. I’m starting to dread that trip.");
                case Trouble.Noise:
                    bool quiet = p.Resident && rooms[p.HomeId].Noise < 12;
                    return new Concern(quiet ? "rest" : "noise", quiet ? "Catching up on sleep" : "Broken sleep",
                        $"{when}{impact}. Noise at home on floor {p.From}." + (quiet ? " It’s quieter now." : ""),
                        quiet ? "It’s gone quiet at last. I could sleep for a week." :
                        voice == 0 ? $"I can tell you exactly when the last chair moved on floor {p.From}. I was awake for every scrape." :
                        "I’ve turned my bed round twice. I can still hear everything through the wall.");
                case Trouble.Drill:
                    return new Concern("drill", "Fire drill", $"{when}{impact}. One drill stopped the whole building.",
                        "When the alarm went off we all piled out at once. I still jump when the lift pings.");
                case Trouble.Fair:
                    return new Concern("fair", "Crowded lobby", $"{when}{impact}. The quay fair filled the entrance.",
                        "The fair was lovely until I tried to get through the lobby. I had to squeeze past three stalls.");
                default:
                    // Older saves have no ledger. Only cite surviving evidence.
                    if (p.Story.StartsWith("Waited ", StringComparison.Ordinal))
                        return new Concern("lift", "Long lift wait", p.Story, "I still allow extra time for the lift. I hate having to do that.");
                    // Visitors neither sleep in flats nor take city penalties.
                    // Even without a log, only long waits can have lowered their mood.
                    if (p.Visitor)
                        return new Concern("lift", "Long lift waits", "Previous journeys left little time for the visit.",
                            "It’s hard to enjoy a visit when you spend so much of it waiting for the lift.");
                    if (p.Resident && rooms[p.HomeId].Noise >= 12)
                        return new Concern("noise", "Noisy home", $"Sound carries through the walls on floor {p.HomeId / 2}.",
                            "There’s nowhere quiet at home. Even with my head under the pillow I can hear the neighbours.");
                    return new Concern("start", "A rough spell", "Still worried about getting there on time after a difficult spell.",
                        "It’s been a rough stretch. I’d like one day where I get there on time.");
            }
        }
    }
}
