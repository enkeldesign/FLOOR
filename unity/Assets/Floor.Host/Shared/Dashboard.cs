using System;
using Floor.Simulation;

namespace Floor.Host
{
    public sealed partial class GameView
    {
        const int Ink = 0x20363D, Ink2 = 0x345057, Gold = 0xFFBD6D, Paper = 0xFFF9E9;
        const int Cream = 0xF5ECD8, Dark = 0x1B2F3A, Soft = 0x555D56, Rust = 0xA74829, Pine = 0x13604F;
        const int White = 0xFFFFFF, Fog = 0xC6DCD6;

        void R(float x, float y, float w, float h, int color, float r = 0, float a = 1)
        {
            if (w > 0 && h > 0 && a > 0) surface.Rect(x * scale, y * scale, w * scale, h * scale, color, a, r * scale);
        }
        void O(float x, float y, float w, float h, int color, float a = 1)
        {
            if (w > 0 && h > 0 && a > 0) surface.Oval(x * scale, y * scale, w * scale, h * scale, color, a);
        }
        void Dot(float x, float y, float r, int color, float a = 1) => O(x-r,y-r,r*2,r*2,color,a);
        void L(float x, float y, float x2, float y2, float size, int color, float a = 1)
            => surface.Line(x*scale,y*scale,x2*scale,y2*scale,size*scale,color,a);
        void T(string text, float x, float y, float size, int color = Ink, bool bold = false, int anchor = -1)
            => surface.Text(text,x*scale,y*scale,size*scale,color,bold,anchor);
        void Center(string s,float x,float y,float size,int color=Ink,bool bold=true) => T(s,x,y,size,color,bold,0);
        // Keep snippets readable with different fallback fonts on the web and in Unity.
        void Wrap(string s, float x, float y, float w, float size, int rows = 2, int c = Soft, bool center = false)
        {
            int length = Math.Max(10, (int)(w / (size * .56f)));
            for (int i = 0; i < rows && s.Length > 0; i++)
            {
                string line = s;
                if (line.Length > length)
                {
                    int splitAt = s.LastIndexOf(' ', length);
                    if (splitAt < 1) splitAt = length;
                    line = s.Substring(0, splitAt) + (i == rows-1 ? "…" : "");
                }
                T(line, x, y + size * 1.24f * i, size, c, false, center ? 0 : -1);
                s = s.Substring(Math.Min(s.Length,line.Length)).TrimStart();
            }
        }

        void Chevron(float x, float y, int dx, int dy, int c)
        {
            L(x - dx * 3 - dy * 6,y - dy * 3 - dx * 6,x + dx * 3,y + dy * 3,2.4f,c);
            L(x + dx * 3,y + dy * 3,x - dx * 3 + dy * 6,y - dy * 3 + dx * 6,2.4f,c);
        }
        void Star(float x, float y, float size, int c)
        {
            for (int i=0; i<5; i++)
            {
                double a = Math.PI * (.4 * i - .5);
                L(x,y,x+(float)Math.Cos(a)*size,y+(float)Math.Sin(a)*size, size * .5f,c);
            }
            Dot(x,y,size*.6f,c);
        }
        void Navigation()
        {
            if (Tower.Top < 0) return;
            if (Tower.CityVisit && !(tab == 4 && card == Tower.CityCard) && !restart)
            {
                R(8,stageTop+8,151,35,Dark,12);
                Dot(24,stageTop+25,5,Gold);
                T(Tower.VisitorTitle,36,stageTop+25,14,Paper,true);
                Chevron(145,stageTop+25,1,0,Gold);
                Target("city",Tower.VisitorTitle + " in the lobby. Review invitation",6,stageTop+3,156,45);
            }
            bool canScroll = maxScroll >= 1;
            float x = stageW - 45, y = stageTop + (stageH - (canScroll ? 139 : 44)) * .5f;
            R(x+1,y,40,42,FitTower ? Gold : Dark,13,.98f);
            Center(FitTower ? "+" : "Fit", x+21, y+21, FitTower ? 22 : 14, FitTower ? Dark : White);
            Target("fit",FitTower ? "Zoom in to detailed view" : "Fit whole tower",x,y,45,44,FitTower);
            if (!canScroll) return;
            y += 49;
            R(x+2, y, 35, 90, Dark, 15, .95f);
            Chevron(x+19,y+23,0,-1,scroll >= maxScroll-1 ? 0x85A09D : White);
            Chevron(x+19,y+67,0,1,scroll <= 1 ? 0x85A09D : White);
            R(x+10,y+44,19,1,Ink2);
            Target("up","Show higher floors",x,y,43,45);
            Target("down","Show lower floors",x,y+45,43,45);
        }
        void Toast()
        {
            float w = Math.Min(380,stageW - 20);
            int rows = toast.Length > (int)((w-20)/7.28f) ? 2 : 1;
            float y = stageTop + stageH - (rows==2 ? 52 : 42);
            R((stageW-w)/2, y, w, rows == 2 ? 44 : 33, Dark, 13, .97f);
            Wrap(toast,stageW/2,y+(rows==2?14:16.5f),w-20,13,rows,White,true);
        }

