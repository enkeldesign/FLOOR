using System;

namespace Floor.Host
{
    // The quay is a separate depth plane. Moving the camera lifts the foreground
    // faster than the horizon. Ambient motion has no effect on simulation time.
    public sealed partial class GameView
    {
        float light, amber, phase;
        int windowLight;
        bool rain;

        static float Sin(double x) => (float)Math.Sin(x);
        static float Fraction(float x) => x - (float)Math.Floor(x);
        static int Mix(int a, int b, float t)
        {
            t = Clamp(t,0,1);
            int Channel(int shift)
            {
                int lo = (a >> shift) & 255;
                return (int)(lo+(((b >> shift) & 255)-lo)*t) << shift;
            }
            return Channel(16) | Channel(8) | Channel(0);
        }

        void DrawScene()
        {
            float m = Tower.Minute;
            phase = quiet ? 0 : time;
            light = Clamp(Math.Min((m-270)/160f,(1270-m)/170f),0,1);
            amber = Clamp(1 - Math.Min(Math.Abs(m-390), Math.Abs(m-1140))/145f,0,1);
            rain = Tower.Day % 5 == 3 && m >= 650 && m < 1040;
            int sky = Mix(0x1B2343, rain ? 0x658495 : 0x70BBD0, light);
            int haze = Mix(0x63577F, rain ? 0xC6D9D4 : 0xFEEDBF,light);
            sky = Mix(sky,0x897C9F,amber);
            haze = Mix(haze,0xFFB36C,amber);
            windowLight = Mix(sky,haze,.63f);

            float w = stageW, y = stageTop, h = stageH;
            float shore = y+.63f*h+scroll*.18f;
            float depth = shore-y;
            float z = Clamp(Math.Min(h/465, w/430),.53f,1.94f);
            for (int i=0; i<52; i++)
            {
                float f = i/52f;
                int col = f < .47f
                    ? Mix(sky,Mix(sky,haze,.62f),f/.47f)
                    : Mix(Mix(sky,haze,.62f),haze,(f-.47f)/.53f);
                R(0,y+i*depth/52,w,depth/52+1,col);
            }
            if (light < .75f)
            {
                for (int i=0;i<38;i++)
                    Dot(Fraction(.538f*i)*w,y+Fraction(.193f*i)*depth*.82f,i%4==0?1.4f:.8f,Paper,
                        (.8f-light)*(.86f+.14f*Sin(phase+i)));
            }

            float daylight = Clamp((m-300)/955f,0,1);
            float sunX = w * ((.19f + daylight*.62f)*light + (1-light)*.76f);
            float sunY = y + depth * (.39f + light*(.22f - .37f*Sin(daylight*Math.PI)));
            float r = z*29;
            if (!rain)
            {
                for (int i=8; i>0; i--)
                    Dot(sunX,sunY,r*(1+i*.36f),Mix(0xDFE8FF,0xFFDE74,light),.04f);
                Dot(sunX,sunY,r,0xFFF9D1);
            }
            for (int i=0;i<6;i++)
            {
                float cx = (Fraction(.25f+i*.722f+phase*.002f)-.15f)*w*1.3f;
                float cy = y+depth*(.12f+.51f*Fraction(.29f*i+.5f));
                float sz = z*(i%2==0?1:.7f);
                int cloud = Mix(sky,rain ? 0xF5F7F9 : 0xFFF2DA,rain?.32f:.4f*light+.16f);
                O(cx-30*sz,cy-7*sz,107*sz,10*sz,cloud);
                O(cx-9*sz,cy-15*sz,46*sz,14*sz,cloud);
                O(cx+25*sz,cy-11*sz,30*sz,11*sz,cloud);
                O(cx+50*sz,cy+6*sz,65*sz,2*sz,cloud,.67f);
            }
            if (light>.2f && !rain)
            {
                float gx = w*(Fraction(.6f+phase*.019f)*1.25f-.12f);
                for (int i=0;i<4;i++)
                {
                    float xx=gx+i*23*z, yy=y+depth*.28f+z*(i==0?9:i*7)+z*Sin(phase*1.2f+i);
                    float v = z*(4+2*Sin(phase*3+i));
                    L(xx-7*z,yy-v,xx,yy,1.4f*z,Ink,.7f);
                    L(xx+7*z,yy-v,xx,yy,1.4f*z,Ink,.7f);
                }
            }

            for (int i=-1;i<6;i++)
            {
                float peak = (.15f+.15f*Fraction(i*.411f))*depth;
                O(i*w*.205f,shore-peak,w*.41f,peak*2,Mix(haze,0x4C516F,.34f));
            }
            for (int i=-1;i<7;i++)
            {
                float peak = (.10f+.13f*Fraction(i*.819f))*depth;
                O(i*w*.17f,shore-peak,w*.34f,peak*2,Mix(haze,0x434664,.57f));
            }
            Waterfront(shore,z,haze);
            float sea = Math.Max(0, y+h-shore);
            int waterA = Mix(0x49506E,rain?0x8FA6AD:0x91C5C6,light);
            int waterB = Mix(0x253851,rain?0x597789:0x509AA7,light);
            R(0,shore,w,sea,Mix(waterA,haze,.3f));
            for(int i=1;i<17;i++) R(0,shore+sea*i/17,w,sea/17+1,Mix(waterA,waterB,i/17f));
            for (int i=0;i<70;i++)
            {
                float dx = w*Fraction(.137f*i+.002f*phase),dy=sea*Fraction(.313f*i);
                float len=z*(6+24*Fraction(.715f*i));
                R(dx,shore+dy,len,1.5f*z,i%3==0?White:Ink,z,.18f);
            }
            for(int i=0;i<24;i++)
            {
                float dy=i*sea/27, mid=sunX+r*Sin(i*57+phase*1.5f);
                float len=z*(6+62*Fraction(i*.61f));
                R(mid-len*.5f,shore+dy,len,1.6f*z,Paper,1,.65f-i*.02f);
            }
            float shipX = (Fraction(.71f+phase*.007f)*1.25f-.15f)*w;
            Boat(shipX,shore+sea*.32f+Sin(phase*2)*z,z);
            if(rain)
                for(int i=0;i<48;i++)
                {
                    float dx=w*Fraction(.23f*i), dy=y+h*Fraction(i*.59f+phase);
                    L(dx,dy,dx-3*z,dy+10*z,1,White,.38f);
                }
            if(ground < y+h+115) Quay(z);
            if (Tower.Top < 0) StartBoard();
            else DrawHouse();
        }

