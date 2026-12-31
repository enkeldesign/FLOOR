using System;
using System.Collections.Generic;

namespace Floor.Simulation
{
    // One trip between doors on different floors. The lobby door is room 0.
    // Transfers change Leg, but never start a second clock.
    internal sealed class Journey
    {
        internal int Started, FromRoom, Wait, FirstWait, Boardings, Stairs;
    }

    public sealed partial class Person
    {
        internal Journey? Travelling;
    }

    public sealed class Passage
    {
        internal int Origin, Destination;
        public int From => Origin / 2;
        public int To => Destination / 2;
        public int Minutes { get; internal set; }
        public int Wait { get; internal set; }
    }

    public sealed class JourneyPeriod
    {
        public int Day { get; internal set; }
        public Service Service { get; internal set; }
        public int Cars { get; internal set; }
        public int Seats { get; internal set; }
        public int ExpressFrom { get; internal set; }
        public bool SkyLobby { get; internal set; }
        public bool StairAccess { get; internal set; }
        public bool Dispatch { get; internal set; }
        public bool Partial { get; internal set; }
        public bool Mixed { get; internal set; }
        public int Pending { get; internal set; }
        public int Abandoned { get; internal set; }
        public int Completed { get; internal set; }
        public int Minutes { get; internal set; }
        public int Wait { get; internal set; }
        public int Boardings { get; internal set; }
        public int FirstBoardings { get; internal set; }
        public int FirstWait { get; internal set; }
        public int Connections => Boardings - FirstBoardings;
        public int ConnectionWait => Wait - FirstWait;
        public int Stairs { get; internal set; }
        public int Transfers => Boardings + Stairs - Completed;

        // Count each trip once, at its higher endpoint. A change of car
        // never inflates the sample at the interchange.
        internal readonly int[] Counts = new int[Tower.MaxFloor + 1];
        internal readonly int[] Times = new int[Tower.MaxFloor + 1];
        internal readonly Dictionary<int, Passage> First = new Dictionary<int, Passage>();
        public int SlowestFloor
        {
            get
            {
                int slow = 0;
                for (int i = 1; i < Counts.Length; i++)
                    if (Counts[i] > 0 && (slow == 0 || (long)Times[i] * Counts[slow] > (long)Times[slow] * Counts[i]))
                        slow = i;
                return slow;
            }
        }
        public int FloorMinutes => Times[SlowestFloor];
        public int FloorTrips => Counts[SlowestFloor];

        internal void Arrive(int id, int target, Journey trip, int elapsed)
        {
            Completed++;
            Minutes += elapsed;
            Wait += trip.Wait;
            Boardings += trip.Boardings;
            if (trip.Boardings > 0) FirstBoardings++;
            FirstWait += trip.FirstWait;
            Stairs += trip.Stairs;
            int floor = Math.Max(trip.FromRoom, target) / 2;
            Counts[floor]++;
            Times[floor] += elapsed;
            if (!First.ContainsKey(id))
                First.Add(id, new Passage { Origin = trip.FromRoom, Destination = target, Minutes = elapsed, Wait = trip.Wait });
        }
    }

    public sealed class JourneyReport
    {
        public const int Minimum = 3;
        public int MinimumTrips => Minimum;
        public JourneyPeriod? Latest { get; internal set; }
        public bool InProgress { get; internal set; }
        // While a new rush is running, keep yesterday's finished comparison.
        public JourneyPeriod? Before { get; internal set; }
        public JourneyPeriod? After { get; internal set; }
        public int PersonId { get; internal set; }
        public Passage? Earlier { get; internal set; }
        public Passage? Later { get; internal set; }
        public int Matched { get; internal set; }
        public int Slower { get; internal set; }
        public int Faster { get; internal set; }
    }

