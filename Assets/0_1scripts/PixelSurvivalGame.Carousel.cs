using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class PixelSurvivalGame
{
    private enum CarouselPhase { Spinning, Doors, Count }
    private const int CarouselRounds = 3;
    public const float DoorSeconds = 11f;
    internal sealed class CarouselSpin
    {
        private float firstStop, stop, speed;
        internal float Begin(int round)
        {
            if(round==1) stop=Random.Range(0f,360f);
            // Exclude the previous stop and, on the last turn, the first one too.
            float travel;
            do { travel=Random.Range(70f,290f); }
            while(round==3 && Mathf.Abs(Mathf.DeltaAngle(firstStop,stop+travel))<70f);
            stop=Mathf.Repeat(stop+travel,360f);
            if(round==1) firstStop=stop;
            float duration=Random.Range(2f,5.5f);
            speed=travel/duration;
            return duration;
        }
        internal float Angle(float remaining)=>Mathf.Repeat(stop-speed*Mathf.Max(0,remaining),360f);
    }
    private readonly CarouselSpin carouselSpin=new CarouselSpin();
    internal const float CarouselSpeedMultiplier = 1.25f;
    private float CarouselBotSpeed(int i) => (2.6f + 1.7f * nerve[i]) * CarouselSpeedMultiplier;
    private const float Reach = 1.65f;
    // Ordered from the left foreground, across the back wall, to the right foreground.
    internal static readonly Vector2[] CarouselDoors = {
        new Vector2(-11,-5), new Vector2(-11,1.25f), new Vector2(-9.5f,7.5f),
        new Vector2(-4.75f,7.5f), new Vector2(0,7.5f), new Vector2(4.75f,7.5f),
        new Vector2(9.5f,7.5f), new Vector2(11,1.25f), new Vector2(11,-5)
    };
    internal static Vector2 CarouselBounds(Vector2 p) =>
        new Vector2(Mathf.Clamp(p.x,-11.4f,11.4f),Mathf.Clamp(p.y,-7.5f,7.8f));

    internal static int ClosestFreeDoor(Vector2 position, int available)
    {
        int best=-1;
        float distance=float.PositiveInfinity;
        for(int d=0;d<CarouselDoors.Length;d++){
            if((available & (1<<d))==0) continue;
            float gap=(CarouselDoors[d]-position).sqrMagnitude;
            if(gap<distance){best=d;distance=gap;}
        }
        return best;
    }
    private CarouselPhase carouselPhase;
    private int carouselRound;
    private readonly int[] capacity = new int[CarouselDoors.Length];
    private float carouselClock, carouselAngle, nextNote;
    private int[] carouselRoom;
    private readonly int[] roomCount = new int[CarouselDoors.Length];
    private readonly string[] doorNotice = new string[2];
    private readonly float[] noticeUntil = new float[2];
    private string carouselReport;

    private void PrepareCarousel()
    {
        carouselRoom = new int[2+rivalBots];
        carouselRound = 0;
        StartCarouselSpin();
    }

    internal static int CarouselGroupSize(int round, int previous, int living,int humans)
    {
        // Seven entrances are open. Scale capacity with the actual crowd, including
        // between spins, so neither a fixed seat limit nor oversized groups wipe it out.
        int open=CarouselDoors.Length-2;
        int size=Mathf.Max(2,(living+1)/open);
        return Mathf.Min(size,Mathf.Max(1,living));
    }

    private int carouselSize, closedPair;

    internal static int PickClosedPair(int previous)
    {
        // One equally likely choice per unordered pair, excluding the last spin.
        int n=CarouselDoors.Length;
        int pick=Random.Range(0,n*(n-1)/2-(previous==0?0:1));
        for(int a=0;a<n;a++)
        for(int b=a+1;b<n;b++){
            int pair=(1<<a)|(1<<b);
            if(pair!=previous && pick--==0)return pair;
        }
        throw new System.InvalidOperationException("No carousel door pair available");
    }

    private void StartCarouselSpin()
    {
        carouselRound++;
        carouselSize=CarouselGroupSize(carouselRound,carouselSize,LivingHumans + RemainingRivals(),LivingHumans);
        closedPair=PickClosedPair(carouselRound==1?0:closedPair);
        for(int d=0;d<capacity.Length;d++)capacity[d]=(closedPair & (1<<d))==0?carouselSize:0;
        System.Array.Fill(carouselRoom,-1);
        System.Array.Clear(roomCount,0,roomCount.Length);
        System.Array.Clear(noticeUntil,0,noticeUntil.Length);
        carouselPhase = CarouselPhase.Spinning;
        carouselClock = carouselSpin.Begin(carouselRound);
        carouselAngle = carouselSpin.Angle(carouselClock);
        nextNote = 0f;
        PlaceCarouselRiders();
    }

    private void PlaceCarouselRiders()
    {
        int index = 0, living = LivingHumans + RemainingRivals();
        for (int slot=0; slot<carouselRoom.Length; slot++)
        {
            if (slot<2 && !playerAlive[slot] || slot>=2 && !botRunnerAlive[slot-2]) continue;
            int rings=living>32 ? 3 : 2;
            int ring=index%rings;
            int inRing=(living+rings-1-ring)/rings;
            float angle = (carouselAngle + 360f*(index/rings + ring*.5f)/inRing)*Mathf.Deg2Rad;
            float radius=3.65f-ring*1.05f;
            Vector2 pos = new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*radius;
            if (slot<2) finalPosition[slot]=pos;
            else botPosition[slot-2]=pos;
            index++;
        }
    }

    private void UpdateCarousel(Keyboard k, float dt)
    {
        int previousSecond=Mathf.CeilToInt(carouselClock);
        carouselClock -= dt;
        if (carouselPhase==CarouselPhase.Count)
        {
            if (carouselClock<=0) StartCarouselSpin();
            return;
        }
        if (carouselPhase==CarouselPhase.Spinning)
        {
            carouselAngle = carouselSpin.Angle(carouselClock);
            PlaceCarouselRiders();
            nextNote -= dt;
            if (nextNote<=0) { Chime(1f + .16f*(Mathf.CeilToInt(carouselClock*2)%3)); nextNote=.5f; }
            if (carouselClock<=0) OpenCarouselDoors();
            return;
        }
        // Accept input from the last visible frame before counting.
        if (carouselClock<=3 && Mathf.CeilToInt(carouselClock)<previousSecond) Chime(.8f);
        for (int p=0; p<humanCount; p++)
        {
            if (!playerAlive[p]) continue;
            Vector2 motion = p==0
                ? new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0))
                : new Vector2((k.rightArrowKey.isPressed?1:0)-(k.leftArrowKey.isPressed?1:0),(k.upArrowKey.isPressed?1:0)-(k.downArrowKey.isPressed?1:0));
            playerMoving[p] = carouselRoom[p]<0 && motion.sqrMagnitude>0;
            if (playerMoving[p])
            {
                Vector2 moved=finalPosition[p]+ArenaView.GroundInput(motion)*dt*5.6f*CarouselSpeedMultiplier;
                Vector2 start=finalPosition[p];
                finalPosition[p]=ArenaView.SlidePastColumn(start,CarouselBounds(moved),false);
            }
            if (Pressed(k,p==0?Key.Space:Key.Enter)) UseCarouselDoor(p);
        }
        UpdateCarouselBots(dt);
        if (carouselClock<=0) { CountCarouselRooms(); return; }
    }

    private void OpenCarouselDoors()
    {
        carouselPhase=CarouselPhase.Doors;
        carouselClock=DoorSeconds;
        for (int i=0;i<rivalBots;i++)
        {
            if (!botRunnerAlive[i]) continue;
            botClock[i] = .12f + (1f-craft[i])*.55f;
        }
        Chime(.65f);
    }

    private int NearestCarouselDoor(Vector2 position)
    {
        int nearest=-1;
        float best=Reach*Reach;
        for (int d=0;d<CarouselDoors.Length;d++)
        {
            float distance=(position-CarouselDoors[d]).sqrMagnitude;
            if (distance<=best) { nearest=d; best=distance; }
        }
        return nearest;
    }

    private bool CarouselGroupsReady()
    {
        for(int p=0;p<humanCount;p++)
            if(playerAlive[p] && !CarouselConfirmed(carouselRoom[p])) return false;
        int inside=0, places=0;
        for(int d=0;d<capacity.Length;d++)
        {
            if(roomCount[d]!=0 && roomCount[d]!=capacity[d]) return false;
            inside+=roomCount[d];
            places+=capacity[d];
        }
        return inside==Mathf.Min(LivingHumans+RemainingRivals(),places);
    }

    private bool CarouselConfirmed(int door)=>door>=0 && capacity[door]>0 && roomCount[door]==capacity[door];

    private bool SetCarouselRoom(int slot,int room)
    {
        int old=carouselRoom[slot];
        if(old==room) return true;
        if(CarouselConfirmed(old))return false;
        if(room>=0 && roomCount[room]>=capacity[room]) return false;
        if(old>=0) roomCount[old]--;
        carouselRoom[slot]=room;
        if(room>=0) roomCount[room]++;
        return true;
    }

    private void UseCarouselDoor(int p)
    {
        int old=carouselRoom[p];
        if (old>=0)
        {
            if(!SetCarouselRoom(p,-1))return;
            finalPosition[p]=Vector2.MoveTowards(CarouselDoors[old],Vector2.zero,.85f);
            Chime(.9f);
            return;
        }
        int room=NearestCarouselDoor(finalPosition[p]);
        if (room>=0 && SetCarouselRoom(p,room)) { Chime(1.4f); return; }
        doorNotice[p]=room<0?"Acércate al umbral iluminado":capacity[room]==0?$"Puerta {room+1} cerrada":"Puerta llena · busca otra";
        noticeUntil[p]=trialTime+1.25f;
    }

    private void UpdateCarouselBots(float dt)
    {
        for (int i=0;i<rivalBots;i++)
        {
            int slot=i+2;
            if (!botRunnerAlive[i] || carouselRoom[slot]>=0) continue;
            if ((botClock[i]-=dt)>0) continue;
            int target=ChooseCarouselDoor(i);
            Vector2 threshold;
            if(target>=0) threshold=CarouselDoors[target];
            else
            {
                // Even when every place is claimed, approach the doors and watch for a vacancy.
                int nearest=-1;
                for(int d=0;d<CarouselDoors.Length;d++)
                    if(capacity[d]>0 && (nearest<0 || (botPosition[i]-CarouselDoors[d]).sqrMagnitude<(botPosition[i]-CarouselDoors[nearest]).sqrMagnitude)) nearest=d;
                if(nearest<0)continue;
                Vector2 inward=-CarouselDoors[nearest].normalized;
                threshold=CarouselDoors[nearest]+inward*(1.15f+.22f*(i%3))+new Vector2(-inward.y,inward.x)*((i%5)-2)*.31f;
            }
            Vector2 start=botPosition[i],path=threshold-start;
            float along=Mathf.Clamp01(-Vector2.Dot(start,path)/Mathf.Max(.0001f,path.sqrMagnitude));
            Vector2 waypoint=threshold;
            if((start+path*along).sqrMagnitude<1.32f*1.32f)
            {
                Vector2 side=new Vector2(-threshold.y,threshold.x).normalized;
                waypoint=side*(Vector2.Dot(start,side)<0?-1.8f:1.8f);
            }
            float speed=craft[i]>=.78f ? 6.8f : CarouselBotSpeed(i);
            botPosition[i]=ArenaView.SlidePastColumn(start,Vector2.MoveTowards(start,waypoint,dt*speed),true);
            if (target>=0 && (botPosition[i]-threshold).sqrMagnitude<=Reach*Reach)
                SetCarouselRoom(slot,target);
        }
    }

    private int ChooseCarouselDoor(int bot)
    {
        int available=0;
        for(int d=0;d<capacity.Length;d++)
            if(roomCount[d]<capacity[d]) available|=1<<d;
        return ClosestFreeDoor(botPosition[bot],available);
    }

    private void CountCarouselRooms()
    {
        string failure=null;
        for (int p=0;p<humanCount;p++)
        {
            if (!playerAlive[p]) continue;
            int door=carouselRoom[p];
            if(CarouselConfirmed(door))continue;
            playerAlive[p]=false;
            if (door<0) failure=$"J{p+1} quedó fuera cuando se cerraron las puertas.";
            else
                failure=$"Puerta {door+1}: había {roomCount[door]}. Se necesitaban exactamente {capacity[door]}.";
        }
        int before=RemainingRivals();
        for (int i=0;i<rivalBots;i++)
        {
            int d=carouselRoom[i+2];
            if (botRunnerAlive[i] && !CarouselConfirmed(d)) botRunnerAlive[i]=false;
        }
        if (ally>=0 && !botRunnerAlive[ally]) { ally=-1; share=doubleCross=false; }
        carouselPhase=CarouselPhase.Count;
        carouselReport=$"Grupos comprobados · {before-RemainingRivals()} rivales eliminados";
        if (LivingHumans==0) { CompleteTrial(false,failure); return; }
        if (carouselRound==CarouselRounds) { CompleteTrial(true,"Tres vueltas superadas. Se abre el pasillo hacia las literas."); return; }
        carouselClock=3f;
        Chime(1.7f);
    }

    private void DrawCarousel()
    {
        Color panel=new Color(.035f,.045f,.09f,.94f);
        if (carouselPhase==CarouselPhase.Doors) stage25D.DrawCarouselMarkers(roomCount,capacity,smallStyle,humanCount,carouselRoom);
        Fill(new Rect(178,9,604,45),panel);
        var roundRect=new Rect(182,9,120,44);
        string roundText=$"VUELTA {carouselRound}/{CarouselRounds}";
        Label(roundRect,roundText,FitLine(roundRect,roundText,smallStyle,ref fittedCaption));
        string call=carouselPhase==CarouselPhase.Doors ? (CarouselGroupsReady() ? "GRUPOS LISTOS" : $"GRUPOS DE {carouselSize}")
            : carouselPhase==CarouselPhase.Count ? "GRUPO CORRECTO" : "EL CARRUSEL ESTÁ GIRANDO";
        Label(new Rect(306,9,476,44),call,titleStyle);
        if (carouselPhase!=CarouselPhase.Doors)
        {
            Fill(new Rect(165,433,630,52),panel);
            Label(new Rect(172,436,616,45),carouselPhase==CarouselPhase.Count?carouselReport:"Escucha la música. Las puertas se abrirán al parar.",bodyStyle);
            return;
        }
        for (int p=0;p<humanCount;p++)
        {
            if (!playerAlive[p]) continue;
            int door=carouselRoom[p];
            int near=NearestCarouselDoor(finalPosition[p]);
            string action;
            if (door>=0)
            {
                int missing=capacity[door]-roomCount[door];
                action=CarouselConfirmed(door)
                    ? $"Puerta {door+1} · Grupo confirmado · {roomCount[door]}/{capacity[door]}"
                    : $"Puerta {door+1} · {roomCount[door]}/{capacity[door]} · Faltan {missing}";
            }
            else if (noticeUntil[p]>trialTime) action=doorNotice[p];
            else if(near>=0 && capacity[near]==0) action=$"Puerta {near+1} cerrada";
            else if(near>=0 && roomCount[near]>=capacity[near]) action="Puerta llena · busca otra";
            else if(near>=0) action=$"Puerta {near+1} · {roomCount[near]}/{capacity[near]}";
            else continue;
            float x=humanCount==1?250:20+p*468;
            Fill(new Rect(x,463,440,35),panel);
            Label(new Rect(x+4,463,432,35),$"J{p+1}   {action}",smallStyle);
        }
    }
}
