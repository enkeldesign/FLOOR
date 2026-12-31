using System;
using System.IO;

namespace Floor.Simulation
{
    public sealed partial class Tower
    {
        // Save one example per active person per period, in roster order.
        // Completed counts and floor totals include people who have since left.
        private void WriteJourneys(BinaryWriter w)
        {
            foreach (var history in journeys)
            {
                w.Write((byte)history.Count);
                foreach (var run in history)
                {
                    w.Write(run.Day); w.Write((byte)run.Service);
                    w.Write((byte)run.Cars); w.Write((byte)run.Seats); w.Write((byte)run.ExpressFrom);
                    w.Write(run.SkyLobby); w.Write(run.StairAccess); w.Write(run.Dispatch);
                    w.Write(run.Partial); w.Write(run.Mixed);
                    w.Write(run.Abandoned); w.Write(run.Wait); w.Write(run.Boardings); w.Write(run.Stairs);
                    w.Write(run.FirstBoardings); w.Write(run.FirstWait);
                    for (int i = 1; i <= Top; i++)
                    {
                        w.Write(run.Counts[i]);
                        if (run.Counts[i] > 0) w.Write(run.Times[i]);
                    }
                    foreach (var p in people)
                    {
                        if (!run.First.TryGetValue(p.Id, out var first)) { w.Write(byte.MaxValue); continue; }
                        w.Write((byte)first.Origin); w.Write((byte)first.Destination);
                        w.Write(first.Minutes); w.Write(first.Wait);
                    }
                }
            }
            foreach (var p in people)
            {
                var trip = p.Travelling;
                if (trip == null) { w.Write(byte.MaxValue); continue; }
                w.Write((byte)trip.FromRoom); w.Write(trip.Started); w.Write(trip.Wait);
                w.Write(trip.Boardings); w.Write(trip.Stairs); w.Write(trip.FirstWait);
            }
        }

        private void ReadJourneys(BinaryReader r)
        {
            int Number(int maximum)
            {
                int n = r.ReadInt32();
                Check(n >= 0 && n <= maximum);
                return n;
            }
            bool Door(int address) => address == 0 || (address >= 2 && address <= 2 * Top + 1);
            for (int band = 0; band < journeys.Length; band++)
            {
                int count = r.ReadByte();
                Check(count <= RetainedPeriods);
                int latest = ServiceDay(Now) - (band > CurrentShift ? 1 : 0);
                for (int index = 0; index < count; index++)
                {
                    int day = Number(latest);
                    Check(day == latest - index);
                    var run = new JourneyPeriod {
                        Day = day, Service = (Service)r.ReadByte(), Cars = r.ReadByte(), Seats = r.ReadByte(),
                        ExpressFrom = r.ReadByte(), SkyLobby = r.ReadBoolean(), StairAccess = r.ReadBoolean(),
                        Dispatch = r.ReadBoolean(), Partial = r.ReadBoolean(), Mixed = r.ReadBoolean(),
                        Abandoned = Number(1000000), Wait = Number(100000000), Boardings = Number(1000000), Stairs = Number(1000000)
                    };
                    Check(run.Service <= Service.Connections && run.Cars >= 1 && run.Cars <= lifts.Count &&
                        (run.Seats == 3 || run.Seats == 5 || run.Seats == 6 || run.Seats == 8) &&
                        (run.ExpressFrom == 0 ? !run.SkyLobby : run.Cars == 2 && run.ExpressFrom >= 2 && run.ExpressFrom <= Top));
                    run.FirstBoardings = Number(run.Boardings);
                    run.FirstWait = Number(run.Wait);
                    for (int i = 1; i <= Top; i++)
                    {
                        run.Counts[i] = Number(1000000);
                        if (run.Counts[i] == 0) continue;
                        run.Times[i] = Number(100000000);
                        Check(run.Times[i] >= run.Counts[i]);
                        run.Completed += run.Counts[i];
                        run.Minutes += run.Times[i];
                    }
                    Check(run.Wait <= run.Minutes && run.Transfers >= 0 && run.Boardings + run.Stairs <= run.Minutes);
                    Check(run.FirstBoardings <= run.Completed && run.FirstBoardings + run.Stairs >= run.Completed &&
                        (run.FirstBoardings > 0 || run.Wait == 0) && (run.Connections > 0 || run.ConnectionWait == 0));
                    foreach (var p in people)
                    {
                        int from = r.ReadByte();
                        if (from == byte.MaxValue) continue;
                        int to = r.ReadByte();
                        Check(Door(from) && Door(to) && from / 2 != to / 2);
                        int elapsed = Number(run.Times[Math.Max(from, to) / 2]);
                        Check(elapsed > 0);
                        run.First.Add(p.Id, new Passage { Origin = from, Destination = to,
                            Minutes = elapsed, Wait = Number(Math.Min(elapsed, run.Wait)) });
                    }
                    Check(run.First.Count <= run.Completed);
                    journeys[band].Add(run);
                }
            }
            foreach (var p in people)
            {
                int from = r.ReadByte();
                if (from == byte.MaxValue) continue;
                Check(Door(from) && from / 2 != p.Destination && (p.State == Activity.Walking ||
                    p.State == Activity.Riding || p.State == Activity.Waiting || p.State == Activity.Stairs));
                int started = Number(Now);
                Check(started >= 1440);
                int age = Now - started;
                var trip = new Journey { FromRoom = from, Started = started, Wait = Number(age),
                    Boardings = Number(age), Stairs = Number(1) };
                trip.FirstWait = Number(trip.Wait);
                Check((trip.Boardings > 0 || trip.Wait == 0) && (trip.Boardings > 1 || trip.FirstWait == trip.Wait));
                Check((p.State != Activity.Riding || trip.Boardings > 0) &&
                    (p.State != Activity.Stairs || trip.Stairs > 0));
                var history = journeys[Band(started % 1440)];
                var run = history.Find(period => period.Day == ServiceDay(started));
                if (run != null) run.Pending++;
                else Check(history.Count == RetainedPeriods && ServiceDay(started) < history[RetainedPeriods - 1].Day);
                p.Travelling = trip;
            }
        }
    }
}
