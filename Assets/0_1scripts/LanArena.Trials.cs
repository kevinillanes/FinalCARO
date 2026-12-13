using System;
using UnityEngine;
using Random=UnityEngine.Random;

internal sealed partial class LanArena
{
    internal static readonly float[] Durations={0,48,48,22,22,27,45,34.2f,90};
    internal float Elapsed=>Durations[Round]-TimeLeft;
    internal const int CookieSteps=80;
    private readonly float[] airborne=new float[Count];
    private int beat;
    private static Vector2[] Entries=>PixelSurvivalGame.CarouselDoors;
    internal int Occupants(int door){
        int count=0;
        for(int i=0;i<Count;i++)if(Life[i]>0 && Progress[i]==door+1)count++;
        return count;
    }
    private void SetupTrial(){
        beat=0;Array.Clear(airborne,0,Count);
        int rank=0, humans=0,all=0;
        for(int i=0;i<Count;i++)if(Life[i]>0){all++;if(Human(i))humans++;}
        int allies=Math.Max(humans,(all+1)/2);
        for(int i=0;i<Count;i++){
            if(Life[i]==0)continue;
            if(Round==2)Pos[i]=new Vector2(-6.875f+(i%12)*1.25f,-8.85f+i/12*1.95f);
            if(Round==5){
                Hostile[i]=rank>=allies;
                int seat=Hostile[i]?rank-allies:rank;
                Pos[i]=new Vector2((Hostile[i]?1:-1)*(2.1f+seat*1.25f),1.5f);
            }
            if(Round==7)Pos[i]=new Vector2((rank-(all-1)*.5f)*1.15f,0);
            if(Round==8){
                Vector2 circle=new Vector2(Mathf.Cos(rank*2.4f),Mathf.Sin(rank*2.4f));
                Pos[i]=Towers?PixelSurvivalGame.TowerCenter(rank%3,0)+circle*1.25f:Vector2.Scale(circle,new Vector2(5.6f,2.8f));
                Life[i]=4;fighters[i]=new PixelSurvivalGame.Finalist{hp=4,pos=Pos[i],facing=Vector2.right,nextAttack=.8f+.08f*(rank%8)};
            }
            rank++;
        }
        if(Round==8)Array.Fill(items,true);
        if(Round==3)Spin();
        if(Round==5)Meter=42;
    }
    private void Spin(){
        Stage++;TimeLeft=Durations[3];Array.Clear(Progress,0,Count);
        int living = 0;
        foreach (byte hp in Life) if (hp > 0) living++;
        Array.Fill(Doors,(byte)PixelSurvivalGame.CarouselGroupSize(Stage,Doors[0],living));
        for(int i=0;i<Count;i++){
            float a=i*2.4f;Pos[i]=new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(1.2f+i%5*.48f);
            think[i]=Random.Range(4f,11f);
        }
    }
    private void SimulateTrial(float dt){
        TimeLeft=Round==8?TimeLeft-dt:Mathf.Max(0,TimeLeft-dt);
        bool finished=false;
        switch(Round){
            case 2: finished=Cookies(dt);break;
            case 3: finished=Rooms(dt);break;
            case 5: finished=TugGame(dt);break;
            case 7: finished=JumpRope(dt);break;
            case 8: finished=Duel(dt);break;
        }
        if(!Array.Exists(Life,h=>h>0)){Begin(End);return;}
        if(finished)Begin(Round+1);
    }
    private bool Cookies(float dt){
        bool waiting=false;
        for(int i=0;i<Count;i++){
            if(Life[i]==0 || Progress[i]>=CookieSteps)continue;
            if(Human(i)){
                if(choices[i]==5)Progress[i]=CookieSteps;
                if(choices[i]==6)Life[i]=0;
                waiting|=Life[i]>0 && Progress[i]<CookieSteps;
            }else if((think[i]-=dt)<=0){
                Progress[i]=(byte)Math.Min(CookieSteps,Progress[i]+4);think[i]=Random.Range(.3f,.9f);
                if(Random.value<.07f)Life[i]--;
            }
        }
        if(!waiting)for(int i=0;i<Count;i++)if(Life[i]>0 && Progress[i]<CookieSteps){waiting=true;break;}
        if(waiting)return false;
        for(int i=0;i<Count;i++)if(Progress[i]<CookieSteps)Life[i]=0;
        return true;
    }
    private readonly int[] roomUsage=new int[9];
    private bool Rooms(float dt){
        Array.Clear(roomUsage,0,roomUsage.Length);
        for(int i=0;i<Count;i++)if(Life[i]>0 && Progress[i]>0)roomUsage[Progress[i]-1]++;
        for(int i=0;i<Count;i++){
            if(Life[i]==0)continue;
            if(Elapsed<4){
                float a=i*2.4f+Elapsed;Pos[i]=new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(1.2f+i%5*.48f);continue;
            }
            bool human=Human(i);
            if(Progress[i]>0){
                if(human && (pending[i]&1)!=0){roomUsage[Progress[i]-1]--;Progress[i]=0;}
                continue;
            }
            if(human){
                Pos[i]+=ArenaView.GroundInput(intent[i])*dt*5.5f;
                Pos[i]=new Vector2(Mathf.Clamp(Pos[i].x,-9.5f,9.5f),Mathf.Clamp(Pos[i].y,-7,7));
                if((pending[i]&1)==0)continue;
            }else if(Elapsed<think[i])continue;
            int door=-1;float best=float.MaxValue;
            for(int n=0;n<Doors.Length;n++){
                if(roomUsage[n]>=Doors[n])continue;
                float cost=Vector2.Distance(Pos[i],Entries[n]);
                if(!human)cost-=roomUsage[n]*1.3f;
                if(!human)cost+=((i*7+n*17)%13)*.35f;
                if(cost<best){door=n;best=cost;}
            }
            if(door<0)continue;
            if(!human)Pos[i]=Vector2.MoveTowards(Pos[i],Entries[door],dt*2.8f);
            if(Vector2.Distance(Pos[i],Entries[door])<1.65f){roomUsage[door]++;Progress[i]=(byte)(door+1);Pos[i]=Entries[door];}
        }
        if(TimeLeft>0)return false;
        var full=new bool[Doors.Length];for(int d=0;d<full.Length;d++)full[d]=Occupants(d)==Doors[d];
        for(int i=0;i<Count;i++)if(Progress[i]==0 || !full[Progress[i]-1])Life[i]=0;
        if(Stage>=3)return true;
        Spin();return false;
    }
    internal static float DialAngle(float t)=>180+360*Mathf.PingPong(t/2.2f,1);
    private bool TugGame(float dt){
        int humans=0;for(int i=0;i<4;i++)if(Human(i)&&Life[i]>0)humans++;
        for(int i=0;i<Count;i++){
            if(Life[i]==0)continue;
            if(Human(i)){
                int sweep=1+Mathf.FloorToInt(Elapsed/2.2f);
                if((pending[i]&1)==0 || Progress[i]==sweep || Mathf.Abs(Mathf.DeltaAngle(DialAngle(Elapsed),315))>36)continue;
                Progress[i]=(byte)sweep;Meter+=9f/humans;
            }else if((think[i]-=dt)<=0){Meter+=(Hostile[i]?-1:1)*Random.Range(.22f,.49f);think[i]=Random.Range(1.4f,2.2f);}
        }
        Meter=Mathf.Clamp(Meter-.45f*dt,0,100);
        if(TimeLeft>0 && Meter>0 && Meter<100)return false;
        for(int i=0;i<Count;i++)if(Hostile[i]==(Meter>=60))Life[i]=0;
        return true;
    }
    private bool JumpRope(float dt){
        float prev=Meter;
        Meter+=dt/PixelSurvivalGame.RopePeriod(beat);
        bool contact=Mathf.FloorToInt(Meter+.17f)>Mathf.FloorToInt(prev+.17f);
        for(int i=0;i<Count;i++){
            if(Life[i]==0)continue;
            float phase=Mathf.Repeat(Meter,1);
            if(!Human(i) && (beat==0 && think[i]>.99f || (int)Meter!=(int)prev))
                think[i]=Random.value<.96f?Random.Range(.64f,.78f):.95f;
            bool jump=Human(i)?(pending[i]&1)!=0:phase>=think[i] && phase<.83f;
            if(jump && airborne[i]<=0)airborne[i]=PixelSurvivalGame.JumpDuration;
            if(contact && airborne[i]<=.04f)Life[i]=0;
            airborne[i]=Mathf.Max(0,airborne[i]-dt);
            Progress[i]=(byte)Mathf.RoundToInt(airborne[i]*100);
        }
        beat=Mathf.FloorToInt(Meter);
        return beat>=PixelSurvivalGame.RopeTurns;
    }
    private readonly PixelSurvivalGame.Finalist[] fighters=new PixelSurvivalGame.Finalist[Count];
    private readonly bool[] items=new bool[3];
    private float duelTime;
    private bool Alive(int i)=>Life[i]>0;
    private void Eliminate(int i)=>Life[i]=0;
    private bool Duel(float dt){
        duelTime+=dt;
        for(int i=0;i<Count;i++){
            if(!Alive(i))continue;
            int rival=PixelSurvivalGame.NearestFinalOpponent(fighters,i,Alive);
            if(rival<0)break;
            bool human=Human(i);int keys=human?pending[i]:0;
            PixelSurvivalGame.StepFinalist(fighters,i,rival,Towers,duelTime,dt,items,human,human?ArenaView.GroundInput(intent[i]):Vector2.zero,
                (keys&2)!=0,(keys&4)!=0,(keys&1)!=0,(keys&8)!=0,human && running[i],(i*31%101)/100f,(i*43%101)/100f,i%3==0,Eliminate,null,false);
        }
        Supplies=0;for(int n=0;n<3;n++)if(items[n])Supplies|=(byte)(1<<n);
        int living=0;
        for(int i=0;i<Count;i++){
            if(!Alive(i))continue;
            var f=fighters[i];Life[i]=(byte)Math.Max(0,f.hp);Pos[i]=f.pos;Progress[i]=(byte)(f.item | (f.hurt>0?4:f.attack>0?(f.pushing?8:12):f.pickup>0?16:f.running?20:0));Effect[i]=(byte)(f.airborne*100);
            if(Alive(i))living++;
        }
        return living<=1;
    }
}