        void Waterfront(float shore,float z,int haze)
        {
            float w = stageW;
            int far = Mix(haze,Dark,.61f), close = Mix(haze,Dark,.72f);
            int lightOn = Mix(0xFBC875,haze,.5f*light);
            for (int i=0;i<26;i++)
            {
                float x=w*i/26, h=z*(18+66*Fraction(.437f*i));
                R(x,shore-h,w/26+1,h,far);
                R(x+3*z,shore-h-5*z,w/47,7*z,far);
                if (i%4==0) R(x+w/52,shore-h-20*z,1.5f*z,20*z,far);
                for(int k=0;k<3;k++)
                    R(x+3*z,shore-h+(k*6+5)*z,w/47,2*z,k==1 && i%5==1?lightOn:close,0,.65f);
            }
            float tx = .8f*w;
            int church=Mix(0x1E2F46,0x775762,light);
            R(tx-13*z,shore-94*z,26*z,94*z,church);
            for(int i=0;i<8;i++)
                R(tx-(16-i*2)*z,shore-(100+i*4)*z,(32-i*4)*z,6*z,church);
            L(tx,shore-124*z,tx,shore-145*z,2*z,church);
            Dot(tx,shore-144*z,2*z,Gold);
            Dot(tx,shore-80*z,7*z,lightOn);
            L(tx,shore-80*z,tx-3*z,shore-81*z,1.3f*z,church);
            L(tx,shore-80*z,tx+2*z,shore-84*z,1.3f*z,church);
            for(int i=0;i<14;i++)
            {
                float x=i*w/14,h=z*(24+36*Fraction(i*.57f));
                int wall=Mix(close,i%3==0?0xB45E4C:i%3==1?0xF3BA82:0xABC1BF,.56f*light);
                R(x,shore-h,w/14,h,wall);
                R(x,shore-h,w/14,5*z,church);
                R(x,shore-h,w/55,h,close,0,.3f);
                for (int j=0;j<4;j++)
                {
                    bool lit=(i+j)%3==0 || (light<.3f && (j+i)%2==0);
                    R(x+(j%2+1)*w/44,shore-h+(9+j/2*9)*z,4*z,5*z,lit?lightOn:close);
                }
            }
            R(0,shore-5*z,w,5*z,Dark);
        }

        void Boat(float x,float y,float z)
        {
            R(x-24*z,y-10*z,48*z,11*z,Ink,5*z);
            R(x-24*z,y-11*z,48*z,3*z,Paper,1*z);
            R(x-12*z,y-18*z,25*z,7*z,0xD68355);
            L(x,y-16*z,x,y-46*z,z*1.7f,Ink);
            for (int i=0;i<7;i++) R(x+2*z,y-(42-i*4)*z,(3+i*2)*z,4*z,Paper);
            R(x-27*z,y,50*z,z*2,Paper,z,.55f);
            R(x-32*z,y+4*z,24*z,z,Paper,z,.5f);
        }

