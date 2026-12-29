using System;
using Floor.Simulation;

namespace Floor.Host
{
    public sealed partial class GameView
    {
        const int Wood = 0x7B483A, Frame = 0x433941, Copper = 0xB8643D;
        readonly int[] queue = new int[(Tower.MaxFloor+1)*2];
        readonly int[] crowd = new int[(Tower.MaxFloor+1)*2];
        float wx, wy;
        void Block(float x,float y,float w,float h,int c,float round=0,float a=1)
            => R(wx+x*unit,wy+y*unit,w*unit,h*unit,c,round*unit,a);
        void Disc(float x,float y,float r,int c,float a=1) => Dot(wx+x*unit,wy+y*unit,r*unit,c,a);
        void Stroke(float x,float y,float b,float d,float width,int c,float alpha=1)
            => L(wx+x*unit,wy+y*unit,wx+b*unit,wy+d*unit,width*unit,c,alpha);
        void Mark(string s,float x,float y,float size,int c)
            => Center(s,wx+x*unit,wy+y*unit,size*unit,c);
        bool Onscreen(float y,float height) => y+height > stageTop && y < stageTop+stageH;

        void DrawHouse()
        {
            Array.Clear(queue,0,queue.Length);
            Array.Clear(crowd,0,crowd.Length);
            foreach (var p in Tower.People)
                if (p.Visible && p.State != Activity.Riding && p.State != Activity.Walking && p.State != Activity.Waiting)
                    crowd[2*(int)p.Y+(p.X<.5f?0:1)]++;

            float roof = ground - (Tower.Top+1)*level;
            R(left-6*unit,roof,452*unit,ground-roof+8*unit,Dark,3*unit,.22f);
            R(left,roof,440*unit,ground-roof+5*unit,Frame);
            for (int i=0;i<=Tower.Top;i++)
            {
                float sy=ground-(i+1)*level;
                if (!Onscreen(sy,level)) continue;
                wx=left; wy=sy;
                Block(0,0,440,3,0xC8815E);
                Block(0,3,440,3,0xAC694D);
                Block(0,74,440,2,0x352C39);
                Block(0,6,4,68,0x915341);
                Block(436,6,4,68,0x915341);
                for (int j=0;j<2;j++)
                {
                    wx=left+(4+j*264)*unit; wy=sy+5*unit;
                    var kind=Tower.KindAt(i,j);
                    if (kind==RoomKind.Empty) Space(i,j);
                    else Interior(kind,i,j);
                }
                wx=left; wy=sy;
                Shafts(i);
                if (Tower.Transit==TransitPlan.Stairs && i<Tower.Top)
                {
                    Stairs(167);
                    Stairs(255);
                }
                if (level >= 23 || i == 0 || i == Tower.Top || i % 3 == 0 && Tower.Top - i >= 2)
                {
                    float lx=Math.Max(11,left-Math.Max(13,14*unit));
                    R(lx-10,sy+level*.5f-10,20,20,Ink,6,.94f);
                    Center(i==0?"G":i.ToString(),lx,sy+level*.5f,12,Paper);
                }
            }
            wx=left; wy=roof;
            Block(-4,-5,448,6,Frame,1);
            Block(-4,-6,448,3,0xF5C38D,1);
            Block(183,-17,74,12,0x635057,1);
            Block(180,-19,80,4,Copper,1);
            for (int i=0;i<6;i++) Block(192+i*9,-13,4,5,Frame);
            if (Tower.Roof!=RoofPlan.None && (tab!=0 || slot<2 || room>=2 || Tower.Top==Tower.FloorLimit))
            {
                Rooftop(16);
                Rooftop(278);
            }
            if (Tower.Top<Tower.FloorLimit && tab==0 && room<0)
            {
                for (int j=0;j<2;j++)
                {
                    wx=left+(4+j*264)*unit;
                    wy=roof-level;
                    if (Onscreen(wy,level)) Space(Tower.Top+1,j,true);
                }
            }

            foreach (var l in Tower.Lifts)
            {
                wx=left+(l.X*440-19)*unit;
                wy=ground-level*(l.Y+1)+unit*17;
                if (!Onscreen(wy,57*unit)) continue;
                Block(0,0,38,56,0xA97E4A,2);
                Block(2,2,34,52,Gold,1);
                Block(4,4,30,50,l.Open?0xFAD59B:0xBE9164);
                Block(4,4,30,4,Paper);
                Block(6,10,26,27,l.Open?0xD4A56E:0x856856,1);
                Block(7,11,24,16,0xF5CB92,1);
                if (!l.Open)
                {
                    Block(17,4,3,50,0x83573D);
                    Block(5,29,28,21,0xA6724B);
                }
                if (l.Load>0) Mark(l.Load.ToString(),19,17,13,Frame);
            }

            for (int i=0;i<Tower.People.Count;i++)
            {
                Person p=Tower.People[i];
                if (!p.Visible) continue;
                float px=440*p.X;
                if (p.State==Activity.Waiting)
                {
                    int side=p.X < .5f?0:1;
                    int at=queue[(int)p.Y*2+side]++;
                    px=(side==0?169:271)+(side==0?-1:1)*Math.Min(143,at*13);
                }
                if (p.State==Activity.Stairs) px+=(Math.Abs(p.Y*2%2-1)-.5f)*14;
                if (p.State==Activity.Riding) px+=(p.Id%3-1)*9;
                wx=left+px*unit;
                wy=ground-level*p.Y-6*unit;
                if (!Onscreen(wy-48*unit,48*unit)) continue;
                bool selected=tab==2 && person==i;
                if (p.State == Activity.Sleeping && !selected) continue;
                if (unit < .42f && !selected)
                {
                    Block(-4,-21,8,19,Shirts[p.Id%Shirts.Length],2);
                    Disc(0,-26,5,Skin[p.Id%Skin.Length]);
                    if (p.Wait > 7) Disc(0,-39,5,Gold);
                }
                else Figure(p,selected);
                peopleAt.Add((wx,wy-16*unit,i));
            }
        }

