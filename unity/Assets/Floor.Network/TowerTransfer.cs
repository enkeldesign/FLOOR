using System;
using Floor.Simulation;

namespace Floor.Network
{
    // One format for a file and an authenticated PUT. A downloaded file never
    // conveys authority to overwrite a cloud revision.
    public static class TowerTransfer
    {
        public const int Limit = 90112;

        public static Checkpoint Capture(Tower tower, int expectedRevision = 0)
        {
            if (expectedRevision < 0 || expectedRevision >= 2147483646)
                throw new ArgumentOutOfRangeException(nameof(expectedRevision));
            var value = new Checkpoint {
                expectedRevision = expectedRevision,
                day = tower.Day, floors = tower.Top + 1, people = tower.People.Count,
                waitMinutes = tower.MaxWait, trigger = "quiet", save = tower.Save()
            };
            // Detect the meeting itself. Don't turn every visit into a dialogue.
            if (value.people >= 3 && value.waitMinutes >= 8) value.trigger = "rush";
            else if (tower.NewFriendshipToday) value.trigger = "neighbour";
            else if (value.people > 0 && tower.Minute >= 1260) value.trigger = "closing";
            return value;
        }

        static Tower Decode(string data, int day, int floors, int people, int wait, string trigger)
        {
            Tower restored = Tower.Load(data);
            Checkpoint actual = Capture(restored);
            if (actual.day != day || actual.floors != floors || actual.people != people ||
                actual.waitMinutes != wait || actual.trigger != trigger)
                throw new FormatException("Uppgifterna stämmer inte med tornet.");
            return restored;
        }

        public static Tower OpenFile(Checkpoint file)
        {
            if (file == null || file.expectedRevision != 0) throw new FormatException();
            return Decode(file.save, file.day, file.floors, file.people, file.waitMinutes, file.trigger);
        }

        // Always decode into a candidate. The owner chooses whether to adopt it.
        // Reopening the same remote save replays from the same starting point.
        public static Tower Resume(Snapshot remote, int minRevision)
        {
            if (remote == null || minRevision < 0 || remote.revision < Math.Max(1, minRevision) ||
                remote.catchupMinutes < 0 || remote.catchupMinutes > 120 || remote.catchupMinutes % 30 != 0)
                throw new FormatException("Okänd eller för gammal version.");
            Tower candidate = Decode(remote.save, remote.day, remote.floors, remote.people,
                remote.waitMinutes, remote.trigger);
            for (int i = 0; i < remote.catchupMinutes; i++) candidate.Tick();
            return candidate;
        }
    }
}
