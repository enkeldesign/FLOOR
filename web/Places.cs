using System.Collections.Generic;
using Floor.Host;
using Floor.Simulation;

namespace Floor.Web;

internal record PlaceText(int Sign, string Name, string Kind, string Colour, int[] Lines, List<int> Addresses,
    int Lead, string Role, int Staff, int Present, int Happiness, int Visits, int Sales,
    int Income, int Costs, int Yesterday, string Line, bool Ready, int Beds, string Proposal);

internal static partial class Player
{
    static List<PlaceText> Directory(Tower t)
    {
        var entries = new List<PlaceText>();
        if (view.ActiveTab != 2) return entries;
        Person speaker = t.Case == CaseKind.Rush || t.Case == CaseKind.Baking ? t.Author : null;
        foreach (var a in t.Places())
        {
            int id = a.Addresses[0];
            bool ready = t.RoomAt(id / 2, id % 2).Ready;
            entries.Add(new PlaceText(a.Sign, a.Name, Tower.Label(a.Kind), "#" + Signs.Colour(a.Sign).ToString("X6"),
                Signs.Lines(a.Sign), a.Addresses, a.Lead?.Id ?? 0, a.Role, a.Staff, a.Present, a.Happiness,
                a.Visits, a.Sales, a.Income, a.Costs, a.Yesterday, Dispatch(t, a, ready), ready, t.Beds,
                speaker != null && a.Addresses.Contains(speaker.WorkId) ? t.House(Tower.CaseCard).Title : ""));
        }
        return entries;
    }

    // Today’s note comes from the person who represents this place. Avoid
    // calling a visit a sale in a garden, or treating rent as a shop's takings.
    static string Dispatch(Tower t, Place a, bool ready)
    {
        if (a.Lead == null) return "";
        int floor = a.Addresses[0] / 2;
        bool late = t.Minute >= 1210;
        bool alternate = (t.Day + a.Sign) % 2 == 0;
        switch (a.Kind)
        {
            case RoomKind.Office:
                if (a.Addresses.Count == 2)
                    return a.Present == 0 ? $"Last one out of {a.Name} has to check both wings. Guess who’s got the keys?"
                        : $"We’ve taken both sides of floor {floor}. We still meet by the lift to swap the good pencils.";
                if (a.Happiness < 60) return "I asked what would make Mondays better. Nearly everyone drew a faster lift.";
                if (t.TrialShifts || t.Flex) return $"At {a.Name} we start at different times now. I’ve moved the team breakfast to lunch.";
                if (a.Present == 0) return $"I left a note on the whiteboard at {a.Name}. First one in gets to pick the music.";
                return alternate ? "I keep a desk free by the window for interviews. I’ve caught three of us having lunch there."
                    : $"You can tell which floor is ours. Somebody’s put a little paper {((a.Sign & 1) == 0 ? "boat" : "bird")} on every desk.";
            case RoomKind.Cafe:
                if (a.Present == 0 && !late) return "You’ll know we’re open when you hear the grinder. The first cup is mine.";
                if (a.Visits == 0) return late ? "A whole tray of buns left tonight. I’ll share them with the neighbours."
                    : "Still waiting for the first order. I’ve put the warm buns nearest the lift.";
                if (a.Visits >= 6) return $"We’ve had {a.Visits} orders today. I’m down to the little cups with the blue birds.";
                return alternate ? "One of our regulars buys two buns and leaves one for whoever’s next. I love seeing their face."
                    : $"We put a chessboard by the window at {a.Name}. One move per coffee. It’s been my turn for a week.";
            case RoomKind.Shop:
                if (a.Present == 0 && !late) return $"If anyone asks, I’m bringing the keys to {a.Name}. Don’t let them start a queue!";
                if (a.Visits == 0) return "No sales yet. I might put that clockwork bird back in the window. It always draws a crowd.";
                return alternate ? $"We’ve made {a.Sales} kr at the till today. Enough for a new roll of that lovely striped wrapping paper."
                    : $"Someone came into {a.Name} for a birthday present and left with two. Twins, apparently.";
            case RoomKind.Hotel:
                if (!ready) return "The beds need doing before I can welcome anyone. I’ve got the clean linen ready.";
                if (a.Visits == t.Beds) return "Every pillow has a head on it tonight. Even the spare key’s gone quiet.";
                return a.Visits == 0 ? "Fresh sheets, a sprig of pine and a little map of the quay. Now we wait for the first suitcase."
                    : "I always ask our guests which room feels like home. Nobody’s picked the same one twice.";
            case RoomKind.Library:
                if (a.Visits == 0) return "I left a detective story open by the window. Let’s see who’s first to turn the page.";
                return alternate ? "Someone’s been leaving little drawings in the returned books. I’ve started an exhibition."
                    : $"The reading chairs on floor {floor} are getting some use. I’m thinking of starting a book club.";
            default:
                if (a.Visits == 0) return "I could use a second pair of hands with the citrus trees. There’s tea in the flask.";
                return alternate ? "People come up for a little peace and end up swapping cuttings. We’re running out of pots."
                    : $"I’m saving a lemon from floor {floor} for the first neighbour who can tell me what to do with it.";
        }
    }
}
