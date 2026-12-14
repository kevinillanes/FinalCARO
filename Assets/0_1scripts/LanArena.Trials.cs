using System;
using UnityEngine;
using Random=UnityEngine.Random;

internal sealed partial class LanArena
{
    internal static readonly float[] Durations={0,PixelSurvivalGame.RedLightDuration,48,PixelSurvivalGame.DoorSeconds,22,27,PixelSurvivalGame.BridgeDuration,PixelSurvivalGame.RopeDuration,90};
    private readonly PixelSurvivalGame.CarouselSpin carouselSpin=new PixelSurvivalGame.CarouselSpin();
    internal bool DoorsOpen=>Round==3 && TimeLeft<=Durations[3];
    internal float Elapsed=>Durations[Round]-TimeLeft;
    private const float CarouselPlayerSpeed = 5.5f * PixelSurvivalGame.CarouselSpeedMultiplier;
    internal const int CookieSteps=80;
    private readonly float[] airborne=new float[Count];
    private readonly float[] ropePeriods=new float[PixelSurvivalGame.RopeTurns];
    private int beat;
    private static Vector2[] Entries=>PixelSurvivalGame.CarouselDoors;
    internal int Occupants(int door){
        int count=0;
        // Confirmed seats survive disconnects until Spin resets the doors.
        for(int i=0;i<Count;i++)if(Progress[i]==door+1)count++;
        return count;
    }
    private bool[] specialists;
    private int nightLeader;
    private int[] mistakeAt;
    private static float Skill(int i)=>(i*43%101)/100f;
    private void SetupTrial(){
        beat=0;Array.Clear(airborne,0,Count);
        int rank=0, humans=0,all=0;
        for(int i=0;i<Count;i++)if(Life[i]>0){all++;if(Human(i))humans++;}
        nightLeader=Round==4 ? PixelSurvivalGame.AssignNightAttackers(Hostile,
            i=>Life[i]>0 && !Human(i),Skill,sharedFood?ally:-1,-1) : -1;
        specialists=PixelSurvivalGame.SelectSpecialists(Count,Round,humans,
            i=>Life[i]>0 && !Human(i) && (Round!=4 || !Hostile[i]),Skill);
        if(Round==6 || Round==7)
            mistakeAt=PixelSurvivalGame.MistakeSchedule(specialists,Round==6?8:PixelSurvivalGame.RopeTurns,i=>Life[i]>0 && !Human(i));
        int allies=0,opponents=0;
        for(int i=0;i<Count;i++){
            if(Life[i]==0)continue;
            if(Round==2)Pos[i]=new Vector2(-6.875f+(i%12)*1.25f,-8.85f+i/12*1.95f);
            if(Round==5){
                Hostile[i]=!Human(i) && !specialists[i];
                int seat=Hostile[i]?opponents++:allies++;
                Pos[i]=new Vector2((Hostile[i]?1:-1)*(2.1f+seat*1.25f),1.5f);
            }
            if(Round==7)Pos[i]=new Vector2((rank-(all-1)*.5f)*1.15f,0);
            if(Round==8){
                Vector2 circle=new Vector2(Mathf.Cos(rank*2.4f),Mathf.Sin(rank*2.4f));
                Pos[i]=Towers?PixelSurvivalGame.TowerCenter(rank%3,0)+circle*1.25f:Vector2.Scale(circle,new Vector2(5.6f,2.8f));
                Life[i]=PixelSurvivalGame.FinalHealth;fighters[i]=new PixelSurvivalGame.Finalist{hp=Life[i],pos=Pos[i],facing=Vector2.right,nextAttack=.8f+.08f*(rank%8)};
            }
            rank++;
        }
        if(Round==8){duelTime=0;Array.Fill(items,true);Supplies=(byte)((1<<items.Length)-1);}
        if(Round==3)Spin();
        if(Round==5){Meter=42;tugTiming.Reset();}
        if(Round==7)PixelSurvivalGame.ShuffleRope(ropePeriods);
    }
    private int closedPair;
    internal int GroupSize=>Array.Find(Doors,size=>size>0);
    private void RotateRiders(){
        Meter=carouselSpin.Angle(TimeLeft-Durations[3]);
        for(int i=0;i<Count;i++){
            float a=i*2.4f+Meter*Mathf.Deg2Rad;
            Pos[i]=new Vector2(Mathf.Sin(a),Mathf.Cos(a))*(1.2f+i%5*.48f);
        }
    }
    private void Spin(){
        Stage++;TimeLeft=Durations[3]+carouselSpin.Begin(Stage);Array.Clear(Progress,0,Count);
        RotateRiders();
        int living=0,humans=0;
        for(int i=0;i<Count;i++)if(Life[i]>0){living++;if(Human(i))humans++;}
        byte size=(byte)PixelSurvivalGame.CarouselGroupSize(Stage,GroupSize,living,humans);
        closedPair=PixelSurvivalGame.PickClosedPair(Stage==1?0:closedPair);
        for(int d=0;d<Doors.Length;d++)Doors[d]=(closedPair & (1<<d))==0?size:(byte)0;
        for(int i=0;i<Count;i++){
            think[i]=Skill(i)>=.78f ? Random.Range(.1f,.6f) : Random.Range(.2f,3.5f);
        }
    }
    private void SimulateTrial(float dt){
        if(Round==3 && !DoorsOpen){
            TimeLeft=Mathf.Max(Durations[3],TimeLeft-dt);
            RotateRiders();
            return;
        }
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
                if((!specialists[i] || Life[i]>1) && Random.value<.18f-.08f*Skill(i))Life[i]--;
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
        for(int i=0;i<Count;i++)if(Progress[i]>0){
            roomUsage[Progress[i]-1]++;
        }
        for(int i=0;i<Count;i++){
            if(Life[i]==0)continue;
            bool human=Human(i);
            if(Progress[i]>0){
                int current=Progress[i]-1;
                if(human && (pending[i]&1)!=0 && roomUsage[current]<Doors[current]){
                    roomUsage[current]--;Progress[i]=0;
                }
                continue;
            }
            if(human){
                Pos[i]+=ArenaView.GroundInput(intent[i])*dt*CarouselPlayerSpeed;
                Pos[i]=PixelSurvivalGame.CarouselBounds(Pos[i]);
                if((pending[i]&1)==0)continue;
            }else if(Elapsed<think[i])continue;
            int available=0;
            for(int n=0;n<Doors.Length;n++)
                if(roomUsage[n]<Doors[n])available|=1<<n;
            int door=PixelSurvivalGame.ClosestFreeDoor(Pos[i],available);
            if(door<0)continue;
            if(!human){
                float speed=Skill(i)>=.78f ? 6.8f : 2.8f*PixelSurvivalGame.CarouselSpeedMultiplier;
                Pos[i]=Vector2.MoveTowards(Pos[i],Entries[door],dt*speed);
            }
            if(Vector2.Distance(Pos[i],Entries[door])<=1.65f){
                roomUsage[door]++;
                Progress[i]=(byte)(door+1);
                Pos[i]=Entries[door];
            }
        }
        if(TimeLeft>0)return false;
        for(int i=0;i<Count;i++){
            int room=Progress[i]-1;
            if(room<0 || roomUsage[room]!=Doors[room])Life[i]=0;
        }
        if(Stage>=3)return true;
        Spin();return false;
    }
    private readonly TugTiming tugTiming=new TugTiming();
    private float remoteNeedle,remoteTarget;
    internal float TugNeedle=>Hosting?tugTiming.Angle:remoteNeedle;
    internal float TugTarget=>Hosting?tugTiming.Target:remoteTarget;
    private bool TugGame(float dt){
        tugTiming.Advance(Elapsed);
        int humans=0;for(int i=0;i<4;i++)if(Human(i)&&Life[i]>0)humans++;
        for(int i=0;i<Count;i++){
            if(Life[i]==0)continue;
            if(Human(i)){
                if((pending[i]&1)==0 || !tugTiming.Pull(i,i==0?dt:Mathf.Max(dt,.075f)))continue;
                Meter+=9f/humans;
            }else if((think[i]-=dt)<=0){Meter+=(Hostile[i]?-1:1)*Random.Range(.22f,.49f);think[i]=Random.Range(1.4f,2.2f);}
        }
        Meter=Mathf.Clamp(Meter-.45f*dt,0,100);
        if(TimeLeft>0 && Meter>0 && Meter<100)return false;
        for(int i=0;i<Count;i++)if(Hostile[i]==(Meter>=60))Life[i]=0;
        return true;
    }
    private bool JumpRope(float dt){
        float prev=Meter;
        float remaining=(beat+1-prev)*ropePeriods[beat];
        Meter=dt>=remaining && beat+1<PixelSurvivalGame.RopeTurns
            ? beat+1+(dt-remaining)/ropePeriods[beat+1]
            : prev+dt/ropePeriods[beat];
        bool contact=Mathf.FloorToInt(Meter+.17f)>Mathf.FloorToInt(prev+.17f);
        for(int i=0;i<Count;i++){
            if(Life[i]==0)continue;
            float phase=Mathf.Repeat(Meter,1);
            if(!Human(i) && (prev==0 || (int)Meter!=(int)prev))
                think[i]=mistakeAt[i]!=(int)Meter?Random.Range(.64f,.75f):.95f;
            bool jump=Human(i)?(pending[i]&1)!=0:phase>=think[i] && (phase<.83f || contact && think[i]<.83f);
            if(jump && airborne[i]<=0)airborne[i]=PixelSurvivalGame.JumpDuration;
            if(contact && airborne[i]<=.04f)Life[i]=0;
            airborne[i]=Mathf.Max(0,airborne[i]-dt);
            Progress[i]=(byte)Mathf.RoundToInt(airborne[i]*100);
        }
        beat=Mathf.FloorToInt(Meter);
        return beat>=PixelSurvivalGame.RopeTurns;
    }
    private readonly PixelSurvivalGame.Finalist[] fighters=new PixelSurvivalGame.Finalist[Count];
    private readonly bool[] items=new bool[PixelSurvivalGame.FinalStock.Length];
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
                (keys&2)!=0,(keys&4)!=0,(keys&1)!=0,(keys&8)!=0,human && running[i],(i*31%101)/100f,Skill(i),i%3==0,Eliminate,null,false);
        }
        Supplies=0;for(int n=0;n<items.Length;n++)if(items[n])Supplies|=(byte)(1<<n);
        int living=0;
        for(int i=0;i<Count;i++){
            if(!Alive(i))continue;
            var f=fighters[i];Life[i]=(byte)Math.Max(0,f.hp);Pos[i]=f.pos;
            int motion=f.hurt>0?4:f.attack>0?(f.pushing?8:12):f.pickup>0?16:f.running?20:0;
            Progress[i]=(byte)((f.item<<5)|motion);Effect[i]=(byte)(f.airborne*100);
            if(Alive(i))living++;
        }
        return living<=1;
    }
}