        void Dashboard()
        {
            float x = panelX, w = panelW;
            if (split) R(x-6,0,6,H,Ink,0,.12f);
            R(x,0,w,head,Dark);
            if (CanManage)
            {
                R(x+7,5,w-220,44,Ink2,10);
                T("My towers",x+16,17,12,Gold,true);
                Chevron(x+w-229,17,0,1,Gold);
                T(SignName,x+16,35,SignName.Length >= 9 ? 13 : 15,Paper,true);
                Target("towers","My towers · " + Tower.Name,x+7,5,w-220,44);
            }
            else
            {
                Logo(x+17,13);
                T("FLOOR",x+56,19,15,Paper,true);
                T("STORIES",x+56,36,15,Paper,true);
            }
            if (ShowAccess)
            {
                float ax = x + w - 188;
                for (int i = 0; i < 3; i++)
                {
                    Dot(ax-9,21+i*6,1.4f,Fog);
                    R(ax-4,20+i*6,14,2,Fog,1);
                }
                Target("access","Text view and keyboard help",ax-22,5,44,44);
            }
            T("Day " + Tower.Day,x+w-138,17,12,Fog,false,0);
            Center(Clock(Tower.Minute),x+w-138,35,17,Paper);
            R(x+w-104,6,42,42,Ink2,12);
            if (Paused)
            {
                for (int i = 0; i < 12; i++)
                    R(x+w-88+i,19+i*.66f,1.25f,16-1.32f*i,Paper);
            }
            else
            {
                R(x+w-89,19,4,16,Paper,1);
                R(x+w-81,19,4,16,Paper,1);
            }
            Target("pause", Paused ? "Resume" : "Pause", x+w-105,4,44,46);
            R(x+w-57,6,44,42,Gold,12);
            Center(Rates[speed] + "×", x+w-35,27,16,Dark);
            Target("speed", "Speed " + Rates[speed] + "×. Change speed", x+w-58,4,48,46);
            R(x,54,w,head-54,Ink);
            float my=(54+head)*.5f;
            float a = x+17, b=x+w*.43f, c=x+w*.73f;
            T("Cash",a,my-10,12,Fog);
            T(Num(Tower.Cash)+" kr",a,my+9,Tower.Cash>999999 ? 15 : 17,Tower.Cash<0 ? 0xFFB7A1 : Paper,true);
            T("Lift queue",b,my-10,12,Fog);
            T(Tower.Waiting+" waiting",b,my+9,16,Tower.Waiting>3?Gold:Paper,true);
            T(ShowAccess ? "Overview" : "Rating",c,my-10,12,Fog);
            if (ShowAccess && !restart)
            {
                Chevron(c+67,my-10,1,0,Gold);
                Target("tab-stats","Tower overview · " + Tower.Stars + " out of 5 stars",x+w*.7f,54,w*.3f,head-54);
            }
            for (int i=0;i<5;i++) Star(c+6+i*15,my+9,5.25f,i<Tower.Stars ? Gold:0x68817E);
            Target("tab-cash","Cash " + Num(Tower.Cash) + " kronor. View finances",x,54,w*.4f,head-54);
            Target("tab-lifts","Lift queue. " + Tower.Waiting + " waiting. View lifts",x+w*.4f,54,w*.3f,head-54);
            R(x,panelY,w,H-panelY,Paper);
            float tw = w/Titles.Length;
            if (!restart)
            {
                R(x,panelY,w,48,Cream);
                for (int i=0;i<Titles.Length;i++)
                {
                    float leftX=x+i*tw, cx=leftX+tw/2;
                    if (i==tab)
                    {
                        R(leftX,panelY,tw,48,Paper);
                        R(leftX+4,panelY,tw-8,4,Pine,2);
                    }
                    int ink=i==tab?Pine:Soft;
                    PanelIcon(i,cx,panelY+17,ink);
                    Center(Titles[i],cx,panelY+36,13,ink);
                    if (i==4 && Tower.Mail != Letter.None)
                    {
                        R(cx+8,panelY+6,17,12,Rust,2);
                        L(cx+10,panelY+8,cx+16.5f,panelY+13,1.3f,Paper);
                        L(cx+16.5f,panelY+13,cx+23,panelY+8,1.3f,Paper);
                    }
                    else if (i==4 && Tower.Pending)
                    { Dot(cx+14,panelY+13,8,Rust); Center("!",cx+14,panelY+13,12,White); }
                    else if (i==4 && Tower.RecommendedCard!=0) Dot(cx+15,panelY+13,4,Rust);
                    Target("tab-"+i,Titles[i],leftX,panelY,tw,48,i==tab);
                }
            }
            float px = x + 15, py = panelY + 48, pw = w - 30, ph = body - 48;
            if (restart)
            {
                T("Start over?",px,py,22,Dark,true);
                Wrap(IsDemo ? "Start your visit again on an empty plot?" : "Starting over replaces your saved tower with an empty plot.",px,py+34,pw,15);
                Button("cancel","Keep tower",px,py+88,pw/2-4,48);
                Button("confirm","Start over",px+pw/2+4,py+88,pw/2-4,48,Rust,White);
            }
            else if (Tower.Top < 0 && tab < 3 && !(ShowAccess && tab == 2))
            {
                T(tab == 0 ? "A plot by the river" : tab == 1 ? "First lift included" : "All quiet for now",px,py+27,23,Dark,true);
                string desc = tab == 0 ? "Build a lobby with a lift. Then choose what goes on each floor." :
                    tab == 1 ? "Build the lobby first. You can then speed up the lift and open a second shaft." :
                    "People move in as you build. Follow their day from their very first lift ride.";
                Wrap(desc,px,py+58,pw,15,3);
                Button("lobby","Build lobby   ·   "+Num(Tower.Price(RoomKind.Lobby))+" kr",px,py+ph-68,pw,54,Pine,White);
            }
            else if (ShowAccess && tab == 4 && ShowingOverview)
                Target("tower-summary","Overview",x,py,w,ph,true);
            else if (tab==0) BuildPanel(px,py,pw,ph);
            else if (tab==1) LiftPanel(px,py,pw,ph);
            else if (tab==2) PersonPanel(px,py,pw,ph);
            else if (tab==3) MoneyPanel(px,py,pw,ph);
            else if (tab==5) PlanPanel(px,py,pw,ph);
            else
            {
                var page = ActiveCard;
                Picker(px,py,pw,page.Title,"tower page");
                Wrap(page.Text,px,py+64,pw,14,4,Ink);
                if (page.Alternative != "")
                {
                    bool ask = CanNarrate && DirectorScene;
                    float half = (pw - (ask ? 94 : 8)) * .5f;
                    if (ask) Button("voice","Debate",px+pw-80,py+ph-58,80,46,Gold,Dark);
                    void Vote(string id, string label, float x0, bool primary)
                    {
                        float sy = py+ph-58;
                        R(x0,sy,half,46,primary ? Pine : Cream,10);
                        Center(label,x0+half/2,sy+23,half<130?12:half<165?13:14,primary ? White : Dark);
                        Target(id,label,x0,sy,half,46);
                    }
                    Vote(page.Action,page.Label,px,false);
                    Vote(page.Alternative,page.OtherLabel,px+half+8,reply!="");
                }
                else if (card == Tower.PostCard && slot >= 2 && Tower.Transit != TransitPlan.None)
                    Button("build-menu","Back to building",px,py+ph-58,pw,46,Pine,White);
                else if (page.Action != "")
                    Button("decide-"+page.Action,page.Label,px,py+ph-58,pw,46,Pine,White);
                else Center((card+1)+" of "+Tower.CardCount,px+pw/2,py+ph-26,13,Soft,false);
            }

            if (split && H > py + ph + 82)
            {
                float y = py+ph+16;
                R(px,y,pw,1,0xD4CAB4);
                T("Around the tower",px,y+26,15,Dark,true);
                Wrap(Tower.Hint,px,y+51,pw,14,3);
                y += 118;
                foreach(string entry in Tower.Journal)
                {
                    if (y + 60 > H) break;
                    Dot(px+5,y,3,Rust);
                    Wrap(entry,px+18,y,pw-18,13,3);
                    y += 60;
                }
            }
        }