        void Stairs(int x)
        {
            Block(x,-5,18,77,Frame,0,.84f);
            for (int step=0;step<16;step++)
            {
                float dx=Math.Abs(step-8)*1.75f;
                Block(x+dx,69-step*4.8f,5,2.4f,0xF5C38D);
            }
            Stroke(x+16,59,x+2,21,1.5f,Copper);
            Stroke(x+2,21,x+13,-5,1.5f,Copper);
        }

        void Rooftop(int x)
        {
            if (Tower.Roof==RoofPlan.Solar)
            {
                for (int i=0;i<3;i++)
                {
                    int a=x+50*i;
                    Block(a+20,-19,4,13,Frame);
                    Stroke(a+2,-13,a+42,-28,13,Frame);
                    Stroke(a+2,-13,a+42,-28,10,0x356288);
                    Stroke(a,-16,a+40,-31,2,0x9CCBE9);
                    for (int j=0;j<4;j++) Stroke(a+j*11,-17-j*4,a+4+j*11,-9-j*4,1,0x85AFCD);
                }
                return;
            }
            Block(x,-32,146,26,Mix(0xE2B777,0x9ED6CC,light),4);
            for (int i=0;i<5;i++)
            {
                int a=x+15+i*29;
                Block(a-2,-21,4,15,Wood);
                Disc(a,-19,10,0x23564A);
                Disc(a+4,-21,7,0x4D8560);
                Disc(a-4,-23,2.6f,Gold);
                Disc(a+6,-16,2.8f,0xFF942B);
                Stroke(a-14,-32,a-14,-6,2,Frame);
                Stroke(a-11,-18,a-5,-30,2,White,.45f);
            }
            Stroke(x+145,-32,x+145,-6,2,Frame);
            Block(x-2,-34,150,4,Copper,2);
            Block(x+12,-37,122,3,Frame,2);
        }

