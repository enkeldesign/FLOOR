using Floor.Simulation;

namespace Floor.Host
{
    public sealed partial class GameView
    {
        void Enamel(Room room, int x, int y)
        {
            Badge(room.Sign,wx+x*unit,wy+y*unit,unit);
        }

        void Badge(int sign, float x, float y, float z)
        {
            Dot(x,y+z,11*z,Frame,.55f);
            Dot(x,y,10.5f*z,Paper);
            Dot(x,y,9.3f*z,Signs.Colour(sign));
            if (z < .35f) return;
            var lines = Signs.Lines(sign);
            for (int i=0; i<lines.Length; i+=4)
                L(x+(lines[i]-10)*.93f*z,y+(lines[i+1]-10)*.93f*z,
                    x+(lines[i+2]-10)*.93f*z,y+(lines[i+3]-10)*.93f*z,1.9f*z,Paper);
        }

        // Anchor each home with a soft rug, a curtained window and a sofa.
        // Leave the bottom strip open for the people moving through the room.
        void Flat(Room room, bool lit)
        {
            int s=room.Style;
            int fabric = s switch { 0=>0x216E63, 1=>0xA54635, 2=>0x4C6484, _=>0xBD772D };
            int curtain = s switch { 0=>0xAA513F, 1=>0x35685B, 2=>0xBF753D, _=>0x784658 };
            int window = s switch { 0=>59, 1=>93, 2=>13, _=>44 };
            int sofa = s switch { 0=>56, 1=>89, 2=>15, _=>48 };
            if (room.Lined)
                for (int i=0; i<7; i++) Block((s==1 ? 3 : 125)+i*6,5,4,48,0x93644B,1);
            Window(window,10,61,35);
            Block(window-5,6,71,4,Wood,1);
            for (int i=0; i<2; i++)
            {
                int x=window-3+i*58;
                Block(x,10,9,37,curtain,2);
                Block(x+2,11,2,34,Paper,1,.25f);
                Block(x-1,31,11,3,Gold,1);
            }
            Block(sofa-11,59,80,7,curtain,4);
            Block(sofa-5,61,68,2,Paper,1,.6f);
            Sofa(sofa,43,fabric);
            switch (s)
            {
                case 0:
                    Landscape(10,11);
                    Plant(20,63,.76f);
                    Block(132,12,27,49,Wood,1);
                    for (int i=0;i<3;i++) Shelf(135,16+i*14,22,i);
                    Pendant(46,19,lit);
                    break;
                case 1:
                    // A tiny record corner with a sleeve propped on the wall.
                    Block(13,10,25,25,Paper,1);
                    Disc(25,22,10,Ink); Disc(25,22,3,Copper);
                    Block(10,43,51,17,Wood,2);
                    Shelf(14,46,26,2);
                    Disc(50,51,6,Frame); Disc(50,51,3,Gold);
                    Block(16,39,22,4,Frame,1);
                    Stroke(36,39,30,34,2,Ink);
                    Plant(72,63,1.06f);
                    Pendant(53,17,lit);
                    break;
                case 2:
                    // A little dining nook.
                    Landscape(104,8);
                    Block(88,39,12,23,Wood,3); Block(139,39,12,23,Wood,3);
                    Block(95,42,49,5,Paper,2); Block(117,46,4,17,Wood);
                    Block(99,47,41,3,0x93735C,2);
                    Disc(118,39,5,0xD04B32); Disc(125,40,4,Gold);
                    Block(111,40,20,3,Pine,2);
                    Plant(79,60,.55f);
                    Pendant(144,17,lit);
                    break;
                default:
                    // Window-seat gardener, with a cat asleep on the cabinet.
                    Plant(19,63,1.16f);
                    Block(114,45,46,16,Wood,1);
                    Shelf(118,47,37,0);
                    Block(121,36,23,9,0xC8682C,5); Disc(145,39,6,Frame);
                    Stroke(141,37,140,33,3,Frame); Stroke(148,37,149,33,3,Frame);
                    Stroke(123,41,117,43,3,0xC8682C);
                    Block(121,25,37,3,Wood);
                    Plant(143,25,.4f);
                    Pendant(36,16,lit);
                    break;
            }
        }

        void Landscape(int x,int y)
        {
            Block(x,y,32,23,Wood);
            Block(x+2,y+2,28,19,Paper);
            Block(x+4,y+4,24,15,0xABD2CF);
            Disc(x+12,y+10,4,Gold);
            Block(x+4,y+14,24,5,0x5C907B);
        }

        void Office(Room room,bool busy)
        {
            int s=room.Style;
            // Cool glass, computer screens and pale desk edges stay visible
            // whether the team sits in rows or shares a studio table.
            if (s==0 || s==2)
            {
                for (int i=0;i<3;i++) Window(5+i*54,7,50,31);
                if (s==0)
                {
                    for (int i=0;i<3;i++) Desk(6+i*49,46,busy);
                    Plant(156,62,.62f);
                }
                else
                {
                    Block(15,35,18,24,Ink2,4); Block(133,35,18,24,Ink2,4);
                    Desk(23,122,busy);
                    Monitor(109,busy);
                    Block(66,38,28,4,Paper,1); Block(71,35,19,3,0x598999);
                    Plant(9,62,.47f);
                }
                Enamel(room,84,14);
                return;
            }
            int leftDesk=s==1 ? 6 : 68;
            Window(leftDesk,7,94,32);
            Desk(leftDesk,45,busy); Desk(leftDesk+48,45,busy);
            if (s==1)
            {
                // Dark blue drafting board, with pinned elevation drawings.
                Block(108,8,54,30,Frame,2); Block(110,10,50,26,0x315778);
                for (int i=0; i<4; i++)
                    Block(115+i*10,28-i%3*5,7,5+i%3*5,Paper,0,.8f);
                Block(113,44,47,16,Wood,1); Shelf(116,46,41,2);
                Enamel(room,135,12);
            }
            else
            {
                Block(5,8,48,31,Paper,2);
                for(int i=0;i<6;i++) Block(9+i%3*13,13+i/3*11,10,8,i%2==0 ? Gold : 0xD87959,1);
                Plant(37,64,.78f);
                Enamel(room,54,14);
            }
        }

