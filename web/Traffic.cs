using System.Collections.Generic;
using Floor.Simulation;

namespace Floor.Web;

internal record CarText(float Floor, int To, int Load, bool Open);
internal record CallText(int Id, string Name, int From, int To, int Wait);
internal record TrafficText(int Top, int Active, int Priority, string Result, int GoodWait, bool Upgraded,
    List<CarText> Cars, List<CallText> Calls, List<Shift> Shifts, List<JourneyReport> Journeys);

internal static partial class Player
{
    static TrafficText Traffic(Tower t)
    {
        if (view.ActiveTab != 1) return null;
        var cars = new List<CarText>();
        foreach (var car in t.Lifts)
            cars.Add(new CarText(car.Y, car.Destination, car.Load, car.Open));
        var calls = new List<CallText>();
        foreach (var p in t.People)
            if (p.State == Activity.Waiting)
                calls.Add(new CallText(p.Id, p.Name, (int)p.Y, t.NextFloor(p), p.Wait));
        var shifts = new List<Shift>();
        var journeys = new List<JourneyReport>();
        for (int i = 0; i < 4; i++)
        {
            shifts.Add(t.ServiceAt(i));
            journeys.Add(t.JourneysAt(i));
        }
        return new TrafficText(t.Top, t.CurrentShift, t.PriorityCall, t.CallResult, Tower.GoodWait, t.Upgraded, cars, calls, shifts, journeys);
    }
}
