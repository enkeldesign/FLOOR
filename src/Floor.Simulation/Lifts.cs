using System;

namespace Floor.Simulation
{
    public sealed partial class Tower
    {
        private readonly int[] lanes = new int[2 * (MaxFloor + 1)];

        private void CountQueue()
        {
            Array.Clear(lanes, 0, lanes.Length);
            Waiting = 0;
            // Each floor has its own two waiting lanes, independent of car assignment.
            foreach (Person p in people)
            {
                if (p.State != Activity.Waiting) continue;
                Waiting++;
                int lane = p.Height / 2;
                if (p.Position < 500) p.Position = Math.Max(35, 405 - 36 * lanes[lane]++);
                else p.Position = Math.Min(965, 595 + 36 * lanes[lane + 1]++);
            }
        }

        // Re-evaluate only unboarded journeys when the player switches between
        // all-stop and express. Once a person boards, their next stop is fixed.
        private int NextLeg(Person p)
        {
            int from = p.Height / 4;
            if (Express && from > 0 && p.Destination > 0 && (from < Junction) != (p.Destination < Junction))
            {
                if (!SkyLobby) return 0;
                if (from != Junction) return Junction;
            }
            return p.Destination;
        }

        private bool Eligible(Lift car, Person p)
        {
            if (p.State != Activity.Waiting) return false;
            if (!Express) return true;
            int from = p.Height / 4, to = NextLeg(p);
            bool upper = Math.Max(from, to) >= Junction;
            // A connects the lower floors to the interchange. B still carries
            // direct lobby journeys to floor four and above.
            if (SkyLobby && Math.Max(from, to) == Junction && Math.Min(from, to) > 0) upper = false;
            return (car == lifts[1]) == upper;
        }

        private Person? Oldest(Lift car, int floor = -1, int direction = 0)
        {
            Person? oldest = null;
            foreach (Person p in people)
            {
                if (!Eligible(car, p)) continue;
                if (floor >= 0 && floor * 4 != p.Height) continue;
                if (direction != 0 && direction != Math.Sign(NextLeg(p) * 4 - p.Height)) continue;
                if (oldest == null || p.QueueTime < oldest.QueueTime) oldest = p;
            }
            return oldest;
        }

        private Person? Dispatch(Lift car)
        {
            // Reserve enough passengers for the other empty car if it is already on its way.
            // A second car can respond to the same floor when one car would not suffice.
            if (lifts.Count == 1 || Express) return Oldest(car);
            Lift other = lifts[0] == car ? lifts[1] : lifts[0];
            Person? claim = null;
            foreach (Person p in people)
                if (p.Id == other.Pickup && Eligible(other, p)) { claim = p; break; }
            if (claim == null) return Oldest(car);

            int reserved = Capacity;
            Person? oldest = null;
            int sign = Math.Sign(NextLeg(claim) * 4 - claim.Height);
            foreach (Person p in people)
            {
                if (!Eligible(car, p)) continue;
                if (p.Height == claim.Height && sign == Math.Sign(NextLeg(p) * 4 - p.Height)
                    && reserved-- > 0) continue;
                if (oldest == null || p.QueueTime < oldest.QueueTime) oldest = p;
            }
            return oldest;
        }

        private static int NextStop(Lift car)
        {
            int stop = car.Riders[0].Leg;
            foreach (Person p in car.Riders)
                if ((p.Leg - stop) * car.Direction < 0) stop = p.Leg;
            return stop;
        }

        private void Move(Lift car)
        {
            car.Open = false;

            int floor = car.Height / 4;
            bool landed = car.Height % 4 == 0;
            if (landed)
            {
                for (int i = car.Riders.Count - 1; i >= 0; i--)
                {
                    Person p = car.Riders[i];
                    if (p.Leg != floor) continue;
                    car.Riders.RemoveAt(i);
                    if (floor != p.Destination && (floor == 0 || floor == Junction)) Transfers++;
                    p.Position = car.Position;
                    p.State = Activity.Walking;
                    car.Open = true;
                }
            }

            if (car.Load == 0)
            {
                Person? call = Dispatch(car);
                car.Pickup = call?.Id ?? 0;
                if (call == null)
                {
                    // After a quiet spell return to the lobby, ready for the next arrival.
                    car.Destination = floor;
                    int park = Learned(PlanKind.Dispatch) && car == lifts[1] && Minute >= 900 && Minute < 1080 ? Top : 0;
                    if (++car.Idle < 12 || car.Height == park * 4) return;
                    car.Destination = park;
                }
                else
                {
                    car.Idle = 0;
                    car.Destination = call.Height / 4;
                    if (call.Height == car.Height)
                    {
                        car.Direction = Math.Sign(NextLeg(call) - floor);
                        Board(car, floor);
                    }
                }
            }
            else if (landed && car.Load < Capacity) Board(car, floor);

            if (car.Load > 0)
            {
                car.Destination = NextStop(car);
                car.Pickup = 0;
            }
            if (car.Open) return;
            int speed = Upgraded ? 4 : 2;
            if (Express && car == lifts[1] && Math.Min(car.Height, car.Destination * 4) < 16)
                speed *= 2;
            int target = car.Destination * 4;
            // Always land exactly on intermediate service floors, even after a midflight upgrade.
            int distance = target - car.Height;
            if (car.Height % 4 != 0) speed = 2;
            else if (speed > 4 && car.Height > 16 && target < 16) speed = 4;
            car.Height += Math.Clamp(distance, -speed, speed);
            foreach (Person p in car.Riders) p.Height = car.Height;
        }

        private void Board(Lift car, int floor)
        {
            while (car.Load < Capacity)
            {
                Person? p = Oldest(car, floor, car.Direction);
                if (p == null) return;
                p.Leg = NextLeg(p);
                p.Position = car.Position;
                p.State = Activity.Riding;
                Trips++;
                totalWait += p.Wait;
                if (p.Wait > 7)
                {
                    p.Happiness = Math.Max(0, p.Happiness - Math.Min(16, p.Wait / 3));
                    p.Story = "Waited " + p.Wait + " min for the lift to floor " + p.Leg + ".";
                }
                else p.Happiness = Math.Min(100, p.Happiness + 1);
                p.Wait = 0;
                car.Riders.Add(p);
                car.Open = true;
            }
        }
    }
}