        void Logo(float x,float y)
        {
            R(x,y+11,8,19,Gold,1);
            R(x+10,y,10,30,Gold,1);
            R(x+22,y+6,7,24,Gold,1);
            for (int i=0;i<3;i++) R(x+13,y+5+i*7,4,4,Ink,.5f);
            R(x+3,y+15,3,4,Ink);
            R(x+24,y+12,3,4,Ink);
        }
        void PanelIcon(int id, float x, float y, int c)
        {
            if (id==0)
            {
                L(x-7,y,x+7,y,2.2f,c); L(x,y-7,x,y+7,2.2f,c);
            }
            else if(id==5)
            {
                L(x-7,y+6,x+7,y-6,2,c); L(x-7,y-6,x-7,y+6,2,c);
                Dot(x-7,y-6,3,c); Dot(x+7,y-6,3,c); Dot(x-7,y+6,3,c);
            }
            else if(id==1)
            {
                Chevron(x,y-5,0,-1,c); Chevron(x,y+5,0,1,c);
            }
            else if(id==2)
            {
                Dot(x,y-4,4,c); R(x-7,y+1,14,7,c,3);
            }
            else if (id==4)
            {
                R(x-8,y-7,16,14,c,2);
                for (int i=0;i<3;i++) R(x-5,y-4+i*3.5f,i==2?7:10,1.5f,Paper);
            }
            else
            {
                for (int i=0;i<3;i++) R(x-7+i*6,y+1-4*i,4,7+i*4,c,1);
            }
        }