        void Shafts(int floor)
        {
            Block(176,0,88,77,0x4F4A55);
            Block(176,0,88,3,0x393946);
            for(int j=0;j<2;j++)
            {
                int x=179+j*44;
                bool built=Tower.Lifts.Count>j;
                Block(x,0,38,77,0x2F3543);
                if (!built)
                {
                    Stroke(x+2,8,x+36,68,2,Ink2);
                    Stroke(x+36,8,x+2,68,2,Ink2);
                }
                else
                {
                    Block(x+8,0,1.8f,77,0x716773);
                    Block(x+28,0,1.8f,77,0x716773);
                    Block(x+2,19,34,53,0x534957,1);
                    Block(x+5,22,28,49,0x413744,1);
                    Block(x+18,22,1.5f,49,0x735F5E);
                }
                bool serviced=built && (!Tower.Express || floor==0 || (floor<Tower.Junction)==(j==0) ||
                    Tower.SkyLobby && floor==Tower.Junction);
                Block(x+10,4,18,11,serviced?Gold:Frame,2);
                Mark(j==0?"A":"B",x+19,9.5f,10,serviced?Dark:0xB3A098);
            }
            if (Tower.SkyLobby && floor == Tower.Junction)
            {
                Block(176,0,88,15,Pine);
                Mark("SKY LOBBY",220,8,11,Paper);
                Block(176,71,88,3,Gold);
            }
        }

        void Space(int floor,int side,bool top=false)
        {
            int id=floor*2+side;
            bool selected=tab==0 && id==slot && room<0;
            if (!top) Block(0,0,168,67,0x796565);
            if (tab!=0 || room>=2) return;
            int edge=selected?0xFFDE83:Paper;
            Block(2,4,164,58,Dark,5,selected?.68f:.33f);
            for(int i=0;i<11;i++)
            {
                Block(7+i*14.5f,5,9,2,edge,1);
                Block(7+i*14.5f,59,9,2,edge,1);
            }
            for(int i=0;i<4;i++)
            {
                Block(3,10+i*13,2,7,edge,1);
                Block(163,10+i*13,2,7,edge,1);
            }
            if (selected)
            {
                Block(36,17,96,32,edge,8);
                Mark("Build here",84,33,15,Dark);
            }
            else
            {
                Disc(84,33,14,Paper);
                Block(83,26,2,14,Ink);
                Block(77,32,14,2,Ink);
            }
            if (wy+10*unit>=stageTop && wy+56*unit<=stageTop+stageH)
                Target("room-"+id,"Choose "+Plan(id),wx,wy,168*unit,67*unit,selected);
        }