    public sealed partial class Tower
    {
        private const int RetainedPeriods = 3;
        private readonly List<JourneyPeriod>[] journeys = {
            new List<JourneyPeriod>(), new List<JourneyPeriod>(), new List<JourneyPeriod>(), new List<JourneyPeriod>()
        };
        private static readonly int[] StartMinutes = { 300, 660, 900, 1260 };
        private static int Band(int minute) => minute < 300 ? 3 : minute < 660 ? 0 : minute < 900 ? 1 : minute < 1260 ? 2 : 3;
        // A night is a single 21:00–05:00 period, even when the daily books close.
        private static int ServiceDay(int time) => (time - 300) / 1440;

        private JourneyPeriod ObserveService()
        {
            int band = CurrentShift, day = ServiceDay(Now);
            var history = journeys[band];
            var service = shifts[band].Service;
            int boundary = Express ? Junction : 0;
            bool stairs = Transit == TransitPlan.Stairs;
            bool dispatch = band == 2 && Learned(PlanKind.Dispatch) && lifts.Count > 1;
            if (history.Count == 0 || history[0].Day != day)
            {
                if (history.Count == RetainedPeriods) history.RemoveAt(RetainedPeriods - 1);
                history.Insert(0, new JourneyPeriod {
                    Day = day, Service = service, Cars = lifts.Count, Seats = Capacity, ExpressFrom = boundary,
                    SkyLobby = SkyLobby, StairAccess = stairs, Dispatch = dispatch, Partial = Minute != StartMinutes[band]
                });
            }
            var run = history[0];
            if (run.Service != service || run.Cars != lifts.Count || run.Seats != Capacity ||
                run.ExpressFrom != boundary || run.SkyLobby != SkyLobby || run.StairAccess != stairs || run.Dispatch != dispatch)
                run.Mixed = true;
            return run;
        }

        private void BeginJourney(Person p, int target)
        {
            // A diversion from a queue or corridor has no new departure door.
            bool between = p.State == Activity.Waiting || p.State == Activity.Walking;
            EndJourney(p, false);
            if (between || p.Height / 4 == target / 2) return;
            ObserveService().Pending++;
            p.Travelling = new Journey { Started = Now, FromRoom = p.State == Activity.Away ? 0 : p.Target };
        }

        private void EndJourney(Person p, bool arrived)
        {
            var trip = p.Travelling;
            if (trip == null) return;
            p.Travelling = null;
            foreach (var run in journeys[Band(trip.Started % 1440)])
            {
                if (run.Day != ServiceDay(trip.Started)) continue;
                run.Pending--;
                if (arrived) run.Arrive(p.Id, p.Target, trip, Now - trip.Started);
                else run.Abandoned++;
                break;
            }
        }

        public JourneyReport JourneysAt(int band)
        {
            var report = new JourneyReport();
            var history = journeys[band];
            if (history.Count == 0) return report;
            report.Latest = history[0];
            report.InProgress = CurrentShift == band && history[0].Day == ServiceDay(Now);
            for (int i = report.InProgress ? 1 : 0; i < history.Count; i++)
            {
                var run = history[i];
                if (run.Partial || run.Mixed || run.Pending != 0 || run.Completed < JourneyReport.Minimum) continue;
                if (report.After == null) { report.After = run; continue; }
                report.Before = run;
                break;
            }
            if (report.Before == null || report.After == null) return report;
            // Each person votes once. Match the same two doors in the same
            // direction. Prefer the largest setback, then the largest gain.
            int largest = 0;
            foreach (var p in people)
            {
                if (!report.Before.First.TryGetValue(p.Id, out var a) || !report.After.First.TryGetValue(p.Id, out var b) ||
                    a.Origin != b.Origin || a.Destination != b.Destination) continue;
                report.Matched++;
                int change = b.Minutes - a.Minutes;
                if (change == 0) continue;
                if (change > 0) report.Slower++;
                else report.Faster++;
                if (largest > 0 ? change <= largest : change < 0 && change >= largest) continue;
                report.PersonId = p.Id;
                report.Earlier = a;
                report.Later = b;
                largest = change;
            }
            return report;
        }
    }
}