        void Button(string id, string label, float x, float y, float w, float h, int bg=Cream, int fg=Dark)
        {
            R(x,y,w,h,bg,11);
            Center(label,x+w/2,y+h/2,15,fg);
            Target(id,label,x,y,w,h);
        }
        void Picker(float x,float y,float w,string heading,string element)
        {
            R(x,y+4,44,40,Cream,10); R(x+w-44,y+4,44,40,Cream,10);
            Chevron(x+22,y+24,-1,0,Ink); Chevron(x+w-22,y+24,1,0,Ink);
            Center(heading,x+w/2,y+24,17,Ink);
            Target("prev","Previous "+element,x,y,44,48);
            Target("next","Next "+element,x+w-44,y,44,48);
        }

        string ClosureWarning()
        {
            var kind = Tower.KindAt(room / 2, room % 2);
            string effect = kind == RoomKind.Home ? "Tenants move out. " :
                Tower.Rent(kind) > 0 || kind == RoomKind.Hotel ? "Staff lose their jobs. " : "";
            return effect + "You’ll lose today’s income and get half the build cost back.";
        }

        void BuildPanel(float x,float y,float w,float h)
        {
            if (room >= 2)
            {
                Room r = Tower.RoomAt(room/2,room%2);
                if (ShowAccess && r.Sign != 0 && !retiring)
                {
                    float width = w-103;
                    R(x,y+3,width,42,Cream,10);
                    Badge(r.Sign,x+19,y+24,1.26f);
                    T(r.PlaceName,x+38,y+24,r.PlaceName.Length>16 ? 13 : 15,Pine,true);
                    Chevron(x+width-12,y+24,1,0,Pine);
                    Target("place-"+r.Sign,r.PlaceName+" · View "+Tower.Label(r.Kind).ToLowerInvariant(),x,y+2,width,44);
                }
                else T(Tower.Label(r.Kind),x,y+23,20,Dark,true);
                T(Plan(room),x+w,y+23,13,Soft,false,1);
                if (retiring)
                {
                    Wrap("Remove this room? " + ClosureWarning(),x,y+58,w,14,4);
                    Button("back","Cancel",x,y+h-62,100,48);
                    Button("confirm-remove","Remove · +"+Num(Tower.Price(r.Kind)/2)+" kr",x+108,y+h-62,w-108,48,Rust,White);
                    return;
                }
                T("Income today",x,y+58,14); T(Num(r.Revenue)+" kr",x+w,y+58,15,Pine,true,1);
                if (ShowAccess && (Tower.Rent(r.Kind)>0 || r.Kind==RoomKind.Hotel))
                {
                    string detail = r.Kind == RoomKind.Home ? Tower.Occupants(room) + " of 4 places taken" :
                        r.Kind == RoomKind.Office ? (Tower.Vacancies(room) == 1 ? "1 free desk" : Tower.Vacancies(room) + " free desks") :
                        r.Kind == RoomKind.Hotel ? (r.Ready ? r.Visits + " of " + Tower.Beds + " stays" : "Housekeeping due") :
                        r.Visits + " visits today";
                    T((r.Sign == 0 ? "" : Tower.Label(r.Kind) + " · ") + "Upkeep " + Num(r.Cost) + " kr",x,y+76,13,Soft);
                    Button("room-people", "People here · " + detail, x,y+84,w,44);
                }
                else
                {
                    T("Daily upkeep",x,y+80,14); T(Num(r.Cost)+" kr",x+w,y+80,15,Ink,true,1);
                    T(r.Kind == RoomKind.Hotel ? "Check-ins today" : "Visits today",x,y+102,14);
                    T(r.Visits.ToString(),x+w,y+102,15,Ink,true,1);
                }
                Button("back","Back",x,y+h-62,79,48);
                if (r.Kind==RoomKind.Office)
                    Button("convert","Home · "+Num(Tower.ConversionPrice)+" kr",x+85,y+h-62,w-169,48,Pine,White);
                Button("remove","Remove",x+w-78,y+h-62,78,48,Cream,Rust);
                return;
            }
            if (slot < 2)
            {
                T(Tower.Mail != Letter.None ? "You have mail" : "Tower full",x,y+27,22,Ink,true);
                Wrap(Tower.PostStatus,x,y+58,w,15,3);
                Button("post",Tower.Mail != Letter.None ? "Open tower mail" : "View tower mail",x,y+h-62,w,48,Pine,White);
                return;
            }
            Picker(x,y,w,Plan(slot),"vacant room");
            bool more = Tower.Learned(PlanKind.Hotel) || Tower.Learned(PlanKind.Library);
            if (catalogue && more)
            {
                QuayCatalogue(x,y,w,h);
                return;
            }
            const int count = 5;
            float by = y + 53, bh = Clamp(h-(more?110:99),76,108), bw = (w-(count-1)*5)/count;
            for (int i=0;i<count;i++)
            {
                RoomKind kind = (RoomKind)(i+2);
                float bx = x + i * (bw+5), cx=bx+bw/2;
                R(bx,by,bw,bh,Cream,9);
                TileIcon((int)kind-2,cx,by+(bh-40)/2);
                string label = kind==RoomKind.Garden?"Garden":Tower.Label(kind);
                int price=Tower.Price(kind);
                Center(label,cx,by+bh-32,bw<62?13:14);
                Center(Num(price),cx,by+bh-14,13,price<=Tower.Cash?Pine:Rust);
                Target("build-"+(int)kind,"Build "+Tower.Label(kind)+", "+price+" kronor. "+Plan(slot),bx,by,bw,bh);
            }
            if (more) Button("catalogue","Hotel & library",x,y+h-51,w,43,Ink2,White);
            else Wrap(Tower.Hint,x,by+bh+15,w,13,2);
        }

