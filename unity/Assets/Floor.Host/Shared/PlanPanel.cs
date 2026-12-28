using Floor.Simulation;

namespace Floor.Host
{
    public sealed partial class GameView
    {
        public string PlanSummary
        {
            get
            {
                string budget = Tower.Ideas + (Tower.Ideas == 1 ? " idea" : " ideas");
                if (plan < 0) return $"{budget}. A profitable day earns one idea at midnight. Choose a design to see what it unlocks.";
                PlanKind kind = (PlanKind)plan;
                return $"{Tower.PlanName(kind)}. {Tower.Benefit(kind)} {budget}. {PlanState(kind)}.";
            }
        }

        string PlanState(PlanKind kind)
        {
            if (Tower.Learned(kind)) return "Unlocked";
            int cost = Tower.IdeaCost(kind);
            int stars = Tower.StarCost(kind);
            return cost + (cost == 1 ? " idea" : " ideas") + " · " + stars + (stars == 1 ? " star" : " stars");
        }

        void PlanPanel(float x, float y, float w, float h)
        {
            string balance = Tower.Ideas + (Tower.Ideas == 1 ? " idea" : " ideas");
            T(plan < 0 ? "Development" : Tower.PlanName((PlanKind)plan), x, y+20, 18, Dark, true);
            T(balance,x+w,y+20,15,Pine,true,1);
            if (plan >= 0)
            {
                PlanKind kind = (PlanKind)plan;
                Wrap(Tower.Benefit(kind),x,y+47,w,14,4,Ink);
                float bottom = y+h-56;
                Button("plans-back","Back",x,bottom,86,44);
                string need = Tower.Requirement(kind);
                if (need == "")
                    Button("unlock-"+plan, "Unlock · "+Tower.IdeaCost(kind)+(Tower.IdeaCost(kind)==1?" idea":" ideas"),x+94,bottom,w-94,44,Pine,White);
                else if (Tower.Learned(kind) && (kind == PlanKind.Hotel || kind == PlanKind.Library))
                    Button("to-catalogue","Go to Build",x+94,bottom,w-94,44,Pine,White);
                else Center(need,x+(w+94)/2,bottom+22,14,Pine);
                return;
            }

            T("Earn one idea for each profitable day.",x,y+43,13,Soft);
            float row = (h-60)/3, column = (w-22)/2;
            for (int i = 0; i < Tower.PlanCount; i++)
            {
                PlanKind kind = (PlanKind)i;
                bool done = Tower.Learned(kind);
                bool available = Tower.Requirement(kind) == "";
                float dx = x+(i%2)*(column+22), dy = y+55+(i/2)*row;
                if (i%2 == 0) Chevron(x+w/2,dy+row*.46f,1,0,done?Pine:Soft);
                R(dx,dy,column,row-4,done ? Pine : available ? 0xFFE0A6 : Cream,8);
                Center(Tower.PlanName(kind),dx+column/2,dy+(row-4)*.33f,14,done?White:Ink);
                Center(PlanState(kind),dx+column/2,dy+(row-4)*.73f,12,done?Paper:Ink,false);
                string label = Tower.PlanName(kind) + ". " + PlanState(kind);
                if (i%2==1 && !Tower.Learned(kind-1)) label += ". First unlock " + Tower.PlanName(kind-1);
                Target("plan-"+i,label,dx,dy,column,row-1);
            }
        }
    }
}