        void Quay(float z)
        {
            float w=stageW, y=ground-10*z;
            int rail=Mix(Dark,0x48515A,light);
            for(float x=0;x<w;x+=37*z) R(x,y-23*z,2.4f*z,24*z,rail);
            R(0,y-23*z,w,2*z,rail); R(0,y-13*z,w,1.4f*z,rail);
            R(0,y,w,106*z,Mix(0x4C4855,0xC49272,light));
            R(0,y,w,4*z,Mix(0x6B677F,0xF3DB9C,light));
            for(float x=-10;x<w;x+=24*z)
                L(x,y+5*z,x-12*z,y+40*z,z,Ink,.15f);
            R(0,y+34*z,w,150,Mix(Dark,0x84584A,light));
            R(0,y+34*z,w,4*z,Mix(0x64657C,0xEFBC80,light));
            for(float x=0;x<w;x+=47*z) R(x,y+38*z,3*z,148,Dark,0,.23f);
            for(int i=0;i<2;i++)
            {
                float x=i==0?14*z:w-16*z;
                Tree(x,ground+3*z,z*(i==0?1.08f:.85f));
                if(Tower.Top<0 || left>91*z)
                {
                    float ax=i==0?x+43*z:x-41*z;
                    Lamp(ax,ground+4*z,z);
                }
            }
            if(Tower.Top < 0)
            {
                float bx=w*.25f;
                O(bx-25*z,ground+10*z,57*z,6*z,Dark,.2f);
                for (int i=0;i<2;i++)
                {
                    Dot(bx+(i*29-15)*z,ground+2*z,10*z,Ink);
                    Dot(bx+(i*29-15)*z,ground+2*z,7.6f*z,0xCA9373);
                }
                L(bx-15*z,ground+2*z,bx,ground+z,2.4f*z,Rust);
                L(bx-15*z,ground+2*z,bx-6*z,ground-11*z,2.4f*z,Rust);
                L(bx-6*z,ground-11*z,bx,ground+z,2.4f*z,Ink);
                L(bx-6*z,ground-11*z,bx+10*z,ground-11*z,2.4f*z,Rust);
                L(bx,ground+z,bx+10*z,ground-11*z,2.4f*z,Rust);
                L(bx+14*z,ground+2*z,bx+9*z,ground-17*z,2*z,Ink);
                R(bx+8*z,ground-19*z,8*z,3*z,Ink,z);
                R(bx-11*z,ground-14*z,9*z,4*z,Ink,z);
            }
        }

        void Lamp(float x,float y,float z)
        {
            R(x-6*z,y-5*z,12*z,6*z,Ink,z*2); R(x-2*z,y-86*z,4*z,84*z,Ink);
            R(x-8*z,y-97*z,16*z,20*z,Ink,z*4);
            R(x-6*z,y-95*z,12*z,15*z,0xFFF5BD,z*3);
            R(x-10*z,y-99*z,20*z,4*z,Ink,z*2); Dot(x,y-99*z,4*z,Ink);
            Dot(x,y-87*z,27*z,0xFFCE76,.17f);
            Dot(x,y-87*z,14*z,0xFFCE76,.22f);
        }

        void Tree(float x,float y,float z)
        {
            int leaf = Mix(0x23374B,0x376454,light), sun=Mix(0x3B4D60,0x7C9749,light);
            R(x-4*z,y-127*z,8*z,127*z,0x503B36);
            L(x,y-54*z,x-34*z,y-89*z,5*z,0x503B36);
            L(x,y-64*z,x+37*z,y-104*z,5*z,0x503B36);
            for(int i=0;i<11;i++)
            {
                float xx=x+z*(Sin(i*1.37f)*32+Sin(phase+i)),yy=y-z*(85+Fraction(.31f*i)*84);
                Dot(xx,yy,z*(24+6*Sin(i)),leaf);
                Dot(xx-3*z,yy-9*z,z*18,Mix(leaf,sun,Fraction(.69f*i)));
            }
            for(int i=0;i<7;i++) Dot(x+z*(i*11-31),y-6*z,z*(10+5*Sin(i)),i%2==0?sun:leaf);
        }

        void StartBoard()
        {
            float x=stageW*.5f,h=Clamp(stageH*.18f,46,74),w=Clamp(stageW*.36f,126,180);
            float y=ground-h-12;
            O(x-w*.53f,ground+1,w*1.1f,9,Dark,.3f);
            for(int i=-1;i<=1;i+=2) R(x+i*w*.34f-4,y-4,8,h+20,0x65443D,2);
            R(x-w/2-3,y-3,w+6,h+7,0x70483B,6);
            R(x-w/2,y,w,h,Paper,4);
            R(x-w/2+4,y+4,w-8,h-8,Pine,3);
            Center(SignName.ToUpperInvariant(),x,y+h*.34f,16,Paper);
            Center("Plot  01",x,y+h*.68f,13,Paper,false);
            for(int i=-1;i<=1;i+=2) Dot(x+i*(w*.5f-9),y+h/2,1.5f,Gold);
        }
    }
}