        void QuayCatalogue(float x, float y, float w, float h)
        {
            var market = Tower.HotelMarket;
            bool closed = Tower.Minute >= Tower.LastFerry;
            string tonight = closed ? "Last ferry gone" : "Tonight · " + HotelForecast.Travellers(market.Guests);
            Center(tonight + " · " + market.Capacity + " beds in tower",x+w/2,y+60,14,Ink);
            Center("Tomorrow · " + market.NextEvent + " · " + HotelForecast.Travellers(market.Tomorrow),
                x+w/2,y+78,13,Soft,false);
            float width = (w-6)/2, height = h-147, top = y+90;
            for (int i=0;i<2;i++)
            {
                bool hotel = i == 0;
                var kind = hotel ? RoomKind.Hotel : RoomKind.Library;
                int price = Tower.Price(kind);
                float left = x+i*(width+6), middle = top+height/2;
                R(left,top,width,height,Cream,9);
                TileIcon((int)kind-2,left+22,middle);
                T(hotel ? "Hotel · +" + Tower.Beds + " beds" : "Library",left+43,middle-9,13,Ink,true);
                if (!Tower.Learned(hotel ? PlanKind.Hotel : PlanKind.Library))
                {
                    T("See Plans",left+43,middle+9,13,Soft);
                    Target("tab-plans","Unlock "+Tower.Label(kind)+" in Plans",left,top,width,height);
                    continue;
                }
                T(Num(price)+" · "+Tower.Upkeep(kind)+"/day",left+43,middle+9,13,price<=Tower.Cash?Pine:Rust);
                string details = hotel ? ", " + Tower.Beds + " new beds" : "";
                Target("build-"+(int)kind,"Build "+Tower.Label(kind)+details+", "+price+" kronor, "+
                    Tower.Upkeep(kind)+" daily. "+Plan(slot),left,top,width,height);
            }
            Button("catalogue","Standard rooms",x,y+h-51,w,43,Ink2,White);
        }

