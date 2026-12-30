using System;
using System.Collections.Generic;

namespace Floor.Simulation
{
    public enum Bond { Acquaintance, Friend, Dispute, Partner }
    public enum Encounter { Introduction, Queue, Lobby, Office, Cafe, Library, Help, Argument, Reconciliation, Together, Earlier }

    // One instance per pair. Both endpoints see the same history and strength.
    public sealed class Relationship
    {
        public int A { get; internal set; }
        public int B { get; internal set; }
        public Bond Kind { get; internal set; }
        public Encounter Last { get; internal set; }
        public int Strength { get; internal set; }
        public int Since { get; internal set; }
        public int LastDay { get; internal set; }
        public int Ended { get; internal set; }
        public bool Friendly => Ended == 0 && (Kind == Bond.Friend || Kind == Bond.Partner);
        public int Other(int id) => id == A ? B : A;
    }

    public sealed partial class Person
    {
        internal readonly List<Relationship> links = new List<Relationship>();
        public IReadOnlyList<Relationship> Links => links;
        public Relationship? LinkTo(int id) => links.Find(link => link.Other(Id) == id);
        internal int ActiveLinks
        {
            get
            {
                int count = 0;
                foreach (var link in links) if (link.Ended == 0) count++;
                return count;
            }
        }
        internal bool CanMeet(int day)
        {
            int encounters = 0;
            foreach (var link in links) if (link.LastDay == day && ++encounters >= 2) return false;
            return !Visitor;
        }

        // Compatibility for the newspaper, postcards and older controllers that
        // ask for one name. All pairs, including non-featured friends, live in Links.
        internal void FeatureFriend()
        {
            Relationship? best = null;
            foreach (var link in links)
            {
                if (!link.Friendly) continue;
                if (best == null || link.Since > best.Since ||
                    (link.Since == best.Since && link.Strength > best.Strength)) best = link;
            }
            FriendId = best?.Other(Id) ?? 0;
            MetDay = best?.Since ?? 0;
        }
    }

    public sealed partial class Tower
    {
        private const int LinkLimit = 6, PastLimit = 2;

        private static void Attach(Person p, Relationship link)
        {
            int i = p.links.FindIndex(a => a.Other(p.Id) > link.Other(p.Id));
            p.links.Insert(i < 0 ? p.links.Count : i, link);
        }

        private static Relationship Connect(Person a, Person b, int day, Bond kind, Encounter cause)
        {
            var link = new Relationship
            {
                A = Math.Min(a.Id, b.Id), B = Math.Max(a.Id, b.Id), Since = day, LastDay = day,
                Kind = kind, Strength = kind == Bond.Friend ? 3 : 1, Last = cause
            };
            Attach(a, link);
            Attach(b, link);
            a.FeatureFriend();
            b.FeatureFriend();
            return link;
        }

        private void Farewell(Person leaving)
        {
            foreach (var link in leaving.links)
            {
                if (link.Ended != 0) continue;
                var other = people.Find(p => p.Id == link.Other(leaving.Id));
                if (other == null) continue;
                if (link.Friendly) other.Remember(Day, "Said goodbye to " + leaving.Name + " who left the tower.");
                link.Ended = Day;
                other.FeatureFriend();
                Relationship? oldest = null;
                int count = 0;
                foreach (var prior in other.links)
                    if (prior.Ended > 0)
                    {
                        count++;
                        if (oldest == null || prior.Ended < oldest.Ended) oldest = prior;
                    }
                if (count > PastLimit && oldest != null) other.links.Remove(oldest);
            }
        }

        private static bool Chooses(Person who, Person other)
        {
            // Each adult can decline. A caretaker cannot choose for either of them.
            if (who.Visitor || who.HouseholdId == other.HouseholdId || (who.Id * 11 + other.Id * 2) % 7 >= 4)
                return false;
            foreach (var link in who.links)
                if (link.Ended == 0 && (link.Kind == Bond.Partner ||
                    (link.Friendly && link.Other(who.Id) != other.Id && link.Strength >= 6 &&
                        link.Other(who.Id) < other.Id))) return false;
            return true;
        }

