using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Floor.Simulation
{
    public sealed partial class Tower
    {
        // Canonical little-endian save. V3 extends the room array and stores the director decisions. Bounded by building capacity, never by play time.
        // Store passenger order, pending journeys, per-room balances and daily counters.
        // V4 has the same layout as V3 and stores history in English.
        // V5 appends research, hotel readiness, pending and active cases and one vote per subject.
        // V6 appends the tower name and last response to a city visitor.
        // V7 separates addresses and appends the household ledger and recent departures.
        // V8 adds a bounded list of undirected relationships, each saved once.
        // V9 adds two bytes per fitted room for its interior and organisation.
        // V10 keeps one live priority, four recurring services, two days of
        // boarding counts and one recorded setback per person.
        // V11 adds active door-to-door clocks, three periods per band and the transfer priority.
        private const int Version = 11;
        private const int MaxBytes = 65536;

        public string Save()
        {
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream, Encoding.UTF8, true);
            w.Write(Version);
            w.Write(Top); w.Write(Cash); w.Write(Day); w.Write(Minute); w.Write(Stars);
            w.Write(LastNet); w.Write(LastIncome); w.Write(LastExpenses);
            w.Write(Trips); w.Write(totalWait); w.Write(MaxWait);
            w.Write(Upgraded); w.Write(Express); w.Write(nextId);
            foreach (Room r in rooms)
            {
                w.Write((int)r.Kind); w.Write(r.Revenue); w.Write(r.LastRevenue);
                w.Write(r.Visits); w.Write(r.Noise); w.Write(r.Sales); w.Write(r.Start); w.Write(r.Balance);
            }
            w.Write(people.Count);
            foreach (Person p in people)
            {
                w.Write(p.Id); w.Write((byte)p.HomeId); w.Write((sbyte)p.WorkId);
                w.Write((byte)p.VisitId); w.Write(p.HouseholdId);
                w.Write(p.Position); w.Write(p.Height); w.Write((int)p.State); w.Write((int)p.Purpose);
                w.Write(p.Target); w.Write(p.QueueTime); w.Write(p.Step); w.Write(p.Until);
                w.Write(p.Leg); w.Write(p.ScheduleDay); w.Write(p.Wait); w.Write(p.Happiness);
                w.Write(p.Savings); w.Write(p.FriendId); w.Write(p.Story);
            }
            w.Write(lifts.Count);
            foreach (Lift car in lifts)
            {
                w.Write(car.Height); w.Write(car.Direction); w.Write(car.Destination);
                w.Write(car.Pickup); w.Write(car.Idle); w.Write(car.Open); w.Write(car.Load);
                foreach (Person rider in car.Riders) w.Write(rider.Id);
            }
            w.Write(journal.Count);
            foreach (string entry in journal) w.Write(entry);
            w.Write(Flex); w.Write(Controls);
            w.Write(energyMinutes); w.Write(savedMinutes); w.Write(flexMinutes);
            w.Write(LastEnergy); w.Write(LastSaving); w.Write(LastPeak); w.Write(Paper);
            foreach (Room room in rooms) w.Write(room.Lined);
            foreach (Person p in people)
            {
                w.Write(p.MetDay); w.Write(p.FlexToday);
                w.Write(p.memories.Count);
                foreach (string entry in p.memories) w.Write(entry);
            }
            w.Write((int)Transit); w.Write((int)Roof); w.Write(permitDay);
            w.Write((int)Evening); w.Write(EveningDay); w.Write(EveningCount);
            w.Write(evenings); w.Write(StairTrips);
            w.Write(Ideas); w.Write(plans); w.Write(Transfers);
            foreach (Room room in rooms) w.Write(room.Ready);
            w.Write((int)Case); w.Write(caseDay); w.Write(speaker); w.Write(evidence); w.Write(nextCaseDay);
            w.Write((int)lastCase); w.Write(lastSpeaker); w.Write(answerDay); w.Write(backed); w.Write(sales);
            for (int i = 1; i < votes.Length; i++) w.Write(votes[i]);
            w.Write(Name); w.Write(cityDay); w.Write(cityAlternative);
            w.Write(nextHousehold); w.Write(padHome); w.Write(LastShortfall);
            foreach (var p in people)
            {
                if (p.Visitor) continue;
                w.Write(p.LostDay); w.Write(p.Accrued); w.Write(p.Spent);
                w.Write(p.Settled); w.Write(p.LastPay); w.Write(p.LastDue); w.Write(p.LastRent);
                w.Write(p.LastCosts); w.Write(p.LastSpent); w.Write(p.LastSupport);
            }
            w.Write(former.Count);
            foreach (var p in former)
            {
                w.Write(p.Id); w.Write(p.Day); w.Write(p.Address); w.Write(p.Memory);
                w.Write(p.Savings); w.Write(p.HouseholdId); w.Write(p.FriendId);
            }
            foreach (var p in people)
            {
                int count = 0;
                foreach (var link in p.Links) if (link.A == p.Id || link.Ended != 0) count++;
                w.Write((byte)count);
                foreach (var link in p.Links)
                {
                    if (link.A != p.Id && link.Ended == 0) continue;
                    w.Write(link.Other(p.Id)); w.Write((byte)link.Kind); w.Write((byte)link.Last);
                    w.Write((sbyte)link.Strength); w.Write(link.Since); w.Write(link.LastDay); w.Write(link.Ended);
                }
            }
            foreach (var room in rooms)
            {
                if (room.Kind < RoomKind.Home) continue;
                w.Write((byte)room.Style);
                w.Write((byte)room.Sign);
            }
            w.Write(Junction); w.Write(PriorityCall);
            foreach (var s in shifts)
            {
                w.Write((int)s.Service);
                w.Write(s.Trips); w.Write(s.Minutes); w.Write(s.Quick);
                w.Write(s.LastTrips); w.Write(s.LastMinutes); w.Write(s.LastQuick);
            }
            foreach (var p in people)
            {
                w.Write((byte)p.Loss);
                if (p.Loss == Trouble.None) continue;
                w.Write(p.LossDay); w.Write(p.LossMinute); w.Write(p.Points);
                w.Write(p.From); w.Write(p.To); w.Write(p.Delay); w.Write(p.Relief);
            }
            WriteJourneys(w);
            w.Flush();
            // The file and offline slots retain their 64 KiB binary ceiling even
            // when a full tower has three memories per neighbour.
            if (stream.Length + 4 > MaxBytes)
            {
                byte[] raw = stream.ToArray();
                stream.SetLength(4);
                w.Write(-2); // reserved Top marker
                w.Write(raw.Length - 4);
                using (var zip = new DeflateStream(stream, CompressionLevel.Fastest, true))
                    zip.Write(raw, 4, raw.Length - 4);
                Check(stream.Length + 4 <= MaxBytes);
            }
            w.Write(Checksum(stream.GetBuffer(), (int)stream.Length));
            return System.Convert.ToBase64String(stream.ToArray());
        }

        // Detect accidental truncation or damage. Local saves are never proof of authority.
        private static uint Checksum(byte[] bytes, int length)
        {
            uint result = 2166136261;
            for (int i = 0; i < length; i++) result = unchecked((result ^ bytes[i]) * 16777619);
            return result;
        }

        private static void Check(bool ok)
        {
            if (!ok) throw new FormatException("Could not read the save file.");
        }

        public static Tower Load(string save)
        {
            if (string.IsNullOrEmpty(save) || save.Length > MaxBytes * 2)
                throw new FormatException("The save file is empty or too large.");
            try
            {
                byte[] bytes = System.Convert.FromBase64String(save);
                Check(bytes.Length >= 8 && bytes.Length <= MaxBytes);
                using var stream = new MemoryStream(bytes, false);
                using var r = new BinaryReader(stream, new UTF8Encoding(false, true));
                stream.Position = bytes.Length - 4;
                Check(r.ReadUInt32() == Checksum(bytes, bytes.Length - 4));
                stream.Position = 0;
                int version = r.ReadInt32();
                Check(version >= 1 && version <= Version);
                var result = new Tower();
                if (version >= 7 && r.ReadInt32() == -2)
                {
                    int length = r.ReadInt32();
                    Check(length > 0 && length <= MaxBytes * 4);
                    using var packed = new MemoryStream(bytes, 12, bytes.Length - 16, false);
                    using var zip = new DeflateStream(packed, CompressionMode.Decompress);
                    using var unpacked = new BinaryReader(zip, new UTF8Encoding(false, true));
                    byte[] data = unpacked.ReadBytes(length);
                    Check(data.Length == length && zip.ReadByte() == -1);
                    using var body = new BinaryReader(new MemoryStream(data), new UTF8Encoding(false, true));
                    result.Read(body, version);
                    Check(body.BaseStream.Position == length);
                }
                else
                {
                    stream.Position = 4;
                    result.Read(r, version);
                    Check(stream.Position == bytes.Length - 4);
                }
                return result;
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is ArgumentException || ex is OverflowException)
            {
                throw new FormatException("Invalid save file.", ex);
            }
        }

        private void Read(BinaryReader reader, int version)
        {
            int Number(int min = 0, int max = int.MaxValue)
            {
                int n = reader.ReadInt32();
                Check(n >= min && n <= max);
                return n;
            }

            string History(int limit)
            {
                string text = reader.ReadString();
                Check(text.Length <= limit);
                if (version < 4) text = LegacyText.Translate(text);
                Check(text.Length <= limit);
                return text;
            }

            int oldCeiling = version < 3 ? 8 : MaxFloor;
            int roomCount = 2 * (oldCeiling + 1);
            Top = Number(-1, oldCeiling); Cash = Number(int.MinValue);
            Day = Number(1, 1400000); Minute = Number(0, 1439); Stars = Number(1, 5);
            LastNet = Number(int.MinValue); LastIncome = Number(); LastExpenses = Number();
            Trips = Number(); totalWait = Number(); MaxWait = Number();
            Upgraded = reader.ReadBoolean(); Express = reader.ReadBoolean(); nextId = Number(1, 10000000);
            for (int i = 0; i < roomCount; i++)
            {
                Room room = rooms[i];
                room.Kind = (RoomKind)Number(0, (int)(version < 5 ? RoomKind.Garden : RoomKind.Library));
                room.Revenue = Number(); room.LastRevenue = Number();
                room.Visits = Number(); room.Noise = Number(); room.Sales = Number();
                room.Start = Number(0, Minute); room.Balance = Number();
            }
            Check(rooms[0].Kind == (Top < 0 ? RoomKind.Empty : RoomKind.Lobby));
            for (int f = Math.Max(1, Top + 1); f <= MaxFloor; f++)
                Check(KindAt(f, 0) == RoomKind.Empty && KindAt(f, 1) == RoomKind.Empty);
            int count = Number(0, (version >= 7 ? 16 : 14) * oldCeiling);
            for (int i = 0; i < count; i++)
            {
                int id = Number(people.Count == 0 ? 1 : people[i - 1].Id + 1, nextId - 1);
                var p = new Person { Id = id, Name = NameFor(id) };
                if (version < 7)
                {
                    int room = 2 * Number(1, Top) + Number(0, 1);
                    var role = (RoomKind)Number((int)RoomKind.Home, (int)(version < 5 ? RoomKind.Cafe : RoomKind.Hotel));
                    Check(role == rooms[room].Kind && role != RoomKind.Garden);
                    SetFirstAddress(p, room, role, reader.ReadBoolean());
                }
                else
                {
                    p.HomeId = reader.ReadByte();
                    p.WorkId = reader.ReadSByte();
                    p.VisitId = reader.ReadByte();
                    p.HouseholdId = Number();
                    Check(p.Origin >= 2 && p.Origin < roomCount && p.WorkId >= Person.Looking);
                    Check(!p.Resident || (p.HomeId < roomCount && rooms[p.HomeId].Kind == RoomKind.Home &&
                        Occupants(p.HomeId) < 4));
                    Check(!p.WorksHere || Vacancies(p.WorkId) > 0);
                    p.Role = rooms[p.Origin].Kind;
                    if (p.Visitor)
                        Check(p.HomeId == 0 && p.WorkId == 0 && p.HouseholdId == 0 &&
                            (p.Role == RoomKind.Shop || p.Role == RoomKind.Cafe || p.Role == RoomKind.Hotel));
                    else Check(p.HouseholdId > 0 && !people.Exists(other => other.HouseholdId == p.HouseholdId &&
                        (other.HomeId != p.HomeId || !p.Resident)));
                }
                p.Position = Number(0, 1000); p.Height = Number(0, Top * 4);
                p.State = (Activity)Number(0, (int)(version < 3 ? Activity.Resting : version < 5 ? Activity.Stairs : Activity.Sleeping));
                p.Purpose = (Activity)Number(0, (int)(version < 5 ? Activity.Resting : Activity.Sleeping));
                p.Target = Number(0, Top * 2 + 1); p.QueueTime = Number(0, Now);
                p.Step = Number(0, version < 5 ? 2 : 3); p.Until = Number();
                p.Leg = Number(0, Top); p.ScheduleDay = Number(0, Day);
                p.Wait = Number(); p.Happiness = Number(0, 100);
                p.Savings = Number(0, version < 7 || p.Visitor ? 9999 : 1800000000);
                p.FriendId = Number(0, nextId - 1); p.Story = History(128);
                Check(p.Purpose != Activity.Stairs);
                if (p.State == Activity.Sleeping || p.Purpose == Activity.Sleeping)
                    Check(p.Visitor && p.Role == RoomKind.Hotel && p.Target == p.Origin);
                Check(p.State == Activity.Riding || p.State == Activity.Stairs || p.Height % 4 == 0);
                if (p.State == Activity.Waiting) Check(p.Height != p.Destination * 4);
                people.Add(p);
            }
            int cars = Number(0, 2);
            Check((cars == 0) == (Top == -1) && (!Express || (cars == 2 && Top >= 4)));
            for (int i = 0; i < cars; i++)
            {
                var car = new Lift(450 + 100 * i)
                {
                    Height = Number(0, 4 * Top), Direction = Number(-1, 1),
                    Destination = Number(0, Top), Pickup = Number(0, nextId - 1),
                    Idle = Number(), Open = reader.ReadBoolean()
                };
                // The wider-car decision is in the v3 extension. Check again after reading it.
                int seats = Number(0, Capacity + (version >= 3 ? 2 : 0));
                for (int j = 0; j < seats; j++)
                {
                    int id = Number(1, nextId - 1);
                    Person rider = people.Find(p => p.Id == id) ?? throw new FormatException();
                    Check(rider.State == Activity.Riding && rider.Height == car.Height &&
                        rider.Position == car.Position && !car.Riders.Contains(rider) && car.Direction != 0);
                    car.Riders.Add(rider);
                }
                lifts.Add(car);
            }
            foreach (Person p in people)
                if (p.State == Activity.Riding) Check(lifts.Exists(car => car.Riders.Contains(p)));
            int notes = Number(0, 6);
            for (int i = 0; i < notes; i++)
                journal.Add(History(192));
            if (version >= 2)
            {
                Flex = reader.ReadBoolean(); Controls = reader.ReadBoolean();
                int maxPower = 4 + 8 * oldCeiling;
                int maxSaving = 4 * oldCeiling;
                energyMinutes = Number(0, maxPower * Minute);
                savedMinutes = Number(0, maxSaving * Minute);
                flexMinutes = Number(0, Minute);
                LastEnergy = Number(0, maxPower * 24);
                LastSaving = Number(0, maxSaving * 24);
                LastPeak = Number();
                Paper = History(192);
                for (int i = 0; i < roomCount; i++)
                {
                    Room room = rooms[i];
                    room.Lined = reader.ReadBoolean();
                    Check(!room.Lined || room.Kind == RoomKind.Home);
                }
                foreach (Person p in people)
                {
                    p.MetDay = Number(0, Day);
                    p.FlexToday = reader.ReadBoolean();
                    int memories = Number(0, 3);
                    for (int i = 0; i < memories; i++)
                        p.memories.Add(History(128));
                }
            }
            if (version >= 3)
            {
                Transit = (TransitPlan)Number(0, 2); Roof = (RoofPlan)Number(0, 2);
                permitDay = Number(0, Day);
                Evening = (Gathering)Number(0, 2);
                EveningDay = Number(0, Day + 1); EveningCount = Number(0, 16 * MaxFloor);
                evenings = Number(0, Day); StairTrips = Number();
                Check(Top <= FloorLimit && (Roof == RoofPlan.None || Transit != TransitPlan.None));
                Check((permitDay == 0) == (Transit == TransitPlan.None));
                Check((EveningDay == 0) == (Evening == Gathering.None) && (evenings == 0) == (EveningDay == 0));
                Check(!lifts.Exists(l => l.Load > Capacity));
                Check(!people.Exists(p => p.State == Activity.Stairs &&
                    (Transit != TransitPlan.Stairs || Math.Abs(p.Height - p.Leg * 4) > 8)));
            }
            if (version >= 5)
            {
                Ideas = Number(0, 9); plans = Number(0, (1 << PlanCount) - 1); Transfers = Number();
                for (int i = 0; i < PlanCount; i++)
                    if (Learned((PlanKind)i))
                        Check(Stars >= StarCost((PlanKind)i) && (i % 2 == 0 || Learned((PlanKind)(i - 1))));
                foreach (var room in rooms)
                {
                    room.Ready = reader.ReadBoolean();
                    Check(!room.Ready || room.Kind == RoomKind.Hotel);
                    if (room.Kind == RoomKind.Hotel) Check(Learned(PlanKind.Hotel) && room.Visits <= Beds);
                    if (room.Kind == RoomKind.Library) Check(Learned(PlanKind.Library));
                }
                Case = (CaseKind)Number(0, (int)CaseKind.Shelf);
                caseDay = Number(0, Day); speaker = Number(0, nextId - 1);
                evidence = Number(); nextCaseDay = Number(0, Day + 3);
                lastCase = (CaseKind)Number(0, (int)CaseKind.Shelf);
                lastSpeaker = Number(0, nextId - 1); answerDay = Number(0, Day);
                backed = reader.ReadBoolean(); sales = Number(0, 10);
                for (int i = 1; i < votes.Length; i++) votes[i] = Number(0, 2);
                Check(lastCase == CaseKind.None ? Array.TrueForAll(votes, x => x == 0) :
                    votes[(int)lastCase] == (backed ? 1 : 2));
                Check(Pending ? caseDay > 0 && caseDay >= nextCaseDay && StillRelevant(Author) : speaker == 0 && evidence == 0);
                Check(lastCase == CaseKind.None ? answerDay == 0 && lastSpeaker == 0 && !backed :
                    lastSpeaker > 0 && answerDay > 0 && answerDay <= caseDay);
                Check(sales == 0 || backed && lastCase == CaseKind.Baking);
            }
            else Ideas = Math.Min(Stars, Day - 1);
            if (version >= 6)
            {
                Check(Rename(reader.ReadString()));
                cityDay = Number(0, Day);
                cityAlternative = reader.ReadBoolean();
                Check(cityDay == 0 ? !cityAlternative :
                    cityDay % 3 != 0 && (cityDay != Day || Day % 3 != 1 || Minute >= 720));
            }
            if (version >= 7)
            {
                nextHousehold = Number(1, 100000000);
                padHome = Number(0, rooms.Length - 1);
                Check(padHome == 0 || (lastCase == CaseKind.Pads && backed && rooms[padHome].Kind == RoomKind.Home));
                LastShortfall = Number(0, 24 * Rent(RoomKind.Home));
                foreach (var p in people)
                {
                    Check(p.Target == 0 || rooms[p.Target].Kind != RoomKind.Empty);
                    if (p.Visitor) continue;
                    Check(p.HouseholdId < nextHousehold);
                    p.LostDay = Number(0, Day);
                    Check(p.Seeking == (p.LostDay > 0));
                    p.Accrued = Number(0, 144000); p.Spent = Number(0, 5000);
                    p.Settled = reader.ReadBoolean();
                    p.LastPay = Number(0, 1440); p.LastDue = Number(0, Rent(RoomKind.Home));
                    p.LastRent = Number(0, p.LastDue); p.LastCosts = Number(0, LivingCosts);
                    p.LastSpent = Number(0, 5000); p.LastSupport = Number(-2000, 2000);
                }
                int left = Number(0, ArchiveLimit);
                for (int i = 0; i < left; i++)
                {
                    int id = Number(1, nextId - 1);
                    Check(!people.Exists(a => a.Id == id) && !former.Exists(a => a.Id == id));
                    former.Add(new FormerNeighbour
                    {
                        Id = id, Name = NameFor(id), Day = Number(1, Day),
                        Address = History(64), Memory = History(128), Savings = Number(),
                        HouseholdId = Number(0, nextHousehold - 1), FriendId = Number(0, nextId - 1)
                    });
                }
            }
            else if (lastCase == CaseKind.Pads && backed)
                padHome = people.Find(p => p.Id == lastSpeaker)?.HomeId ?? 0;
            if (version < 8)
            {
                foreach (var p in people)
                {
                    if (p.FriendId == 0) continue;
                    var friend = people.Find(a => a.Id == p.FriendId && a != p && a.FriendId == p.Id)
                        ?? throw new FormatException();
                    if (p.Id < friend.Id) Connect(p, friend, p.MetDay, Bond.Friend, Encounter.Earlier);
                }
            }
            else foreach (var p in people)
            {
                int saved = reader.ReadByte();
                Check(saved <= LinkLimit + PastLimit);
                for (int i = 0; i < saved; i++)
                {
                    int id = Number(1, nextId - 1);
                    Check(id != p.Id && p.LinkTo(id) == null);
                    var other = people.Find(a => a.Id == id);
                    var link = new Relationship
                    {
                        A = Math.Min(p.Id, id), B = Math.Max(p.Id, id),
                        Kind = (Bond)reader.ReadByte(), Last = (Encounter)reader.ReadByte(),
                        Strength = reader.ReadSByte(), Since = Number(0, Day), LastDay = Number(0, Day),
                        Ended = Number(0, Day)
                    };
                    Check(link.Kind <= Bond.Partner && link.Last <= Encounter.Earlier && link.Since <= link.LastDay);
                    Check(link.Kind switch
                    {
                        Bond.Dispute => link.Strength == -1,
                        Bond.Acquaintance => link.Strength == 1 || link.Strength == 2,
                        Bond.Friend => link.Strength >= 3 && link.Strength <= 6,
                        _ => link.Strength == 6
                    });
                    if (link.Ended == 0)
                    {
                        if (other == null || id < p.Id) throw new FormatException();
                        Attach(other, link);
                    }
                    else Check(other == null && link.Ended >= link.LastDay);
                    Attach(p, link);
                }
                int active = p.ActiveLinks;
                Check(active <= LinkLimit && p.links.Count - active <= PastLimit);
                int partners = 0;
                foreach (var link in p.links)
                    if (link.Ended == 0 && link.Kind == Bond.Partner) partners++;
                Check(partners <= 1);
                int friend = p.FriendId, since = p.MetDay;
                p.FeatureFriend();
                Check(friend == p.FriendId && since == p.MetDay);
            }
            for (int id = 2; id < rooms.Length; id++)
            {
                Room room = rooms[id];
                if (room.Kind < RoomKind.Home) continue;
                if (version < 9) { Furnish(id); continue; }
                room.Style = reader.ReadByte();
                room.Sign = reader.ReadByte();
                Check(room.Style < 4 && room.Sign <= MaxFloor * 2 && (room.Sign == 0) == (room.Kind == RoomKind.Home));
                if (room.Sign == 0) continue;
                for (int i = 2; i < id; i++)
                    if (rooms[i].Sign == room.Sign)
                        Check(room.Kind == RoomKind.Office && rooms[i].Kind == RoomKind.Office && i == (id ^ 1));
            }
            if (version >= 10)
            {
                Junction = Number(2, Math.Max(Top, 4));
                Check(Junction == 4 || Top >= 4);
                PriorityCall = Number(0, nextId - 1);
                Check(PriorityCall == 0 || people.Exists(p => p.Id == PriorityCall && p.State == Activity.Waiting));
                foreach (var s in shifts)
                {
                    s.Service = (Service)Number(0, (int)(version < 11 ? Service.Nearest : Service.Connections));
                    s.Trips = Number(0, 30000); s.Minutes = Number(); s.Quick = Number(0, s.Trips);
                    s.LastTrips = Number(0, 30000); s.LastMinutes = Number(); s.LastQuick = Number(0, s.LastTrips);
                }
                foreach (var p in people)
                {
                    p.Loss = (Trouble)reader.ReadByte();
                    Check(p.Loss <= Trouble.Fair);
                    if (p.Loss == Trouble.None) continue;
                    p.LossDay = Number(1, Day); p.LossMinute = Number(0, 1439); p.Points = Number(0, 100);
                    p.From = Number(0, Top); p.To = Number(0, Top); p.Delay = Number(0, Now);
                    p.Relief = reader.ReadBoolean();
                }
            }
            if (version >= 11) ReadJourneys(reader);
            CountQueue();
        }
    }
}