        void TileIcon(int id,float x,float y)
        {
            int c = id==0?Rust:id==1?Ink2:id==2?Pine:id==3?0x94532F:0x4D7444;
            if (id==0)
            {
                R(x-10,y-2,20,13,c,2);
                L(x-12,y-2,x,y-11,4,c); L(x,y-11,x+12,y-2,4,c);
                R(x-3,y+3,6,8,Cream,1);
            }
            else if (id==1)
            {
                R(x-10,y-12,16,23,c,1); R(x+6,y-2,5,13,c,1);
                for (int i=0;i<6;i++) R(x-7+6*(i%2),y-9+6*(i/2),3,3,Cream);
            }
            else if (id==2)
            {
                R(x-11,y-6,22,16,c,1); R(x-8,y+1,10,7,Cream); R(x+5,y+1,4,9,Cream);
                for (int i=0;i<5;i++) R(x-12.5f+i*5,y-10,5,10,i%2==0?0xC16C39:Gold,2);
            }
            else if (id==3)
            {
                Dot(x+7,y+1,6,c); Dot(x+7,y+1,3,Cream);
                R(x-11,y-4,17,12,c,4); R(x-12,y+9,22,2,c,1);
                L(x-5,y-8,x-3,y-12,2,c); L(x,y-8,x+2,y-12,2,c);
            }
            else if (id==5)
            {
                R(x-13,y-8,3,18,Ink,1); R(x-10,y-1,24,8,Rust,2);
                R(x+11,y+3,3,7,Ink,1); R(x-9,y-5,8,4,Pine,2);
                Dot(x+7,y-9,5,0xDFA334);
            }
            else if (id==6)
            {
                for (int i=0;i<4;i++) R(x-11+i*6,y-9+i%2*4,5,18-i%2*4,i%2==0?Pine:Rust,1);
                R(x-14,y+9,28,3,Ink,1);
            }
            else
            {
                R(x-2,y-3,4,14,0x76513A); Dot(x-4,y-2,7,c); Dot(x+4,y-2,7,c); Dot(x,y-7,6,c);
            }
        }

        void LiftPanel(float x,float y,float w,float h)
        {
            T(Tower.Waiting+" waiting",x,y+21,18,Ink,true);
            T("Avg "+Tower.MeanWait+" min   ·   "+Tower.Capacity+" places",x+w,y+21,13,Soft,false,1);
            float bh = (h-55)/3;
            void Choice(int i,string id,string label,string detail,string price,bool active)
            {
                float sy = y+40+bh*i;
                R(x,sy,w,bh-4,active ? 0xDCEAD6 : Cream,9);
                T(label,x+12,sy+bh*.30f,14,Ink,true);
                T(detail,x+12,sy+bh*.67f,12,Soft);
                T(price,x+w-12,sy+bh*.47f,14,Pine,true,1);
                if (id!="") Target(id,label+". "+detail+". "+price,x,sy,w,bh);
            }
            Choice(0,Tower.Upgraded?"":"upgrade","Faster lifts",Tower.Transit==TransitPlan.Stairs ? Tower.StairTrips+" stair trips today" : "Twice as fast, 3 more places",Tower.Upgraded?"Done":Num(Tower.UpgradePrice)+" kr",Tower.Upgraded);
            bool second=Tower.Lifts.Count>1;
            Choice(1,second?"":"lift","Lift B","Open the second shaft",second?"Done":Num(Tower.LiftPrice)+" kr",second);
            Choice(2,"express","Express zones",Tower.SkyLobby ? "Floor "+Tower.Junction+" · "+Tower.Transfers+" changes today" : "A serves 1–"+(Tower.Junction-1)+", B serves "+Tower.Junction+"–"+Tower.FloorLimit,Tower.Express?"Turn off":"Turn on",Tower.Express);
        }