        private bool EncounterPair(Person a, Person b, Encounter place)
        {
            if (a == b || !a.CanMeet(Day) || !b.CanMeet(Day)) return false;
            Relationship? pair = a.LinkTo(b.Id);
            if (pair != null && (pair.Ended != 0 || pair.LastDay == Day)) return false;
            bool queue = place == Encounter.Queue;
            bool argument = queue && Math.Max(a.Wait, b.Wait) >= 12 && a.Preference != b.Preference;
            bool helping = place == Encounter.Help;
            if (pair == null)
            {
                if (a.ActiveLinks >= LinkLimit || b.ActiveLinks >= LinkLimit) return false;
                pair = Connect(a, b, Day, Bond.Acquaintance, place);
                pair.Strength = 0;
            }
            var before = pair.Kind;
            pair.LastDay = Day;
            pair.Last = place;
            if (argument && before != Bond.Partner)
            {
                pair.Kind = Bond.Dispute;
                pair.Strength = -1;
                pair.Last = Encounter.Argument;
            }
            else if (before == Bond.Dispute)
            {
                pair.Kind = Bond.Acquaintance;
                pair.Strength = 1;
                pair.Last = Encounter.Reconciliation;
            }
            else
            {
                pair.Strength = Math.Min(6, pair.Strength + (queue || helping ? 3 : 1));
                if (before == Bond.Acquaintance && pair.Strength >= 3)
                {
                    pair.Kind = Bond.Friend;
                    pair.Since = Day;
                }
                else if (before == Bond.Friend && pair.Strength >= 6 && Day >= pair.Since + 4 &&
                    Chooses(a, b) && Chooses(b, a))
                {
                    pair.Kind = Bond.Partner;
                    pair.Last = Encounter.Together;
                }
            }
            a.FeatureFriend();
            b.FeatureFriend();
            if (before == pair.Kind) return true;
            if (pair.Kind == Bond.Friend && queue)
            {
                a.Remember(Day, "Started chatting to " + b.Name + " in the queue.");
                b.Remember(Day, "Met " + a.Name + " in the lift queue.");
            }
            else if (pair.Kind == Bond.Partner)
            {
                a.Remember(Day, b.Name + " and I decided to be partners.");
                b.Remember(Day, a.Name + " and I decided to be partners.");
                Note(a.Name + " and " + b.Name + " chose to be partners.");
            }
            else if (pair.Kind == Bond.Dispute)
            {
                a.Remember(Day, "Argued with " + b.Name + " about whose turn it was in the queue.");
                b.Remember(Day, "Fell out with " + a.Name + " in the lift queue.");
            }
            return true;
        }

        private void Meet(Person p)
        {
            if (!p.CanMeet(Day)) return;
            foreach (var other in people)
                if (other.State == Activity.Waiting && other.Height == p.Height && other.Origin != p.Origin &&
                    EncounterPair(p, other, Encounter.Queue)) return;
        }

        // Only people standing in the same room count. Neither a shared destination
        // nor identical job titles imply that two people have met.
        private Encounter? Place(Person p)
        {
            if (p.Visitor) return null;
            if (p.State == Activity.Waiting && p.Wait >= 12) return Encounter.Queue;
            if (p.State == Activity.Walking && p.Height == 0) return Encounter.Lobby;
            if (p.State == Activity.Home && p.LastSupport != 0) return Encounter.Help;
            if (p.State == Activity.Eating || (p.State == Activity.Working && p.Role == RoomKind.Cafe))
                return Encounter.Cafe;
            if (p.State == Activity.Working && p.Role == RoomKind.Office) return Encounter.Office;
            if (p.State == Activity.Resting && rooms[p.Target].Kind == RoomKind.Library) return Encounter.Library;
            return null;
        }

        private readonly Person?[] encounters = new Person?[(MaxFloor + 1) * 2 + MaxFloor + 2];

        private void SocialRound()
        {
            if (people.Count < 2 || Minute % 10 != 0 || Minute < 360 || Minute > 1320) return;
            Array.Clear(encounters, 0, encounters.Length);
            for (int i = 0; i < people.Count; i++)
            {
                var p = people[(i + Day + Minute / 10) % people.Count];
                var place = Place(p);
                if (!place.HasValue || !p.CanMeet(Day)) continue;
                int key = place == Encounter.Queue ? rooms.Length + p.Height / 4 :
                    place == Encounter.Lobby ? 0 : p.Target;
                var other = encounters[key];
                encounters[key] = p;
                if (other == null || Place(other) != place) continue;
                if (place == Encounter.Help && (other.HouseholdId != p.HouseholdId ||
                    Math.Sign(other.LastSupport) == Math.Sign(p.LastSupport))) continue;
                if (EncounterPair(p, other, place.Value)) encounters[key] = null;
            }
        }
    }
}