        void Interior(RoomKind type,int floor,int side)
        {
            int id=floor*2+side;
            bool busy = crowd[id]>0;
            bool lit = type==RoomKind.Lobby || (busy && (type!=RoomKind.Home ||
                (Tower.Minute>=340 && Tower.Minute<1320+(id*47%103))));
            int wall=type switch
            {
                RoomKind.Home=>id%3==0 ? 0xD29D87 : 0xE2B786,
                RoomKind.Office=>0x87B2B1, RoomKind.Shop=>0xDB9073,
                RoomKind.Garden=>0x91B4A1, RoomKind.Cafe=>0xDFA669,
                RoomKind.Hotel=>0xCA9487, RoomKind.Library=>0xD2B787,
                _=>0xECD2A1
            };
            Block(0,0,168,68,wall);
            Block(0,57,168,11,Mix(wall,Wood,.36f));
            Block(0,54,168,3,Wood);
            Block(0,0,168,5,Frame,0,.24f);
            Block(0,5,4,50,Frame,0,.13f);

            switch (type)
            {
                case RoomKind.Lobby:
                    if(side==0)
                    {
                        Window(9,8,56,47);
                        Plant(19,63,1.03f);
                        Block(75,12,78,17,Ink,2); Mark(SignName.ToUpperInvariant(),114,20.5f,SignName.Length > 8 ? 9 : 11,Paper);
                        Block(70,43,89,20,Wood,1); Block(66,40,96,5,0xFAE0AB,1);
                        for (int i=0;i<9;i++) Block(74+i*10,46,3,15,0x9E6647);
                        Block(90,31,15,9,Ink,1); Block(138,36,7,4,Gold,2);
                    }
                    else
                    {
                        Window(8,10,46,44);
                        Window(57,10,46,44);
                        Sofa(18,44,0x507D73);
                        Plant(146,63,1.18f);
                        Disc(118,22,11,Frame); Disc(118,22,9,Paper);
                        double hr=Tower.Minute*Math.PI/360,mi=Tower.Minute*Math.PI/30;
                        Stroke(118,22,118+5*Sin(hr),22-5*Sin(hr+Math.PI*.5),2,Dark);
                        Stroke(118,22,118+7*Sin(mi),22-7*Sin(mi+Math.PI*.5),1,Dark);
                    }
                    Pendant(44,13,lit);
                    break;
                case RoomKind.Home:
                    if (Tower.RoomAt(floor,side).Lined)
                    {
                        for (int i=0;i<7;i++) Block(126+i*6,5,4,48,0x93644B,1);
                    }
                    Window(62,11,61,34);
                    Block(57,7,71,4,Wood,1);
                    for(int i=0;i<2;i++) Block(59+i*59,10,9,37,0xAE5545,2);
                    Block(8,11,34,24,Wood);
                    Block(10,13,30,20,Paper);
                    Block(12,15,26,16,0xB4D1C9);
                    Disc(24,22,5,Gold); Block(12,25,26,6,0x7CA692);
                    Block(40,60,76,6,0xB97858,3);
                    Sofa(55,43,id%2==0?0x1B6E62:0xA24935);
                    Plant(20,62,.76f);
                    Block(132,13,27,48,Wood,1);
                    for(int i=0;i<3;i++) Shelf(135,17+i*14,22,i);
                    Pendant(42,19,lit);
                    break;
                case RoomKind.Office:
                    for(int i=0;i<3;i++) Window(5+i*54,7,50,33);
                    for(int i=0;i<3;i++)
                    {
                        int x=7+i*48;
                        Block(x,42,45,5,0xEED2A1,1);
                        Block(x+4,47,3,16,Frame); Block(x+39,47,3,16,Frame);
                        Block(x+6,25,24,15,Frame,1); Block(x+16,40,4,3,Frame);
                        Block(x+8,27,20,10,busy?0x94D4D0:Ink);
                        if (busy) Block(x+10,29,12,2,White);
                        Block(x+34,36,6,6,Copper,1);
                    }
                    Plant(155,61,.64f);
                    break;
                case RoomKind.Shop:
                    for(int i=0;i<3;i++)
                    {
                        Block(7+i*39,11,36,44,Wood,1);
                        for(int j=0;j<3;j++) Shelf(9+i*39,15+j*13,32,i+j);
                    }
                    Block(113,44,50,18,0x407669,2);
                    Block(109,42,55,4,Paper,1);
                    Block(130,33,17,9,Ink,1);
                    for (int j=0;j<12;j++) Block(1+j*14,0,14,13,j%2==0?0xC75B44:Paper,3);
                    Plant(28,64,.55f);
                    break;
                case RoomKind.Cafe:
                    Window(84,8,75,35);
                    Block(10,9,51,25,Wood,1); Block(12,11,47,21,Ink);
                    Mark("CAFÉ",35,21,12,Paper);
                    Block(6,42,72,21,Wood,1); Block(4,40,76,4,Paper,1);
                    Block(14,32,20,8,0xA78363,1);
                    for(int j=0;j<4;j++) Disc(49+j*7,37,3,Gold);
                    for(int j=0;j<2;j++)
                    {
                        int x=83+j*40;
                        Block(x+16,50,3,14,Frame);
                        Block(x+4,47,28,4,Wood,2);
                        Block(x+7,42,5,5,Paper,1);
                        Pendant(x+17,18,lit);
                    }
                    break;
                case RoomKind.Hotel:
                    Window(47,6,69,32);
                    for (int j=0;j<2;j++)
                    {
                        int dx = 7+87*j;
                        Block(dx,28,12,34,Wood,3);
                        Block(dx+4,42,63,14,Paper,3);
                        Block(dx+5,37,18,8,White,3);
                        Block(dx+23,40,44,16,0x356A75,3);
                        Block(dx+48,40,9,16,Gold,1);
                        Block(dx+4,56,63,6,Wood,2);
                        Pendant(dx+17,19,lit);
                    }
                    if (busy) { Block(69,49,21,15,0xB86C37,2); Block(77,46,7,3,Ink,1); }
                    break;
                case RoomKind.Library:
                    for (int row=0; row<4; row++)
                    {
                        Shelf(6,7+row*12,43,row);
                        Shelf(119,7+row*12,43,row+2);
                    }
                    Window(54,5,60,37);
                    Sofa(56,44,0x995349);
                    Plant(20,66,.68f);
                    Pendant(84,17,lit);
                    break;
                case RoomKind.Garden:
                    for(int j=0;j<3;j++) Window(4+j*54,4,52,49);
                    Plant(18,65,1.1f); Plant(45,64,.68f); Plant(150,65,1.26f); Plant(123,63,.74f);
                    Block(60,47,50,8,Wood,1);
                    Block(58,55,54,4,Copper,1);
                    Block(63,57,4,7,Wood); Block(102,57,4,7,Wood);
                    for(int j=0;j<5;j++) Disc(136+Sin(j*2.7)*12,19+j*4,2.4f,Gold);
                    break;
            }
            float shade=lit?.04f:(.15f+(1-light)*.56f);
            Block(0,0,168,68,0x19254B,0,shade);
            if (lit) Block(0,0,168,68,Gold,0,(1-light)*.18f);
            if (Tower.IsLit)
            {
                for (int i=0;i<3;i++)
                {
                    int x=22+60*i, y=10+(id+i)%3*4;
                    Stroke(x,0,x,y,1.2f,Frame);
                    Disc(x,y,16,Gold,.23f);
                    Disc(x,y,10,Gold,.35f);
                    Block(x-5,y-6,10,12,i==1?0xFF9765:Gold,4);
                    Block(x-1,y-5,2,10,Paper,1);
                    Block(x-3,y+6,6,2,Wood,1);
                }
            }
            if (room==id && tab==0)
            {
                Block(0,0,168,3,Gold); Block(0,65,168,3,Gold);
                Block(0,0,3,68,Gold); Block(165,0,3,68,Gold);
            }
        }

