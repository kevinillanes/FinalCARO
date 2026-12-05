using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class PixelSurvivalGame
{
    internal const int RopeTurns = 20;
    internal struct RopeRider
    {
        public int place;
        public bool jumped;
        public float height, jumpAt, decision;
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
    private const float RopeDuration=29.4f;
    private readonly float[] targetPhase=new float[2];
    private readonly string[] dialResult=new string[2];
    private float RotationSeconds=>1.75f-(1.75f*RopeTurns-RopeDuration)*2f*ropeTurn/(RopeTurns*(RopeTurns-1));
    private float SuccessWidth=>.125f-.03f*ropeTurn/(RopeTurns-1);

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
        Label(new Rect(180,205,600,60),practiceTrial==Trial.Rope?"Veinte vueltas. Cada participante responde por su salto.":"Un tirón por vuelta. Pulsa en el arco blanco. El centro da más fuerza.",bodyStyle);
        for (int n=1;n<=2;n++)
            if (GUI.Button(new Rect(185+(n-1)*305,285,285,55),n==1?"UN JUGADOR":"DOS JUGADORES",buttonStyle))
            {
                StartGame(n);
                isPractice=true;
                for(int i=6;i<rivalBots;i++) botRunnerAlive[i]=false;
                BeginTrial((int)practiceTrial);
            }
        if (GUI.Button(new Rect(390,365,180,38),"Volver al menú",buttonStyle)) screen=Screen.Title;
    }

    private void PrepareRopeRound()
    {
        ResetEliminations();
        ropeTurn=0;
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
        for(int p=0;p<2;p++){
            ResetDial(p);

            dialResult[p]="";
        }
        for(int slot=0;slot<ropeSlots.Length;slot++)
        {
            ropeSlots[slot].jumped=false;
            ropeSlots[slot].height=0;
            if(slot>=2)
                ropeSlots[slot].decision=Random.value < .94f+.045f*craft[slot-2]
                    ? Random.Range(.64f,.78f) : .95f;
        }
    }

    private void UpdateRopeRound(Keyboard keys,float dt)
    {
        float period=RotationSeconds;
        float previous=ropePhase;
        ropePhase+=dt/period;
        if(previous<.47f && ropePhase>=.47f) Chime(1.5f);
        if(!ropeChecked)
        {
            for(int slot=0;slot<ropeSlots.Length;slot++)
            {
                if(!RiderAlive(slot) || ropeSlots[slot].jumped) continue;
                bool press=slot==0 ? Pressed(keys,Key.Space)||Pressed(keys,Key.W)
                    : slot==1 ? Pressed(keys,Key.Enter)||Pressed(keys,Key.UpArrow)
                    : ropePhase>=ropeSlots[slot].decision;
                if(!press) continue;
                if(slot<2){
                    // Accept the mark visible when the press was made, including a sweep between rendered frames.
                    float error=DialError(slot,previous,Mathf.Min(ropePhase,RopeContact));
                    if(error>SuccessWidth*.5f || previous>=RopeContact){dialResult[slot]="TROPIEZO";EliminateRider(slot);continue;}
                    bool perfect=error<=SuccessWidth*.18f;
                    dialResult[slot]=perfect?"¡PERFECTO!":"CORRECTO";Chime(perfect?1.85f:1.28f);
                } else if(ropeSlots[slot].decision>=RopeContact || previous>=RopeContact) continue;
                ropeSlots[slot].jumped=true;
                ropeSlots[slot].jumpAt=Mathf.Min(ropePhase,.70f);
            }
            if(ropePhase>=RopeContact)
            {
                for(int slot=0;slot<ropeSlots.Length;slot++)
                    if(RiderAlive(slot) && !ropeSlots[slot].jumped) EliminateRider(slot);
                ropeChecked=true;
            }
        }
        for(int i=0;i<ropeSlots.Length;i++)
            if(ropeSlots[i].jumped)
            {
                float t=Mathf.InverseLerp(ropeSlots[i].jumpAt,1f,ropePhase);
                ropeSlots[i].height=1.5f*Mathf.Sin(Mathf.PI*t);
            }
        if(!playerAlive[0] && !playerAlive[1]) { CompleteTrial(false,"La cuerda alcanzó al último jugador."); return; }
        if(ropePhase<1f) return;
        if(++ropeTurn==RopeTurns) CompleteTrial(true,"Veinte vueltas superadas. Los supervivientes dejan la pasarela.");
        else { float excess=(ropePhase-1f)*period; ResetRotation(); ropePhase=excess/RotationSeconds; }
    }

    private readonly float[] dialTurn=new float[2], dialSign=new float[2];
    // Angles are in turns, clockwise from twelve o'clock. Both ends of each
    // sweep are six o'clock, so starting the next beat never moves the needle.
    private const float DialStart=.5f, DialTarget=.875f;
    private float DialPosition(int p,float time)
    {
        float t=Mathf.Clamp01(time), sign=dialSign[p], turn=dialTurn[p];
        float goal=sign>0?DialTarget:DialTarget-1;
        float peak=targetPhase[p];
        if(t>=peak) return Mathf.Lerp(goal,DialStart+sign,Mathf.InverseLerp(peak,1,t));
        if(turn>=1) return Mathf.Lerp(DialStart,goal,t/peak);
        float corner=DialStart-sign*.11f;
        if(t<turn) return Mathf.Lerp(DialStart,corner,t/turn);
        return Mathf.Lerp(corner,goal,Mathf.InverseLerp(turn,peak,t));
    }

    private void ResetDial(int p)
    {
        dialSign[p]=Random.value<.5f?-1:1;
        dialTurn[p]=Random.value<.48f?Random.Range(.14f,.24f):1f;
        targetPhase[p]=Random.Range(.59f,.73f);
    }

    private float DialError(int p,float previous,float current)
    {
        float closest=Mathf.Clamp(targetPhase[p],previous,current);
        return Mathf.Abs(Mathf.DeltaAngle(DialPosition(p,closest)*360,DialTarget*360))/360;
    }

    private Vector2 DialCenter(int p)=>new Vector2(humanCount==1?480:320+p*320,380);

    private void DrawTimingDial(Vector2 c,int p,float phase,float width)
    {
        GUI.DrawTexture(new Rect(c.x-45,c.y-45,90,90),DialFace(width));
        var matrix=GUI.matrix;
        var pivot=new Vector3(c.x,c.y,0);
        var rotation=Quaternion.Euler(0,0,360*DialPosition(p,phase));
        GUI.matrix=matrix*Matrix4x4.TRS(pivot,rotation,Vector3.one)*Matrix4x4.Translate(-pivot);
        Fill(new Rect(c.x-2,c.y-44,4,30),new Color(.39f,.025f,.055f));
        Fill(new Rect(c.x-1.4f,c.y-44,2.8f,29),new Color(1,.12f,.15f));
        GUI.matrix=matrix;

        var cap=new Rect(c.x-27,c.y-9,54,18);
        Fill(cap,new Color(.84f,.86f,.88f));
        Fill(new Rect(cap.x+1,cap.y+1,52,16),new Color(.045f,.05f,.065f));
        if(dialKeyStyle==null)dialKeyStyle=new GUIStyle(smallStyle){fontSize=11,fontStyle=FontStyle.Bold,wordWrap=false,padding=new RectOffset()};
        GUI.Label(cap,p==0?"ESPACIO":"ENTER",dialKeyStyle);
    }
    private GUIStyle dialKeyStyle;

    private readonly Texture2D[] dialFaces=new Texture2D[32];
    private Texture2D DialFace(float width){
        int key=Mathf.RoundToInt(width*200);
        if(dialFaces[key]!=null)return dialFaces[key];
        const int size=144;
        var pixels=new Color32[size*size];
        for(int y=0;y<size;y++)
        for(int x=0;x<size;x++){
            float dx=x-71.5f,dy=y-71.5f;
            float r=Mathf.Sqrt(dx*dx+dy*dy);
            float angle=Mathf.Atan2(dx,dy)/(2*Mathf.PI);
            float error=Mathf.Abs(Mathf.DeltaAngle(angle*360,DialTarget*360))/360;
            bool target=error<=key/400f;
            bool perfect=error<=key*.18f/200;
            float half=perfect?5.8f:target?4.6f:1.25f;
            float distance=Mathf.Abs(r-65);
            if(distance>half+1.5f)continue;
            Color ink=distance>half?new Color(.09f,.10f,.12f):target?Color.white:new Color(.68f,.70f,.72f);
            ink.a=Mathf.Clamp01(half+1.5f-distance);
            pixels[y*size+x]=ink;
        }
        var tex=new Texture2D(size,size,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        tex.SetPixels32(pixels);tex.Apply(false,true);return dialFaces[key]=tex;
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
        int displays=humanCount;
        for(int p=0;p<displays;p++){
            Vector2 c=DialCenter(p);
            DrawTimingDial(c,p,ropePhase,SuccessWidth);
            TimingCaption(new Rect(c.x-120,425,240,28),$"J{p+1} · {(playerAlive[p]?dialResult[p]:"FUERA")} · {(p==0?"ESPACIO":"ENTER")}");
        }
        TimingCaption(new Rect(95,455,770,30),$"Pulsa sobre el arco blanco · Centro: perfecto · Vuelta {ropeTurn+1}/{RopeTurns} · {Mathf.CeilToInt(Mathf.Max(0,RopeDuration-trialTime))} s");
        if(isPractice && GUI.Button(new Rect(12,12,122,31),"Volver al menú")) screen=Screen.Title;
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
    private bool[] supplies;
    private void PrepareFinal()
    {
        ResetEliminations();
        champion=-1; towers=LivingHumans==2;
        supplies=new[]{true,true,true};
        finalists=new Finalist[2+rivalBots];
        int rank=0;
        for(int i=0;i<finalists.Length;i++){
            if(!RiderAlive(i)) continue;
            int tower=rank%3;
            float angle=(rank/3)*2.4f+(i==1?1f:0);
            finalists[i]=new Finalist{hp=4, facing=Vector2.right,
                pos=towers?TowerCenter(tower,0)+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*1.35f:
                new Vector2(5.6f*Mathf.Cos(rank*2.4f),3.2f*Mathf.Sin(rank*2.4f)),
                nextAttack=.8f+.08f*(rank%8)};
            rank++;
        }
    }
    private Vector2 SupplyPosition(int n)=>towers?TowerCenter(n,trialTime):new Vector2((n-1)*4f,-1.4f);
    private int NearestOpponent(int i)
    {
        int best=-1;float distance=float.PositiveInfinity;
        for(int j=0;j<finalists.Length;j++){
            if(i==j || !RiderAlive(j)) continue;
            float d=(finalists[i].pos-finalists[j].pos).sqrMagnitude;
            if(d<distance){distance=d;best=j;}
        }
        return best;
    }
    private void Strike(int i,int j,bool push)
    {
        ref var a=ref finalists[i];
        a.pushing=push; a.attack=.32f; a.nextAttack=trialTime+(push?.9f:.66f);
        if(j<0) return;
        ref var b=ref finalists[j];
        Vector2 offset=b.pos-a.pos;
        if(offset.magnitude>(a.item==1?2.15f:1.65f) || b.dodge>0 || b.airborne>.25f) return;
        Vector2 dir=offset.sqrMagnitude>.001f?offset.normalized:a.facing;
        b.velocity=dir*(push?10f:3.6f); b.hurt=.27f;
        if(!push){int damage=a.item==1?2:1;if(b.item==2){damage=0;b.item=0;} b.hp-=damage;}
        if(i<2 || j<2) Chime(push?.75f:.56f);
        if(b.hp<=0) EliminateRider(j);
    }
    private void UpdateFinal(Keyboard keys,float dt)
    {
        for(int i=0;i<finalists.Length;i++){
            if(!RiderAlive(i)) continue;
            ref var f=ref finalists[i]; int rival=NearestOpponent(i);
            if(rival<0) break;
            Vector2 target=finalists[rival].pos;
            bool human=i<2;
            Vector2 direction; bool jump, dodge, attack, push,run;
            if(human){
                var input=controls[i];
                direction=ArenaView.GroundInput(input.Direction(keys));
                jump=Pressed(keys,input.Action); dodge=Pressed(keys,input.Dodge);
                attack=Pressed(keys,input.Attack); push=Pressed(keys,input.Push);
                run=keys[input.Dodge].isPressed;
            }else{
                float distance=Vector2.Distance(f.pos,target);
                if(f.hp<=2 && f.hurt>0 && !towers && nerve[i-2]<.5f) target=f.pos+(f.pos-target).normalized*2f;
                if(f.item==0 && distance>2f){
                    bool guarded=temperament[i-2]==Temperament.Prudente || temperament[i-2]==Temperament.Temeroso;
                    float best=guarded?5f:3.8f;
                    for(int n=0;n<3;n++){
                        if(!supplies[n])continue;
                        float cost=Vector2.Distance(f.pos,SupplyPosition(n))-(guarded && n==1?1.1f:0);
                        if(cost<best){best=cost; target=SupplyPosition(n);}
                    }
                }
                int roof=Roof(f.pos,trialTime), other=Roof(target,trialTime);
                if(towers && roof>=0 && other>=0 && other!=roof)
                    target=TowerCenter(roof+(other>roof?1:-1),trialTime);
                direction=(target-f.pos).normalized;
                jump=towers && roof>=0 && Roof(f.pos+direction*.65f,trialTime)<0;
                attack=distance<1.55f; push=towers && attack && nerve[i-2]>.58f && Random.value<.35f;
                dodge=(finalists[rival].attack>0 || finalists[rival].windup) && distance<2 && craft[i-2]>.6f;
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
            if(dodge && f.recovery<=0){f.dodge=.25f; f.recovery=1.45f;f.velocity=f.facing*7f;}
            if(!human && (attack || push) && trialTime>=f.nextAttack && !f.windup && f.hurt<=0){
                f.windup=true; f.pushing=push; f.commitAt=trialTime+.24f+.26f*(1f-nerve[i-2]);
                if(rival<2)Chime(.81f);
            }
            if(f.windup){
                direction*=.2f;
                if(f.hurt>0){f.windup=false;f.nextAttack=trialTime+.4f;}
                else if(trialTime>=f.commitAt){f.windup=false;Strike(i,rival,f.pushing);}
            }else if(human && (attack || push) && trialTime>=f.nextAttack && f.hurt<=0) Strike(i,rival,push);
            Vector2 step=direction*(f.hurt>0?.8f:run||f.airborne>0?5.2f:3.8f)+f.velocity;
            f.pos+=step*dt; f.velocity*=Mathf.Exp(-4*dt);f.airborne=Mathf.Max(0,f.airborne-dt);
            if(towers && f.airborne<=0 && Roof(f.pos,trialTime)<0){EliminateRider(i);continue;}
            if(!towers){
                f.pos.x=Mathf.Clamp(f.pos.x,-7,7);f.pos.y=Mathf.Clamp(f.pos.y,-4.2f,4.2f);
                // The banquet table occupies the north side of the hall.
                if(Mathf.Abs(f.pos.x)<4.8f) f.pos.y=Mathf.Min(f.pos.y,2.15f);
            }
            for(int n=0;n<3;n++) if(supplies[n] && Vector2.Distance(f.pos,SupplyPosition(n))<.82f){
                supplies[n]=false; f.pickup=.30f; f.item=n==1?2:1;if(human)Chime(1.4f);
            }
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
        Fill(new Rect(30,376,900,120),new Color(.035f,.05f,.09f,.96f));
        string health="";
        for(int i=0;i<humanCount;i++) health+=$"   J{i+1} · {(playerAlive[i]?finalists[i].hp+" vidas":"fuera")} · {(finalists[i].item==1?"arma":finalists[i].item==2?"escudo":"sin objeto")}";
        Label(new Rect(40,378,880,112),(towers?"AZOTEAS · Salta entre torres":"CENA · Sobrevive al último duelo")+health+
            "\nJ1 WASD · F golpe · G empujón · Espacio salto · Mayús esquiva/carrera"+
            (humanCount==2?"\nJ2 Flechas · Punto golpe · Coma empujón · Enter salto · Mayús der. esquiva/carrera":"")+
            "\nPasa sobre un objeto para recogerlo. Gana el último en pie.",smallStyle);
    }

    private void DrawWelcome()
    {
        string line=phaseTime<4f ? $"Guardia: «Bienvenidos. Hoy entran {humanCount+rivalBots} participantes. Ocho pruebas. Miren arriba»."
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
