using System;
using System.Collections.Generic;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using Floor.Simulation;

namespace Floor.Web;

internal record LinkText(int Id, string Name, string Label, string Detail, bool Active);
internal record CircleText(List<LinkText> Links, int Suggestion, string Name);
internal record LifeOption(string Kind, int Target, string Label, string Effect);
internal record LifeText(string Wish, string Hours, string Balance, List<LifeOption> Choices,
    bool Settled, int Pay, int Due, int Rent, int Costs, int Spent, int Support, int Change);

internal static partial class Player
{
    static CircleText Circle(Tower tower)
    {
        if (view.ActivePerson < 0) return null;
        var list = new List<LinkText>();
        foreach (var p in tower.People)
        {
            if (p.Id != view.ActivePerson) continue;
            foreach (var link in p.Links)
            {
                int id = link.Other(p.Id);
                string label = link.Kind switch
                {
                    Bond.Partner => "Partner",
                    Bond.Dispute => "At odds",
                    Bond.Friend => link.Strength >= 5 ? "Close friend" : "Friend",
                    _ => "Acquaintance"
                };
                string detail = link.Last switch
                {
                    Encounter.Lobby => "Crossed paths in the lobby",
                    Encounter.Queue => "Chatted in the lift queue",
                    Encounter.Office => "Shared a shift at the office",
                    Encounter.Library => "Met among the books",
                    Encounter.Cafe => "Caught up at the café",
                    Encounter.Help => "Helped each other with bills",
                    Encounter.Argument => "Disagreed about whose turn it was in the lift queue",
                    Encounter.Reconciliation => "Made up after an argument",
                    Encounter.Together => "Decided together to become partners",
                    Encounter.Introduction => "You introduced them",
                    _ => "Already knew each other"
                };
                string when = link.LastDay == 0 ? "" : $"Day {link.LastDay} · ";
                detail = when + detail + ".";
                if (link.Ended != 0)
                {
                    label = "Past connection";
                    detail += $" Left on day {link.Ended}.";
                }
                list.Add(new LinkText(id, Tower.NameFor(id), label, detail, link.Ended == 0));
            }
            var other = tower.Introduction(p.Id);
            return new CircleText(list, other?.Id ?? 0, other?.Name ?? "");
        }
        return null;
    }

    // Asked once when opening a profile's budget, never for every row or animation frame.
    [JSExport]
    public static string Life(int id)
    {
        Tower t = view.Tower;
        if (id != view.ActivePerson) return "";
        foreach (var p in t.People)
        {
            if (p.Id != id || p.Visitor) continue;
            var options = new List<LifeOption>();
            int balance = 0, members = 0;
            var others = new HashSet<int>();
            foreach (var other in t.People)
            {
                if (other.HouseholdId == p.HouseholdId)
                {
                    balance += other.Savings;
                    members++;
                }
                else if (p.Resident && other.HomeId == p.HomeId && others.Add(other.HouseholdId))
                    options.Add(new LifeOption("share", other.Id, "Share bills with " + other.Name,
                        "Help each other cover rent and essentials. Each person keeps their own savings."));
            }
            if (members > 1)
                options.Add(new LifeOption("share", 0, "Keep separate budgets", "Stay in this flat and cover your own bills."));
            if (p.Resident)
            {
                for (int work = 2; work < (t.Top + 1) * 2; work++)
                {
                    if (work == p.WorkId || t.Vacancies(work) < 1) continue;
                    RoomKind kind = t.KindAt(work / 2, work % 2);
                    string effect = kind == RoomKind.Office ? "Day shift with a lunch break." :
                        kind == RoomKind.Hotel ? "Housekeeping, 09:15–15:00." : "Counter shift, 06:35–20:10.";
                    options.Add(new LifeOption("job", work, "Work at the " + Tower.Label(kind).ToLowerInvariant() +
                        " on " + Tower.Address(work), effect + " Pay depends on time at work."));
                }
                if (p.WorkId != Person.Remote)
                    options.Add(new LifeOption("job", Person.Remote, "Work from home", "Work 08:00–17:00 with time for lunch."));
                if (p.WorkId != Person.Elsewhere)
                    options.Add(new LifeOption("job", Person.Elsewhere, "Work across the river", "Take the lift to the lobby each morning and come back after work."));
            }
            for (int home = 2; home < (t.Top + 1) * 2; home++)
            {
                Room r = t.RoomAt(home / 2, home % 2);
                if (home == p.HomeId || r.Kind != RoomKind.Home || t.Occupants(home) >= 4) continue;
                int share = (Tower.Rent(RoomKind.Home) + t.Occupants(home)) / (1 + t.Occupants(home));
                options.Add(new LifeOption("home", home, "Move to " + Tower.Address(home),
                    (r.Noise >= 12 ? "Noisy flat." : "Quiet flat.") + $" Up to {share} kr each per day at this occupancy. " +
                    "Keep the same work arrangements and start a separate budget."));
            }
            if (p.Resident)
                options.Add(new LifeOption("home", 0, "Move out of the tower", p.WorksHere ?
                    "Keep the job here and commute from across the river." :
                    "Leave the tower and appear under Past visitors and neighbours. This ends the tenancy."));
            string budget = members == 1 ? "Keeps a separate budget." : $"Household savings · {balance} kr between {members}.";
            var data = new LifeText(p.Wish, t.Shift(p), budget, options, p.Settled, p.LastPay, p.LastDue,
                p.LastRent, p.LastCosts, p.LastSpent, p.LastSupport, p.LastChange);
            return JsonSerializer.Serialize(data, WebJson.Default.LifeText);
        }
        return "";
    }
}