        void Window(float x,float y,float w,float h)
        {
            Block(x,y,w,h,Frame);
            Block(x+2,y+2,w-4,h-4,windowLight);
            Block(x+2,y+h*.54f,w-4,h*.46f-2,Mix(windowLight,0xFFE7AF,.24f));
            Stroke(x+7,y+h*.60f,x+16,y+5,3,White,.25f);
            Block(x+w/2-1,y,2,h,Frame);
            Block(x-1,y+h-1,w+2,3,Paper);
        }

        void Plant(float x,float y,float z)
        {
            Stroke(x,y-9*z,x-2*z,y-36*z,1.7f*z,Ink);
            for(int j=0;j<5;j++)
            {
                int dir = j%2==0?1:-1;
                float dx = x+dir*(9-j)*z, dy=y-(19+j*5)*z;
                Stroke(x,y-(13+j*5)*z,dx,dy,2*z,Pine);
                Disc(dx,dy,5.8f*z,j%2==0?0x427B49:0x276045);
                Disc(dx-2*z,dy-2*z,2.5f*z,0x89A94C);
            }
            Block(x-6*z,y-12*z,12*z,12*z,Copper,2*z);
            Block(x-8*z,y-13*z,16*z,4*z,0xDF925F,z);
        }

        void Pendant(float x,float y,bool on)
        {
            Block(x-1,0,2,y,Frame);
            if (on)
            {
                Disc(x,y+9,23,Gold,.23f);
                Disc(x,y+9,14,Paper,.21f);
            }
            Disc(x,y+3,4,on?0xFFFFCF:0xF4C68B);
            Block(x-9,y-4,18,7,Wood,3);
            Block(x-10,y+1,20,3,Copper,1);
        }

