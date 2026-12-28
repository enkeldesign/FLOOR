using System;

namespace Floor.Simulation
{
    public enum Letter { None, Transit, Roof, Neighbours }
    public enum TransitPlan { None, WideCars, Stairs }
    public enum RoofPlan { None, Glasshouse, Solar }
    public enum Gathering { None, Lanterns, Postcards }

    public sealed partial class Tower
    {
        public const int PostCard = 4;
        public TransitPlan Transit { get; private set; }
        public RoofPlan Roof { get; private set; }
        public Gathering Evening { get; private set; }
        public int EveningDay { get; private set; }
        public int EveningCount { get; private set; }
        public int StairTrips { get; private set; }
        public int FloorLimit => Transit == TransitPlan.None ? 8 : Roof == RoofPlan.None ? 10 : MaxFloor;
        public bool IsLit => Evening == Gathering.Lanterns && EveningDay == Day && Minute >= 1140 && Minute < 1320;
        private int permitDay, evenings;
        private bool Full
        {
            get
            {
                if (Top != FloorLimit) return false;
                for (int i = 2; i < (Top + 1) * 2; i++)
                    if (rooms[i].Kind == RoomKind.Empty) return false;
                return true;
            }
        }

        // Story triggers observe the world. Reading a letter never advances it.
        public Letter Mail
        {
            get
            {
                if (Full && Transit == TransitPlan.None) return Letter.Transit;
                if (Full && Roof == RoofPlan.None) return Letter.Roof;
                if (Transit != TransitPlan.None && Day >= permitDay + 2 && Day >= EveningDay + 4 &&
                    people.Exists(p => !p.Visitor && p.FriendId != 0)) return Letter.Neighbours;
                return Letter.None;
            }
        }

        private Person? Correspondent(Letter kind)
        {
            int n = people.Count;
            for (int i = 0; i < n; i++)
            {
                Person p = people[(i + evenings * 7) % n];
                if (!p.Visitor && (kind != Letter.Neighbours || p.FriendId != 0)) return p;
            }
            return null;
        }

        // The key changes when the speaker or either of the legal options changes.
        // Old actions and delayed narration cannot spend money on a different vote.
        public string LetterKey
        {
            get
            {
                Letter kind = Mail;
                if (kind == Letter.None) return "";
                var p = Correspondent(kind);
                return $"post-{(int)kind}-{p?.Id ?? 0}-{p?.FriendId ?? 0}-{permitDay}-{evenings}";
            }
        }

        public string PostStatus
        {
            get
            {
                if (Mail == Letter.Transit) return "Husposten har två förslag för plan 9 och 10.";
                if (Mail == Letter.Roof) return "Välj tak i Husposten och bygg vidare till plan 12.";
                if (Mail == Letter.Neighbours) return "Två vänner har lagt ett brev i Husposten.";
                if (EveningDay > Day || (EveningDay == Day && Minute < 1140))
                    return (Evening == Gathering.Lanterns ? "Lyktkväll" : "Vykortskväll") +
                        (EveningDay == Day ? " i dag" : " i morgon") + " kl. 19.00.";
                if (EveningDay == Day) return EveningReport;
                if (Top < 8 || Transit == TransitPlan.None) return "Fyll alla rum till och med plan 8 för att få första brevet.";
                if (Roof == RoofPlan.None) return "Fyll huset till plan 10 för att välja tak och bygga två plan till.";
                if (!Full) return "Bygg vidare till plan 12. Vänner i huset kan bjuda in till en kväll tillsammans.";
                return "Här får du brev när vännerna i huset har en ny idé.";
            }
        }

        private string EveningReport => Evening == Gathering.Lanterns
            ? $"Lyktkväll på Solkajen! {EveningCount} grannar fick ljus i sina fönster."
            : $"{EveningCount} handskrivna vykort hittade fram till vänner i huset.";

