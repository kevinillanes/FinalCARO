using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class PixelSurvivalGame
{
    internal const int RopeTurns = 18;
    internal struct RopeRider
    {
        public int place;
        public bool jumped;
        public float height, jumpAge, decision;
    }
    internal struct Finalist
    {
        public Vector2 pos, velocity, facing;
        public float takeoffHeight,airborne, recovery, dodge, nextAttack, hurt, attack, pickup;
        public bool pushing,running,windup;
        public float commitAt;
        public int hp, item;
    }
    private Finalist[] finalists;
    private int champion;
    private bool towers;
    private float[] bridgeFallAt, riderOutAt;
    private RopeRider[] ropeSlots;
    private int ropeTurn;
    private float ropePhase;
    private bool ropeChecked, isPractice;
    private Trial practiceTrial;
    private const float RopeContact=.83f;
    private readonly float[] ropePeriods=new float[RopeTurns];
    private float RotationSeconds=>ropePeriods[ropeTurn];

    private static float TurnSeconds(int index)
    {
        float period=Mathf.Lerp(1.5f,2.3f,index/(float)(RopeTurns-1));
        return index<RopeTurns/3 ? period/1.08f : period;
    }

    internal static float RopeDuration {
        get {
            float total=0;
            for(int i=0;i<RopeTurns;i++)total+=TurnSeconds(i);
            return total;
        }
    }

    internal static void ShuffleRope(float[] periods)
    {
        // Start slow, then draw without replacement.
        for(int i=0;i<RopeTurns;i++)periods[i]=TurnSeconds(i);
        for(int turn=0;turn<RopeTurns;turn++){
            int choice=-1,available=0;
            for(int i=turn;i<RopeTurns;i++){
                if(turn==0 ? periods[i]<2.2f : System.Math.Abs(periods[i]-periods[turn-1])<.14f)continue;
                if(Random.Range(0,++available)==0)choice=i;
            }
            // If the last remaining speeds are too close, reshuffle the same set.
            if(choice<0){turn=-1;continue;}
            (periods[turn],periods[choice])=(periods[choice],periods[turn]);
        }
    }
    internal const float JumpDuration=.94f;

    private bool RiderAlive(int slot) => slot < 2 ? slot < humanCount && playerAlive[slot] : botRunnerAlive[slot-2];

    private void EliminateRider(int slot)
    {
        riderOutAt[slot]=Time.time;
        if (slot < 2) { playerAlive[slot] = false; Chime(.56f); }
        else botRunnerAlive[slot-2] = false;
    }

    public void OpenRopePractice() { practiceTrial=Trial.Rope; screen=Screen.Practice; }
    public void OpenTugPractice() { practiceTrial=Trial.Tug; screen=Screen.Practice; }

    private void DrawPracticeEntry()
    {
        Fill(new Rect(155,110,650,320),new Color(.04f,.07f,.12f,.96f));
        Label(new Rect(170,135,620,54),TrialNames[(int)practiceTrial],titleStyle);
        Label(new Rect(180,205,600,60),"Elige cuántas personas van a practicar.",bodyStyle);
        for (int n=1;n<=2;n++)
            if (GUI.Button(new Rect(185+(n-1)*305,285,285,55),n==1?"UN JUGADOR":"DOS JUGADORES",buttonStyle))
            {
                StartGame(n);
                isPractice=true;
                for(int i=6;i<rivalBots;i++) botRunnerAlive[i]=false;
                BeginTrial((int)practiceTrial);
                screen=Screen.Controls;
            }
        if (GUI.Button(new Rect(390,365,180,38),"Volver al menú",buttonStyle)) screen=Screen.Title;
    }

    private void PrepareRopeRound()
    {
        ResetEliminations();
        ropeTurn=0;
        ShuffleRope(ropePeriods);
        ropeSlots=new RopeRider[2+rivalBots];
        int place=0;
        for(int slot=0;slot<ropeSlots.Length;slot++)
            if(RiderAlive(slot)) ropeSlots[slot].place=place++;
        ResetRotation();
    }

    private void ResetRotation()
    {
        ropePhase=0;
        ropeChecked=false;
        for(int slot=0;slot<ropeSlots.Length;slot++)
        {
            if(slot>=2)
                ropeSlots[slot].decision=(isPractice ? specialists[slot-2] || Random.value < .92f+.075f*craft[slot-2]
                    : mistakeAt[slot-2]!=ropeTurn)
                    ? Random.Range(.64f,.78f) : .95f;
        }
    }

    private void UpdateRopeRound(Keyboard keys,float dt)
    {
        float period=RotationSeconds;
        float previous=ropePhase;
        ropePhase+=dt/period;
        if(previous<.55f && ropePhase>=.55f) Chime(1.4f);
        bool contact=!ropeChecked && ropePhase>=RopeContact;
        for(int slot=0;slot<ropeSlots.Length;slot++){
            if(!RiderAlive(slot))continue;
            ref var rider=ref ropeSlots[slot];
            bool press=slot==0?Pressed(keys,Key.Space)||Pressed(keys,Key.W)
                :slot==1?Pressed(keys,Key.Enter)||Pressed(keys,Key.UpArrow)
                :previous<rider.decision && ropePhase>=rider.decision;
            if(press && !rider.jumped){
                rider.jumped=true;
                rider.jumpAge=0;
            }
            if(contact){
                float contactAge=rider.jumpAge+Mathf.Max(0,(RopeContact-previous)*period);
                if(!rider.jumped || contactAge>=JumpDuration-.04f) EliminateRider(slot);
            }
            if(rider.jumped){
                rider.jumpAge+=dt;
                float t=Mathf.Clamp01(rider.jumpAge/JumpDuration);
                rider.height=1.5f*Mathf.Sin(Mathf.PI*t);
                if(t>=1){rider.jumped=false;rider.height=0;}
            }
        }
        if(contact)ropeChecked=true;
        if(!playerAlive[0] && !playerAlive[1]) { CompleteTrial(false,"La cuerda alcanzó al último jugador."); return; }
        if(ropePhase<1f) return;
        if(++ropeTurn==RopeTurns) CompleteTrial(true,"Dieciocho vueltas superadas. Los supervivientes dejan la pasarela.");
        else { float excess=(ropePhase-1f)*period; ResetRotation(); ropePhase=excess/RotationSeconds; }
    }

    private void TimingCaption(Rect position,string text)
    {
        GUI.color=new Color(.055f,.075f,.105f);
        GUI.Label(new Rect(position.x+1,position.y+1,position.width,position.height),text,smallStyle);
        GUI.color=Color.white;
        GUI.Label(position,text,smallStyle);
    }

    private void DrawRopeRound()
    {
        TimingCaption(new Rect(150,453,660,30),$"Vuelta {ropeTurn+1} de {RopeTurns}");
        if(isPractice && GUI.Button(new Rect(14,64,150,31),"Volver al menú")) screen=Screen.Title;
    }

    private void ResetEliminations()
    {
        riderOutAt=new float[2+rivalBots];
        System.Array.Fill(riderOutAt,float.NegativeInfinity);
    }

    internal static Vector2 TowerCenter(int tower,float now) =>
        new Vector2((tower-1)*5.8f,tower==1?1.25f*Mathf.Sin(now*.72f):0);
    internal static float RoofHeight(int tower)=>tower==1?1.05f:tower==2?.55f:.08f;
    internal static int Roof(Vector2 pos,float now)
    {
        for(int t=0;t<3;t++){
            Vector2 d=pos-TowerCenter(t,now);
            if(Mathf.Abs(d.x)<=2.30f && Mathf.Abs(d.y)<=(t==1?2.35f:3.2f)) return t;
        }
        if(pos.x>=-3.52f && pos.x<=-2.40f && Mathf.Abs(pos.y-2.55f)<=.40f)return 0;
        return -1;
    }
    internal const int FinalHealth=4;
    internal enum FinalItem { None, Baton, Shield, Fork, Knife, Glass }
    internal static readonly FinalItem[] FinalStock={
        FinalItem.Baton,FinalItem.Shield,FinalItem.Fork,FinalItem.Knife,FinalItem.Glass,FinalItem.Shield
    };
    internal static string ItemName(int item)=>(FinalItem)item switch {
        FinalItem.Baton=>"Bastón",FinalItem.Shield=>"Escudo",FinalItem.Fork=>"Tenedor",
        FinalItem.Knife=>"Cuchillo",FinalItem.Glass=>"Vaso",_=>"Sin objeto"
    };
    private bool[] supplies;
    private void PrepareFinal()
    {
        ResetEliminations();
        champion=-1; towers=LivingHumans==2;
        supplies=new bool[FinalStock.Length];
        System.Array.Fill(supplies,true);
        finalists=new Finalist[2+rivalBots];
        int rank=0;
        for(int i=0;i<finalists.Length;i++){
            if(!RiderAlive(i)) continue;
            int tower=rank%3;
            float angle=(rank/3)*2.4f+(i==1?1f:0);
            finalists[i]=new Finalist{hp=FinalHealth, facing=Vector2.right,
                pos=towers?TowerCenter(tower,0)+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*1.35f:
                new Vector2(5.6f*Mathf.Cos(rank*2.4f),3.2f*Mathf.Sin(rank*2.4f)),
                nextAttack=.8f+.08f*(rank%8)};
            rank++;
        }
    }
    internal static Vector2 SupplyPosition(int n,bool towers,float trialTime){
        int column=n%3;
        if(towers)return TowerCenter(column,trialTime)+new Vector2(0,n<3?-1.8f:1.8f);
        return new Vector2((column-1)*4f,n<3?-1.8f:1.4f);
    }
    internal static int NearestFinalOpponent(Finalist[] cast,int i,System.Predicate<int> alive){
        int best=-1;float distance=float.PositiveInfinity;
        for(int j=0;j<cast.Length;j++){
            if(j==i || !alive(j))continue;
            float d=(cast[i].pos-cast[j].pos).sqrMagnitude;if(d<distance){distance=d;best=j;}
        }
        return best;
    }
    private static void Strike(Finalist[] finalists,int i,int j,bool push,float trialTime,System.Action<int> eliminate,System.Action<float> sound,bool audible)
    {
        ref var a=ref finalists[i];
        a.pushing=push; a.attack=.32f; a.nextAttack=trialTime+(push?.9f:.66f);
        if(j<0) return;
        ref var b=ref finalists[j];
        Vector2 offset=b.pos-a.pos;
        bool boosted=a.item!=0 && a.item!=(int)FinalItem.Shield;
        if(offset.magnitude>(boosted?2.15f:1.65f) || b.dodge>0 || b.airborne>.25f) return;
        Vector2 dir=offset.sqrMagnitude>.001f?offset.normalized:a.facing;
        b.velocity=dir*(push?10f:3.6f); b.hurt=.27f;
        if(!push){int damage=boosted?2:1;if(b.item==(int)FinalItem.Shield){damage=0;b.item=0;} b.hp-=damage;}
        if(audible)sound?.Invoke(push?.75f:.56f);
        if(b.hp<=0) eliminate(j);
    }
    internal static void StepFinalist(Finalist[] finalists,int i,int rival,bool towers,float trialTime,float dt,bool[] supplies,
        bool human,Vector2 direction,bool jump,bool dodge,bool attack,bool push,bool run,float courage,float skill,bool guarded,
        System.Action<int> eliminate,System.Action<float> sound,bool audible){
        ref var f=ref finalists[i];Vector2 target=finalists[rival].pos;
        if(!human){
                float distance=Vector2.Distance(f.pos,target);
                if(f.hp<=2 && f.hurt>0 && !towers && courage<.5f) target=f.pos+(f.pos-target).normalized*2f;
                if(f.item==0 && distance>2f){
                    
                    float best=guarded?5f:3.8f;
                    for(int n=0;n<supplies.Length;n++){
                        if(!supplies[n])continue;
                        float cost=Vector2.Distance(f.pos,SupplyPosition(n,towers,trialTime))-(guarded && FinalStock[n]==FinalItem.Shield?1.1f:0);
                        if(cost<best){best=cost; target=SupplyPosition(n,towers,trialTime);}
                    }
                }
                int roof=Roof(f.pos,trialTime), other=Roof(target,trialTime);
                if(towers && roof>=0 && other>=0 && other!=roof)
                    target=TowerCenter(roof+(other>roof?1:-1),trialTime);
                direction=(target-f.pos).normalized;
                jump=towers && roof>=0 && Roof(f.pos+direction*.65f,trialTime)<0;
                attack=distance<1.55f; push=towers && attack && courage>.58f && Random.value<.35f;
                dodge=(finalists[rival].attack>0 || finalists[rival].windup) && distance<2 && skill>.6f;
                run=distance>2;
            }
            int standing=Roof(f.pos,trialTime-dt);
            if(towers && standing==1 && f.airborne<=0) f.pos+=TowerCenter(1,trialTime)-TowerCenter(1,trialTime-dt);
            f.running=run && direction.sqrMagnitude>.01f;f.pickup-=dt;
            f.hurt=Mathf.Max(0,f.hurt-dt); f.attack=Mathf.Max(0,f.attack-dt); f.recovery-=dt; f.dodge-=dt;
            if(direction.sqrMagnitude>.01f) f.facing=direction;
            if(jump && f.airborne<=0 && f.hurt<=0){
                f.airborne=.68f;f.takeoffHeight=towers?RoofHeight(standing):.05f;
            }
            if(dodge && f.recovery<=0){f.dodge=.25f; f.recovery=human?1.45f:Mathf.Lerp(1.8f,1.2f,skill);f.velocity=f.facing*7f;}
            if(!human && (attack || push) && trialTime>=f.nextAttack && !f.windup && f.hurt<=0){
                f.windup=true; f.pushing=push; f.commitAt=trialTime+Mathf.Lerp(.54f,.22f,.4f*courage+.6f*skill);
                if(audible)sound?.Invoke(.81f);
            }
            if(f.windup){
                direction*=.2f;
                if(f.hurt>0){f.windup=false;f.nextAttack=trialTime+.4f;}
                else if(trialTime>=f.commitAt){f.windup=false;Strike(finalists,i,rival,f.pushing,trialTime,eliminate,sound,audible);}
            }else if(human && (attack || push) && trialTime>=f.nextAttack && f.hurt<=0) Strike(finalists,i,rival,push,trialTime,eliminate,sound,audible);
            Vector2 step=direction*(f.hurt>0?.8f:run||f.airborne>0?5.2f:3.8f)+f.velocity;
            f.pos+=step*dt; f.velocity*=Mathf.Exp(-4*dt);f.airborne=Mathf.Max(0,f.airborne-dt);
            if(towers && f.airborne<=0 && Roof(f.pos,trialTime)<0){eliminate(i);return;}
            if(!towers){
                f.pos.x=Mathf.Clamp(f.pos.x,-7,7);f.pos.y=Mathf.Clamp(f.pos.y,-4.2f,4.2f);
                // The banquet table occupies the north side of the hall.
                if(Mathf.Abs(f.pos.x)<4.8f) f.pos.y=Mathf.Min(f.pos.y,2.15f);
            }
            for(int n=0;n<supplies.Length;n++) if(supplies[n] && Vector2.Distance(f.pos,SupplyPosition(n,towers,trialTime))<.82f){
                supplies[n]=false; f.pickup=.30f; f.item=(int)FinalStock[n];if(human)sound?.Invoke(1.4f);
            }
    }
    private void UpdateFinal(Keyboard keys,float dt){
        for(int i=0;i<finalists.Length;i++){
            if(!RiderAlive(i))continue;
            int rival=NearestFinalOpponent(finalists,i,RiderAlive);if(rival<0)break;
            bool human=i<2;var input=controls[human?i:0];
            StepFinalist(finalists,i,rival,towers,trialTime,dt,supplies,human,human?ArenaView.GroundInput(input.Direction(keys)):Vector2.zero,
                human&&Pressed(keys,input.Action),human&&Pressed(keys,input.FinalDodge),human&&Pressed(keys,input.FinalAttack),human&&Pressed(keys,input.FinalPush),
                human&&keys[input.Run].isPressed,human?0:nerve[i-2],human?0:craft[i-2],!human && (temperament[i-2]==Temperament.Prudente || temperament[i-2]==Temperament.Temeroso),
                EliminateRider,Chime,human || rival<2);
        }
        int count=0;
        for(int i=0;i<finalists.Length;i++) if(RiderAlive(i)){count++;champion=i;}
        if(count<=1){
            if(count==0)champion=-1;
            if(champion>=0 && champion<2)playerWon[champion]=true;
            CompleteTrial(champion>=0 && champion<2,champion<0?"La arena quedó vacía.":WinnerTitle());
        }
    }
    private void DrawFinal()
    {
        for(int i=0;i<humanCount;i++)
            DrawHealth(humanCount==1?480:290+i*380,430,i,playerAlive[i]?finalists[i].hp:0,ItemName(finalists[i].item),FinalHealth);
    }

    private void DrawWelcome()
    {
        string line=phaseTime<4f ? $"Guardia: «Bienvenidos. Hoy entran {(lanMenu?LanArena.Count:humanCount+rivalBots)} participantes. Ocho pruebas. Miren arriba»."
            : phaseTime<8f ? "Las luces se encienden dentro de la alcancía. Nerea susurra: «¿Cuánto vale que uno de nosotros no vuelva?»"
            : phaseTime<12f ? "Guardia: «El premio espera a quienes lleguen al final. Tras la primera prueba podrán votar si continúan»."
            : "Se abre el dormitorio. «Primera prueba: avancen con luz verde. En cuanto la muñeca se gire, quédense quietos».";
        Fill(new Rect(54,385,852,115),new Color(.025f,.035f,.065f,.94f));
        Label(new Rect(78,390,804,75),line,bodyStyle);
        Label(new Rect(80,462,800,27),"DORMITORIO   ·   ESPACIO para saltar la cinemática",smallStyle);
    }

    private string WinnerTitle()=>champion>=2 ? $"PARTICIPANTE {champion+humanCount-1:000} · GANADOR" : $"J{champion+1} · GANADOR";

    private const float ExitDuration=12f;

    private void DrawVictory()
    {
        Fill(new Rect(0,0,960,43),new Color(.02f,.03f,.045f,.96f));
        Fill(new Rect(0,421,960,119),new Color(.02f,.03f,.045f,.96f));
        string line=phaseTime<3 ? "Suena la campana final. En el palco se apagan las luces."
            : phaseTime<6 ? "Un guardia acompaña al ganador hasta la limusina negra."
            : phaseTime<8.2f ? "El ganador sube al asiento trasero." : WinnerTitle();
        Label(new Rect(50,430,860,57),line,phaseTime<8.2f?bodyStyle:titleStyle);
        Label(new Rect(70,490,820,30),"ESPACIO para pasar al desenlace",smallStyle);
    }
}
