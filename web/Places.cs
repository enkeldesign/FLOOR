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
        if (view.ActiveTab != 2 && !view.ShowingOverview) return entries;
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
        var room = t.RoomAt(floor, a.Addresses[0] % 2);
        bool late = t.Minute >= 1210;
        bool alternate = (t.Day + a.Sign) % 2 == 0;
        switch (a.Kind)
        {
            case RoomKind.Office:
                if (a.Addresses.Count == 2)
                    return a.Present == 0 ? $"Last one out of {a.Name} has to check both wings. Guess who’s got the keys?"
                        : $"We’ve taken both sides of floor {floor}. We still meet by the lift to swap the good pencils.";
                if (a.Happiness < 60 && (t.Day + a.Sign) % 4 == 0) return "I asked what would make Mondays better. Nearly everyone drew a faster lift.";
                if ((t.TrialShifts || t.Flex) && (t.Day + a.Sign) % 4 == 1) return $"At {a.Name} we start at different times now. I’ve moved the team breakfast to lunch.";
                return room.Trade switch
                {
                    "Architects" => $"I made a model of floor {floor}. Someone’s added a diving board on the river side.",
                    "Press" => "We’re printing recipes from the tower. I’ve got seven different versions of the same bun.",
                    "Design" => "We tried a new sign on the door. By lunch we’d had three people asking for haircuts.",
                    "Films" => "We need an extra for a scene in the lift. All you have to do is miss your floor.",
                    "Studio" => "Our life drawing group meets tonight. The model’s a neighbour’s cat, if it turns up.",
                    "Shipping" => $"I can get a parcel across the sea. Getting it to floor {floor} at rush hour is another matter.",
                    "Maps" => "We’re mapping shortcuts along the quay. One ends at a very good place to sit and eat chips.",
                    _ => $"Listen out for the lift bell tonight. We’ve recorded it for the news jingle at {a.Name}."
                };
            case RoomKind.Cafe:
                if (a.Present == 0 && !late) return "You’ll know we’re open when you hear the grinder. The first cup is mine.";
                if (a.Visits == 0) return late ? "A whole tray of buns left tonight. I’ll share them with the neighbours."
                    : "Still waiting for the first order. I’ve put the warm buns nearest the lift.";
                if (a.Visits >= 6) return room.Style < 2
                    ? $"We’ve had {a.Visits} orders today. I’m down to the little cups with the blue birds."
                    : $"After {a.Visits} orders I’ve finally got the hang of drawing a heart in the foam. The first one looked like a turnip.";
                return alternate ? "One of our regulars buys two buns and leaves one for whoever’s next. I love seeing their face."
                    : $"We put a chessboard by the window at {a.Name}. One move per coffee. It’s been my turn for a week.";
            case RoomKind.Shop:
                if (a.Present == 0 && !late) return $"If anyone asks, I’m bringing the keys to {a.Name}. Don’t let them start a queue!";
                if (a.Visits == 0) return "No sales yet. I might put that clockwork bird back in the window. It always draws a crowd.";
                return room.Style switch
                {
                    1 => "A neighbour bought flowers for a secret admirer. I got the job of sneaking them upstairs.",
                    2 => $"Someone came into {a.Name} for a birthday present and left with two. Twins, apparently.",
                    3 => "People keep bringing back the blue bottles with little ships inside. I’ve started a fleet.",
                    _ => $"We’ve made {a.Sales} kr at the till today. Enough for a new roll of that lovely striped wrapping paper."
                };
            case RoomKind.Hotel:
                if (!ready) return "The beds need doing before I can welcome anyone. I’ve got the clean linen ready.";
                if (a.Visits == t.Beds) return "Every pillow has a head on it tonight. Even the spare key’s gone quiet.";
                if (t.Minute >= 1320) return a.Visits == 0
                    ? "The last ferry’s in. I didn’t hand out a single key tonight."
                    : $"I’ve still got {t.Beds - a.Visits} keys on the hook. I’ll leave the clean sheets for tomorrow.";
                if (t.Minute < 960 && t.HotelMarket.Guests < t.HotelMarket.Capacity)
                    return "I rang the other hotels. Between us we’ve got more beds than people coming over on the ferries.";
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