        void Monitor(int x,bool busy)
        {
            Block(x,25,25,15,Frame,1); Block(x+10,40,4,3,Frame);
            Block(x+2,27,21,10,busy?0x99DDD8:Ink);
            if (busy) Block(x+4,29,12,2,White);
        }
        void Desk(int x,int width,bool busy)
        {
            Block(x,42,width,5,0xF5DCAA,1);
            Block(x+3,47,3,16,Frame); Block(x+width-6,47,3,16,Frame);
            Monitor(x+6,busy);
            Block(x+34,36,6,6,Copper,1);
        }

        void Shop(Room room)
        {
            int s=room.Style;
            int trim=s switch { 0=>0xBC4937, 1=>0x227260, 2=>0x9C405E, _=>0x345D84 };
            int counter=s%2==0 ? 111 : 5;
            int display=s%2==0 ? 6 : 64;
            // Striped awnings and a till distinguish a shop at skyline scale.
            if (s==0)
            {
                for(int i=0;i<3;i++)
                {
                    Block(6+i*34,12,33,46,Wood,1);
                    for(int j=0;j<3;j++) Shelf(8+i*34,16+j*13,29,i+j);
                }
                Plant(21,64,.57f);
            }
            else if (s==1)
            {
                Window(display,12,92,32);
                Block(65,49,94,13,Wood,2);
                for(int j=0;j<4;j++)
                {
                    int x=75+j*23;
                    Plant(x,51,j%2==0 ? .55f : .76f);
                    Disc(x+4,28+j%2*4,5,j%2==0 ? Gold : 0xC44642);
                    Disc(x+4,28+j%2*4,2,Paper);
                }
            }
            else if (s==2)
            {
                // Wrapped parcels in the window, from a ring box to a hatbox.
                Window(9,14,92,35);
                for(int i=0;i<4;i++)
                {
                    int x=9+i*24,h=12+i*6;
                    Block(x,60-h,21,h,i%2==0 ? Pine : trim,1);
                    Block(x-1,60-h,23,5,i%2==0 ? 0x549884 : 0xC86375,1);
                    Block(x+9,60-h,4,h,Gold);
                    Disc(x+7,58-h,3,Gold); Disc(x+14,58-h,3,Gold);
                }
            }
            else
            {
                Block(display,13,96,44,Wood);
                for(int j=0;j<2;j++)
                {
                    int y=26+j*20;
                    Block(display+3,y-9,90,17,0x996049);
                    for(int i=0;i<5;i++)
                    {
                        int x=display+13+i*17,col=(i+j)%2==0 ? Paper : 0x89CCC2;
                        Disc(x,y+2,6,col); Block(x-3,y-7,6,8,col);
                        Block(x-5,y-7,10,2,Gold);
                    }
                }
            }
            Block(counter,43,51,19,trim,2); Block(counter-2,41,55,4,Paper,1);
            Block(counter+12,32,17,9,Ink,1); Block(counter+14,34,10,3,Fog);
            for (int j=0;j<12;j++) Block(j*14,0,14,14,j%2==0?trim:Paper,3);
            Enamel(room,counter+37,23);
        }

        void Cafe(Room room,bool lit)
        {
            int s=room.Style;
            int counter=s%2==0 ? 5 : 88;
            int seats=s%2==0 ? 85 : 5;
            int wood=s switch { 0=>Wood, 1=>0x205851, 2=>0xA44E3B, _=>0x65415B };
            Window(seats,8,77,35);
            Block(counter+3,7,69,24,Wood,2); Block(counter+5,9,65,20,Ink);
            Mark("CAFÉ",counter+48,19,12,Paper);
            Enamel(room,counter+15,19);
            Block(counter,41,74,21,wood,1); Block(counter-1,40,76,4,Paper,1);
            for (int i=0;i<6;i++) Block(counter+5+i*12,45,3,15,Paper,1,.22f);
            Block(counter+6,30,22,10,Ink2,2);
            Block(counter+9,34,16,3,Gold); Block(counter+13,36,7,4,Paper);
            for(int j=0;j<4;j++) Disc(counter+41+j*7,37,3,Gold);
            if (s==0 || s==3)
            {
                for(int j=0;j<2;j++)
                {
                    int x=seats+2+j*38;
                    Block(x+16,50,3,14,Frame);
                    Block(x+3,47,29,4,Wood,2);
                    Block(x+7,42,6,5,Paper,1);
                    if (s==3) { Block(x+21,39,10,8,wood,2); Block(x+24,47,3,15,wood); }
                    Pendant(x+17,18,lit);
                }
            }
            else
            {
                if (s==1) Sofa(seats+9,43,0xA84032);
                else
                {
                    Block(seats+5,34,14,27,Pine,3); Block(seats+59,34,14,27,Pine,3);
                    Block(seats+7,48,66,8,Pine,3);
                }
                Block(seats+35,47,5,17,Frame); Block(seats+20,44,36,5,Paper,2);
                for(int i=0;i<2;i++) Block(seats+23+i*22,39,6,5,wood,1);
                Plant(seats+39,44,.34f);
                Pendant(seats+38,19,lit);
            }
        }
    }
}