        static string Does(Activity a) => a switch
        {
            Activity.Sleeping=>"Staying overnight", Activity.Stairs=>"On the stairs", Activity.Away=>"Out in town", Activity.Walking=>"On the way", Activity.Riding=>"In the lift",
            Activity.Waiting=>"Waiting for a lift", Activity.Shopping=>"Shopping", Activity.Working=>"Working",
            Activity.Eating=>"Coffee break", Activity.Home=>"At home", _=>"Taking a break"
        };

        void PersonPanel(float x,float y,float w,float h)
        {
            if (Tower.People.Count==0)
            {
                if (ShowAccess)
                {
                    Target("former","Former neighbours",x,y,w,44);
                    return;
                }
                T("No one’s moved in yet",x,y+29,20,Dark,true);
                Wrap("Build your first room. Tap someone in the tower to follow their day.",x,y+66,w,15,3); return;
            }
            var p=Tower.People[person];
            if (!ShowAccess) Picker(x,y,w,p.Name,"person");
            if (Talking != null)
            {
                Wrap(ConversationText,x,y+61,w,14,4,Ink);
                float bottom = y+h-56;
                Button("talk-back",connections ? "Back" : "End chat",x,bottom,92,44);
                if (connections)
                {
                    if (Talking.Other != null)
                        Button(TalkAction,Talking.CanIntroduce ? "Introduce them" : "Visit friend",x+100,bottom,w-100,44,Pine,White);
                }
                else
                {
                    float extra = CanNarrate ? 98 : 0;
                    Button("connections","Neighbours",x+100,bottom,w-100-extra,44,Pine,White);
                    if (CanNarrate) Button("voice","Ask more",x+w-90,bottom,90,44,Gold,Dark);
                }
                return;
            }
            T(memory<0?Does(p.State):"Memory "+(memory+1)+" of "+p.Memories.Count,x,y+60,15,Pine,true);
            T("Happiness "+p.Happiness+"%",x+w,y+60,14,Ink,true,1);
            Wrap(memory<0?p.Story:MemoryText,x,y+83,w,14,2);
            T((p.Visitor?"Visitor":Tower.Label(p.Role))+" · "+Plan(p.Floor*2+p.Wing),x,y+h-78,13,Soft);
            T(Num(p.Savings)+" kr",x+w,y+h-78,13,Soft,false,1);
            float half = (w-8)/2;
            if (p.Memories.Count>0)
                Button("memory",memory<0?"Memories":memory+1==p.Memories.Count?"Present day":"Next memory",x,y+h-56,half,44);
            Button("talk","Talk",x+(p.Memories.Count>0?half+8:0),y+h-56,p.Memories.Count>0?half:w,44,Pine,White);
        }

        void MoneyPanel(float x,float y,float w,float h)
        {
            T("Today",x,y+22,18,Ink,true);
            T("Net "+Signed(Tower.DailyIncome-Tower.DailyCosts)+" kr",x+w,y+22,16,Pine,true,1);
            T("Rent and sales",x,y+54,14); T(Num(Tower.DailyIncome)+" kr",x+w,y+54,14,Ink,true,1);
            T("Upkeep and lifts",x,y+77,14); T(Num(Tower.DailyCosts)+" kr",x+w,y+77,14,Ink,true,1);
            T("Yesterday’s net",x,y+100,14); T(Tower.Day==1?"–":Signed(Tower.LastNet)+" kr",x+w,y+100,14,Ink,true,1);
            R(x,y+116,w,1,0xCDBFA9);
            T(Tower.BudgetHeadline,x,y+h-47,13,Soft);
            T(IsDemo ? "Visit · Not saved" : "Saved automatically",x,y+h-27,13,Soft);
            if (CanManage) Button("new-tower","New tower",x+w-108,y+h-61,108,46);
            else Button("reset","New game",x+w-108,y+h-61,108,46);
        }
    }
}