        void Shelf(int x,int y,int w,int seed)
        {
            Block(x,y,w,11,0x583D37);
            for (int i=0;i<5;i++)
            {
                int n=(seed+i)%4;
                Block(x+i*w/5,y+1+n,w/5-1,10-n,n==0?Gold:n==1?0x709786:n==2?Paper:0xB9654F);
            }
        }

        void Sofa(int x,int y,int fabric)
        {
            Block(x+3,y+15,4,5,Wood); Block(x+49,y+15,4,5,Wood);
            Block(x+3,y-3,50,17,fabric,4);
            Block(x+8,y,11,10,Gold,2); Block(x+38,y,10,10,0xE8D19C,2);
            Block(x,y+9,56,8,Mix(fabric,White,.16f),3);
            Block(x,y+5,7,12,fabric,3); Block(x+49,y+5,7,12,fabric,3);
        }

        static readonly int[] Shirts={0xBB4A3A,0x236269,0x4E5687,0xDF8A32,0x6B4866,0x356642};
        static readonly int[] Skin={0xFFC389,0xEFA673,0xB8764D,0x895033,0xDDA377};
        void Figure(Person p,bool selected)
        {
            int skin=Skin[p.Id%Skin.Length], shirt=Shirts[p.Id%Shirts.Length];
            int hair=p.Id%3==1?Frame:p.Id%3==0?0x91532E:0x633C31;
            bool walk=p.State==Activity.Walking||p.State==Activity.Stairs;
            bool wait=p.State==Activity.Waiting;
            bool sit=p.State==Activity.Eating||p.State==Activity.Resting;
            float swing = walk?Sin(phase*14+p.Id)*4:0;
            if (selected) Disc(0,-16,20,0xFFCF57,.66f);
            O(wx-8*unit,wy-2*unit,16*unit,3*unit,Dark,.28f);
            Stroke(-2,-11,-3-swing,-1,3.8f,Dark);
            Stroke(2,-11,3+swing,-1,3.8f,Dark);
            float sy=(sit?4:0)+Math.Abs(swing)*.2f;
            Block(-5,-21+sy,10,13,shirt,3);
            Stroke(0,-18+sy,4-swing,-12+sy,3,skin);
            Disc(0,-26+sy,6,skin);
            Disc(-2,-29+sy,5,hair);
            Block(-6,-32+sy,11,5,hair,2);
            Disc(3,-26+sy,.9f,Dark);
            if (p.Id%4==0) Disc(-5,-32+sy,3,hair);
            if (p.State==Activity.Eating) Block(4,-17,5,5,Paper,1);
            if (wait)
            {
                Disc(0,-41,5,p.Wait>7?0xAA3521:Paper);
                Mark(p.Wait>7?"!":"…",0,-41,8,p.Wait>7?White:Ink);
            }
            if (selected)
            {
                Block(-27,-58,54,15,Gold,4);
                string first=p.Name.Split(' ')[0];
                Mark(first,0,-50,11,Dark);
            }
        }
    }
}
