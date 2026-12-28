namespace Floor.Simulation
{
    // V1–V3 saved rendered sentences, including the names of people who may
    // have moved away. Translate only these templates on import. Rebuilding
    // the text from today's tower would lose part of its history.
    internal static class LegacyText
    {
        private static readonly (string Original, string English)[] Phrases = {
            ("Dag ", "Day "),
            ("Har precis flyttat in på plan ", "Just moved in on floor "),
            ("Har hört talas om den nya adressen.", "Heard about the new place."),
            ("Har fått jobb på plan ", "Started work on floor "),
            ("Fick fönsterbord och nybakat till kaffet.", "Got a window seat and a warm bun with the coffee."),
            ("Hittade en present i butiken.", "Found a present in the shop."),
            ("Sparar slantarna till en annan dag.", "Saving up for another day."),
            ("Ingen vid disken ännu.", "Nobody at the counter yet."),
            ("Tar en paus bland citrusträden.", "Taking a break among the citrus trees."),
            ("Hör grannarna genom väggen igen.", "Can hear the neighbours through the wall again."),
            ("Äntligen hemma. Sätter på te.", "Home at last. Time to put the kettle on."),
            ("Har slagit sig ned vid sitt skrivbord.", "Settled in at the desk."),
            ("Har öppnat för dagens kunder.", "Opened up for the day."),
            ("Pendlar till ett jobb på andra sidan älven.", "Commutes to work across the river."),
            ("Fick vända om när lokalen stängde.", "Had to turn back when the place closed."),
            ("Tar trappan till lobbyn.", "Taking the stairs to the lobby."),
            ("Tar trappan till plan ", "Taking the stairs to floor "),
            ("Väntade ", "Waited "),
            (" minuter på hissen till plan ", " min for the lift to floor "),
            (" har väntat tolv minuter på hissen.", " has waited twelve minutes for the lift."),
            ("Började prata med ", "Started chatting to "),
            (" lär känna varandra i kön.", " got talking in the queue."),
            (" i kön.", " in the queue."),
            ("Träffade ", "Met "),
            (" i hisskön.", " in the lift queue."),
            ("Tog farväl av en vän som lämnade huset.", "Said goodbye to a friend who left the tower."),
            ("Blev presenterad för ", "The caretaker introduced me to "),
            (" av husvärden.", "."),
            ("Lärde känna ", "Got to know "),
            (" tack vare husvärden.", " thanks to the caretaker."),
            (" blev vänner.", " became friends."),

            ("Nya hissmotorer och plats för sex per korg.", "New motors fitted. Each lift now holds 6."),
            ("Nya hissmotorer och plats för ", "New motors fitted. Each lift now holds "),
            (" per korg.", "."),
            ("Hiss B är i drift.", "Lift B is running."),
            ("Hiss B kör express till plan 4 och uppåt.", "Lift B runs express to floor 4 and above."),
            ("Båda hissarna stannar på alla plan.", "Both lifts stop on every floor."),
            ("Ett kontor på plan ", "An office on floor "),
            (" blir hem åt tre grannar.", " is now home to three neighbours."),
            (" med hiss klar.", " and lift ready."),
            (" öppnar på plan ", " opens on floor "),
            (" avvecklas på plan ", " closed on floor "),
            (". Återfår ", ". Refund of "),
            ("Nattstyrningen slår till klockan 21.", "Night mode starts at 21:00."),
            ("Kontoren inför flex.", "Offices adopt flexible hours."),
            ("Kontoren återgår till gemensamma tider.", "Offices return to fixed hours."),
            ("Vi fick gehör på husmötet. Nu är väggarna isolerade.", "They listened at the meeting. We have soundproof walls now."),
            ("Grannarna på plan ", "The neighbours on floor "),
            (" fick ljudisolering.", " got soundproofing."),
            ("Bostad", "Home"),
            ("Kontor", "Office"),
            ("Butik", "Shop"),
            ("Kafé", "Café"),
            ("Vinterträdgård", "Winter garden"),

            ("Vi skriver vykort till varandra.", "We’re writing postcards to each other."),
            ("Vi tänder lyktor i fönstren.", "We’re putting lanterns in the windows."),
            ("Trapporna är klara. Bygg på plan 9!", "The stairs are ready. Build on floor 9!"),
            ("Rymligare hissar! Bygg på plan 9.", "Bigger lifts! Build on floor 9."),
            ("Soltaket är klart. Bygg på plan 11!", "Solar roof ready. Build on floor 11!"),
            ("Citrus på taket! Bygg på plan 11.", "Citrus trees on the roof! Build on floor 11."),
            ("Vi tände lyktor längs hela kajen.", "We lit lanterns all along the quay."),
            ("Fick ett vykort från ", "Got a postcard from "),
            ("Lyktkväll på Solkajen! ", "Lantern night at Solkajen! "),
            (" grannar fick ljus i sina fönster.", " neighbours lit up their windows."),
            (" handskrivna vykort hittade fram till vänner i huset.", " handwritten postcards reached friends in the tower."),
            ("Dagens netto ", "Daily net "),
            (" kr. Medelkö ", " kr. Average wait "),
            ("Tornet får ", "The tower earned "),
            (" stjärnor!", " stars!"),
            ("Den längsta hisskön kostade en granne ", "One neighbour waited "),
            (" minuter.", " minutes for a lift."),
            ("Dörrklockan ringde ", "The shop and café doorbells rang "),
            (" gånger hos husets handlare.", " times."),
            ("Än står brevlådorna tomma.", "The letterboxes are still empty."),
            ("På ett dygn blev det ", "The lifts made "),
            (" hissresor.", " trips today."),
            (" Netto ", " Net "),
            (" kr. Energi ", " kr. Energy "),
            (" och ", " and ")
        };

        internal static string Translate(string text)
        {
            foreach (var phrase in Phrases) text = text.Replace(phrase.Original, phrase.English);
            return text;
        }
    }
}