        private HouseCard LetterCard()
        {
            Letter kind = Mail;
            if (kind == Letter.None)
            {
                string detail = "";
                if (Roof == RoofPlan.Glasshouse) detail = "Orangeriet ger 5 extra trivselpoäng per dygn. ";
                if (Roof == RoofPlan.Solar) detail = "Soltaket ger upp till 64 kWh per dygn. ";
                return new HouseCard("Husposten", detail + PostStatus);
            }
            var p = Correspondent(kind);
            string author = p?.Name ?? "Husvärden";
            string id = LetterKey;
            if (kind == Letter.Transit)
            {
                string wait = LastPeak > 0 ? $"I går var längsta kön {LastPeak} min." : "Huset är fullt.";
                return new HouseCard("Två plan till", $"{author} · {wait} Hur ska vi ta oss till plan 9 och 10? Välj en lösning för hela huset.",
                    id+"-a", "Hissar +2 · 6 400 kr", id+"-b", "Trappor · 3 800 kr");
            }
            if (kind == Letter.Roof)
                return new HouseCard("Ovanför molnen", $"{author} · Plan 11 och 12 får ett nytt tak. Vill vi odla citrus eller fånga solen?",
                    id+"-a", "Orangeri · 8 000 kr", id+"-b", "Soltak · 9 600 kr");

            var friend = people.Find(other => other.Id == p!.FriendId);
            string since = p!.MetDay > 0 ? $" sedan dag {p.MetDay}" : "";
            string company = $"{p.Name} och {friend?.Name}, vänner{since}.";
            string wish = evenings % 3 == 0 ? "Ska vi lysa upp huset eller skicka vykort?"
                : evenings % 3 == 1 ? "Vi vill tacka alla som hållit oss sällskap i kön."
                : "Minns ni när vi möttes för första gången?";
            return new HouseCard("En kväll ihop", company + " ”" + wish + "”",
                id+"-a", "Lyktor · 1 400 kr", id+"-b", "Vykort · gratis");
        }

        public string LetterTerms(bool second)
        {
            switch (Mail)
            {
                case Letter.Transit: return second
                    ? "3 800 kr. Tre av fyra tar trappan upp till två plan. Övriga åker hiss. Öppnar plan 9 och 10. Valet är permanent."
                    : "6 400 kr. Varje hiss får två extra platser. Öppnar plan 9 och 10. Valet är permanent.";
                case Letter.Roof: return second
                    ? "9 600 kr. Spara upp till 64 kr per dygn med solceller. Öppnar plan 11 och 12. Valet är permanent."
                    : "8 000 kr. Odlingen ger boende och personal 5 extra trivselpoäng per dygn. Öppnar plan 11 och 12. Valet är permanent.";
                case Letter.Neighbours:
                    string when = Minute < 1140 ? "i dag" : "i morgon";
                    return second ? $"Gratis. Alla som har en vän får ett vykort och 6 trivselpoäng {when} kl. 19."
                        : $"1 400 kr. Lyktor tänds i fönstren {when} kl. 19. Boende och personal får 10 trivselpoäng.";
                default: return "";
            }
        }

        private string Reply(string action)
        {
            var card = LetterCard();
            var kind = Mail;
            if (kind == Letter.None || (action != card.Action && action != card.Alternative))
                return "Brevet gäller inte längre.";
            bool b = action == card.Alternative;
            int price = kind == Letter.Transit ? (b ? 3800 : 6400) :
                kind == Letter.Roof ? (b ? 9600 : 8000) : (b ? 0 : 1400);
            string error = price == 0 ? "" : CheckFunds(price);
            if (error != "") return error;
            var author = Correspondent(kind);
            Cash -= price;
            string result;
            if (kind == Letter.Neighbours)
            {
                Evening = b ? Gathering.Postcards : Gathering.Lanterns;
                EveningDay = Day + (Minute < 1140 ? 0 : 1);
                EveningCount = 0;
                evenings++;
                result = b ? "Vi skriver vykort till varandra." : "Vi tänder lyktor i fönstren.";
            }
            else
            {
                permitDay = Day;
                if (kind == Letter.Transit)
                {
                    Transit = b ? TransitPlan.Stairs : TransitPlan.WideCars;
                    result = b ? "Trapporna är klara. Bygg på plan 9!" : "Rymligare hissar! Bygg på plan 9.";
                }
                else
                {
                    Roof = b ? RoofPlan.Solar : RoofPlan.Glasshouse;
                    result = b ? "Soltaket är klart. Bygg på plan 11!" : "Citrus på taket! Bygg på plan 11.";
                }
            }
            author?.Remember(Day, result);
            Note(result);
            return "";
        }

        private void Gather()
        {
            if (Day != EveningDay || Minute != 1140) return;
            foreach (var p in people)
            {
                bool light = Evening == Gathering.Lanterns;
                if (light ? p.Visitor : p.FriendId == 0) continue;
                EveningCount++;
                p.Happiness = Math.Min(100, p.Happiness + (light ? 10 : 6));
                string entry = light ? "Vi tände lyktor längs hela kajen." :
                    $"Fick ett vykort från {NameFor(p.FriendId)}.";
                p.Remember(Day, entry);
            }
            Note(EveningReport);
            RefreshRents();
        }
    }
}
