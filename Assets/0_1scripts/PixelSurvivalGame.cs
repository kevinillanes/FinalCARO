using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>A small, self-contained pixel survival game with local co-op and bot rivals.</summary>
public sealed partial class PixelSurvivalGame : MonoBehaviour
{
    private enum Screen { Title, Kidnap, Round, Result, Insider, Betrayal, Ending, GameOver, Vote, Interlude, Exit, Welcome, Practice, Victory, Controls }
    internal enum Trial { RedLight, Cookie, Carousel, Night, Tug, Bridge, Rope, Final }

    private static readonly string[] TrialNames =
    {
        "LUZ ROJA, LUZ VERDE", "LA GALLETA", "EL CARRUSEL", "NOCHE EN LAS LITERAS", "TIRA Y AFLOJA", "EL PUENTE DE CRISTAL", "LA CUERDA GIRATORIA", "LA ÚLTIMA RONDA"
    };
    private static readonly string[] StoryCards =
    {
        "Nerea: «Guarda el número de tu tarjeta. Aquí hasta tu nombre tiene precio».",
        "La minivan negra se detiene. Un guardia hace una seña para que suban.",
        "Los últimos concursantes suben. Los guardias miran hacia la calle.",
        "La minivan arranca. Nadie les dice adónde van."
    };
    private int rivalBots;
    private Screen screen = Screen.Title;
    private int humanCount = 1;
    private int trialIndex;
    private float phaseTime;
    private float trialTime;
    internal const byte RedStrikeLimit=2;
    private int redStrikes1;
    private int redStrikes2;
    private float[] runner = new float[2];
    private int[] botStrikes = new int[11];
    private bool[] botRunnerAlive = new bool[11];
    private float tugProgress;
    private int[] bridgeStep = new int[2];
    private readonly bool[] bridgeRight = new bool[2];
    private int[] bridgeMistakes = new int[2];
    private bool[,] safeBridge = new bool[8, 2];
    private Vector2[] finalPosition = new Vector2[2];
    private Vector2[] botPosition = new Vector2[11];
    private bool[] playerAlive = new bool[2];
    private bool[] playerWon = new bool[2];
    private bool lightsGreen = true;
    private float lightClock;
    private readonly bool[] redHeld = new bool[2];
    private bool insiderTrusted;
    private bool insiderRouteRevealed;
    private bool insiderBetrayed;
    private string resultMessage = "";
    private Texture2D pixel;
    private float[] jumpTimer = new float[2];

    private bool[] playerMoving = new bool[2];
    private int shotTarget = -1;
    private int shotBotTarget = -1;
    private int killedPlayer = -1;
    private float shotTimer;

    private AudioSource cueSpeaker;
    private AudioClip cueTone;
    private AudioClip victoryTone, lossTone, impactTone;
    private GUIStyle titleStyle, bodyStyle, buttonStyle, smallStyle;
    private GUIStyle survivorNumber, survivorLabel;
    private static readonly Color SurvivorMint=new Color(.34f,1f,.76f);
    private AudioSource arenaAir;
    private AudioClip airLoop;
    private float uiScale = 1f;
    private CampaignStage25D stage25D;
    private FinishArea arrival = new FinishArea();
    [SerializeField] private GameObject leftTree, rightTree;
    private Texture2D menuBackdrop;

    private void Awake()
    {
        cueSpeaker = gameObject.AddComponent<AudioSource>();
        cueSpeaker.playOnAwake = false;
        cueTone = AudioClip.Create("Señal de la arena", 4800, 1, 24000, false);
        float[] samples = new float[4800];
        for (int i=0;i<samples.Length;i++)
        {
            float t=i/24000f;
            samples[i]=Mathf.Sin(2*Mathf.PI*420*t)*Mathf.Clamp01(t*140)*Mathf.Exp(-t*22)*.22f;
        }
        cueTone.SetData(samples,0);
        victoryTone=ArenaCue("Paso libre",330,415,554);
        lossTone=ArenaCue("Cierre de puertas",247,196,147);
        impactTone=ArenaCue("Impacto",126,69);
        pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        pixel.SetPixel(0, 0, Color.white);
        pixel.Apply();
        pixel.filterMode = FilterMode.Point;
        arenaAir=gameObject.AddComponent<AudioSource>();
        arenaAir.loop=true;arenaAir.playOnAwake=false;arenaAir.volume=0;
        const int rate=12000;
        var wind=new float[rate*4];var weather=new System.Random(41);float low=0;
        for(int i=0;i<wind.Length;i++){
            low=.96f*low+.04f*((float)weather.NextDouble()*2-1);
            float phase=i/(float)wind.Length;
            wind[i]=(low+.032f*Mathf.Sin(phase*2*Mathf.PI*220))*(.45f+.35f*Mathf.Sin(phase*Mathf.PI)*Mathf.Sin(phase*Mathf.PI));
        }
        airLoop=AudioClip.Create("Aire del recinto",wind.Length,1,rate,false);
        airLoop.SetData(wind,0);arenaAir.clip=airLoop;
        stage25D = GetComponent<CampaignStage25D>();
        if (stage25D == null) stage25D = gameObject.AddComponent<CampaignStage25D>();
        stage25D.SetFinishTrees(leftTree,rightTree);
        menuBackdrop=Resources.Load<Texture2D>("Backgrounds/Fondo_Cuartos");
    }

    private void OnDestroy()
    {
        ApplyPause(false);backgroundHost?.Dispose();CloseLan();
        if(tugDial!=null)Destroy(tugDial);

        if (pixel != null) Destroy(pixel);
        foreach(var texture in cookieFaces) if(texture!=null) Destroy(texture);
        if (cueTone != null) Destroy(cueTone);
        Destroy(airLoop);
        Destroy(victoryTone); Destroy(lossTone); Destroy(impactTone);
    }

    private void Chime(float pitch)
    {
        cueSpeaker.pitch = pitch;
        cueSpeaker.PlayOneShot(cueTone);
    }

    private static AudioClip ArenaCue(string label,params int[] notes)
    {
        const int rate=24000, beat=3000;
        float[] sound=new float[notes.Length*beat];
        for(int i=0;i<sound.Length;i++)
        {
            float t=(i%beat)/(float)rate;
            float a=notes[i/beat]*2*Mathf.PI*t;
            sound[i]=(.19f*Mathf.Sin(a)+.045f*Mathf.Sin(a*2))*Mathf.Min(1,t*180)*Mathf.Exp(-t*40);
        }
        var clip=AudioClip.Create(label,sound.Length,1,rate,false);
        clip.SetData(sound,0);
        return clip;
    }

    private void LateUpdate()
    {
        if(lanMenu){PresentNetwork();return;}
        if (stage25D == null) return;
        float stageProgress = trialIndex == (int)Trial.Tug ? tugProgress : trialIndex == (int)Trial.RedLight ? runner[0] : trialIndex == (int)Trial.Bridge ? bridgeStep[0] : finalPosition[0].x;
        float stageProgress2 = trialIndex == (int)Trial.RedLight ? runner[1] : trialIndex == (int)Trial.Bridge ? bridgeStep[1] : finalPosition[1].x;
        Vector2 visualPlayerOne = trialIndex == (int)Trial.RedLight ? new Vector2(runner[0], 0f) : finalPosition[0];
        Vector2 visualPlayerTwo = trialIndex == (int)Trial.RedLight ? new Vector2(runner[1], 0f) : finalPosition[1];
        int shotVictim = shotTarget >= 0 ? shotTarget : shotBotTarget >= 0 ? shotBotTarget + 2 : -1;
        stage25D.Towers=towers;
        stage25D.Arrival = arrival;
        stage25D.TrackLanes=raceLane;stage25D.RivalLane=bullyLane;
        var view=screen==Screen.Controls?Screen.Interlude:screen;
        stage25D.Present((int)view, trialIndex, humanCount, screen == Screen.Round ? trialTime : phaseTime, stageProgress, stageProgress2, lightsGreen,
            shotVictim, jumpTimer[0], jumpTimer[1], playerMoving[0], playerMoving[1], visualPlayerOne, visualPlayerTwo, botPosition,
            playerAlive, botRunnerAlive, bridgeRight, nightHostile, knownGlass, safeBridge, tugAllies);
        if ((Trial)trialIndex == Trial.Carousel && stage25D.HasCarousel)
            stage25D.ShowCarousel(carouselAngle, carouselRoom, roomCount, capacity, humanCount,
                finalPosition, botPosition, botRunnerAlive, carouselPhase == CarouselPhase.Doors, playerMoving,playerAlive);
        if (view == Screen.Round || view == Screen.Interlude || view == Screen.GameOver || view == Screen.Result)
        {
            if ((Trial)trialIndex == Trial.Rope) stage25D.ShowRopeRound(ropePhase, ropeSlots, humanCount, playerAlive, botRunnerAlive,riderOutAt);
            if ((Trial)trialIndex == Trial.Final) stage25D.ShowFinal(finalists,towers,supplies,trialTime,humanCount,playerAlive,botRunnerAlive,riderOutAt);
            if ((Trial)trialIndex == Trial.Bridge) stage25D.ShowGlassFalls(bridgeFallAt, trialTime);
        }
        if(screen==Screen.Victory || screen==Screen.Ending) stage25D.ShowWinners(screen==Screen.Ending ? ExitDuration : phaseTime,champion,humanCount);
        if(screen==Screen.Round && (Trial)trialIndex==Trial.Cookie)
            stage25D.ShowSugarDoors(cookiePlayer,chosenDoor,doorReveal);
        if(screen==Screen.Round && (Trial)trialIndex==Trial.RedLight)
            stage25D.ShowTrackRival(shoveTarget>=0,bullyWindup,staggerUntil,trialTime,botRunnerAlive[0]);
        if(screen==Screen.Round && ((Trial)trialIndex==Trial.RedLight || (Trial)trialIndex==Trial.Night || (Trial)trialIndex==Trial.Bridge))
            stage25D.ShowCrowdShoves(lastShove,lastShoved,trialTime,nightHostile);
        stage25D.RevealContestants(humanCount);
    }

    private void Update()
    {
        TickBackgroundHost();
        if(Keyboard.current?.escapeKey.wasPressedThisFrame==true)TogglePause();
        if(paused && !lanMenu)return;
        if(lanMenu){UpdateLan();return;}
        float dt = Time.deltaTime;
        bool outdoors=screen==Screen.Round && ((Trial)trialIndex==Trial.RedLight || (Trial)trialIndex==Trial.Rope || (Trial)trialIndex==Trial.Final && towers);
        if(outdoors && !arenaAir.isPlaying)arenaAir.Play();
        arenaAir.volume=Mathf.MoveTowards(arenaAir.volume,outdoors?.38f:0,dt);
        if(!outdoors && arenaAir.volume<=0 && arenaAir.isPlaying)arenaAir.Stop();
        if(screen==Screen.Victory)
        {
            phaseTime+=dt;
            if(phaseTime>=ExitDuration || (phaseTime>1.5f && Keyboard.current?.spaceKey.wasPressedThisFrame==true)) screen=champion>=2?Screen.GameOver:Screen.Ending;
            return;
        }
        if (screen == Screen.Interlude)
        {
            phaseTime += dt;
            if (phaseTime >= 6f || (phaseTime > .5f && Keyboard.current?.spaceKey.wasPressedThisFrame == true)) { screen = Screen.Controls; phaseTime = 0f; }
            return;
        }
        if (screen == Screen.Kidnap || screen == Screen.Welcome)
        {
            phaseTime += dt;
            Keyboard cutsceneKeys = Keyboard.current;
            float duration = screen == Screen.Welcome ? 16f : 12f;
            if (phaseTime >= duration || (phaseTime > .5f && cutsceneKeys?.spaceKey.wasPressedThisFrame == true))
            {
                if (screen == Screen.Welcome) { BeginTrial(0); screen=Screen.Controls; }
                else { screen = Screen.Welcome; phaseTime = 0f; }
            }
            return;
        }
        if (screen == Screen.Betrayal)
        {
            phaseTime += dt;
            if (phaseTime >= 6f) Advance();
            return;
        }
        if (screen == Screen.GameOver)
        {
            if (killedPlayer >= 0) phaseTime += dt;
            return;
        }
        if (screen != Screen.Round) return;

        if ((Trial)trialIndex == Trial.RedLight) dt = Mathf.Min(dt, Mathf.Max(0, RedLightDuration-trialTime));
        trialTime += dt;
        if ((Trial)trialIndex == Trial.Cookie)
        {
            UpdateCookie(dt);
            return;
        }
        Keyboard keys = Keyboard.current;
        if (keys == null) return;
        switch ((Trial)trialIndex)
        {
            case Trial.RedLight: UpdateRedLight(keys, dt); break;
            case Trial.Carousel: UpdateCarousel(keys, dt); break;
            case Trial.Night: UpdateNight(keys, dt); break;
            case Trial.Tug: UpdateTug(keys, dt); break;
            case Trial.Bridge: UpdateBridge(keys); break;
            case Trial.Rope: UpdateRopeRound(keys, dt); break;
            case Trial.Final: UpdateFinal(keys, dt); break;
        }
    }

    private float bullyLane, bullyWindup, bullyReady;
    private int shoveTarget;
    private float[] shoveReady, lastShove, lastShoved;
    private float bridgeShoveUntil;
    private string bridgeShoveText;
    private float[] raceImpulse, staggerUntil;
    private readonly float[] raceLane={-2.3f,2.3f};
    private float TrackLane(int slot)=>slot<2?raceLane[slot]:((slot-2)%8-3.5f)*2.1f;
    private float TrackDepth(int slot)=>slot<2?Mathf.Lerp(-12,31,runner[slot]/760f):
        Mathf.Lerp(-12-(slot-2)/8,31,botPosition[slot-2].x/760f);
    private void UpdateTrackRival(float dt)
    {
        for(int i=0;i<raceImpulse.Length;i++){
            if (TrackDepth(i) >= 31f) continue;
            float push=raceImpulse[i]*dt;
            raceImpulse[i]*=Mathf.Exp(-4.5f*dt);
            if(i<2)runner[i]=Mathf.Clamp(runner[i]+push,0,760);
            else botPosition[i-2].x=Mathf.Clamp(botPosition[i-2].x+push,0,760);
        }
        for(int slot=3;slot<raceImpulse.Length;slot++){
            if(!RiderAlive(slot) || nerve[slot-2]<.55f || trialTime<shoveReady[slot] || TrackDepth(slot)>30.8f)continue;
            shoveReady[slot]=trialTime+Random.Range(2.4f,4.8f);
            int victim=-1;float nearest=2.3f;
            for(int j=0;j<raceImpulse.Length;j++){
                if(j==slot || !RiderAlive(j) || TrackDepth(j)>30.8f || staggerUntil[j]>trialTime)continue;
                float d=Vector2.Distance(new Vector2(TrackLane(slot),TrackDepth(slot)),new Vector2(j==2?bullyLane:TrackLane(j),TrackDepth(j)));
                if(d<nearest){nearest=d;victim=j;}
            }
            if(victim>=0){lastShove[slot]=lastShoved[victim]=trialTime;raceImpulse[victim]=-90;staggerUntil[victim]=trialTime+.48f;}
        }
        if(!botRunnerAlive[0] || botPosition[0].x>=760)return;
        Vector2 here=new Vector2(bullyLane,TrackDepth(2));
        if(shoveTarget>=0){
            bullyWindup-=dt;
            if(bullyWindup>0)return;
            int victim=shoveTarget;shoveTarget=-1;bullyReady=trialTime+3.2f;
            if(TrackDepth(victim)<31f && RiderAlive(victim) && Vector2.Distance(here,new Vector2(TrackLane(victim),TrackDepth(victim)))<2.2f){
                raceImpulse[victim]=-120; staggerUntil[victim]=trialTime+.64f;Chime(.55f);
            }
            return;
        }
        if(trialTime<bullyReady)return;
        int target=-1;float best=7f;
        for(int i=0;i<raceImpulse.Length;i++){
            if(i==2 || !RiderAlive(i) || TrackDepth(i)>30.8f)continue;
            float d=Vector2.Distance(here,new Vector2(TrackLane(i),TrackDepth(i)));
            if(i<2 && ((int)trialTime/3)%2==0 && d<4.5f){target=i;best=d;break;}
            if(d<best){target=i;best=d;}
        }
        if(target<0)return;
        bullyLane=Mathf.MoveTowards(bullyLane,TrackLane(target),dt*4f);
        if(best<1.65f && (!lightsGreen || lightClock>1.4f)){
            shoveTarget=target;bullyWindup=.45f;Chime(.82f);
        }
    }

    internal const float RedLightDuration = 32f;
    internal const float BridgeDuration = 30f;

    private void UpdateRedLight(Keyboard k, float dt)
    {
        playerMoving[0] = playerMoving[1] = false;
        if (shotTarget >= 0 || shotBotTarget >= 0)
        {
            shotTimer += dt;
            if (shotTimer >= 0.42f)
            {
                if (shotTarget >= 0)
                {
                    killedPlayer = shotTarget;
                    playerAlive[shotTarget] = false;

                    shotTarget = -1;
                    if (LivingHumans == 0) CompleteTrial(false, "El guardia eliminó al último jugador.");
                }
                else
                {
                    botRunnerAlive[shotBotTarget] = false;
                    shotBotTarget = -1;
                    shotTimer = 0f;
                }
            }
            if(screen!=Screen.Round)return;
        }
        if(shotTarget<0 && shotBotTarget<0){
            for(int p=0;p<humanCount;p++){
                if(playerAlive[p] && (p==0?redStrikes1:redStrikes2)>=RedStrikeLimit){StartGuardShot(p);break;}
            }
        }
        UpdateTrackRival(dt);
        float previousLight=lightClock;
        lightClock += dt;
        if(lightsGreen && previousLight<2.55f && lightClock>=2.55f)Chime(1.9f);
        if (lightClock >= (lightsGreen ? 3.2f : 2.4f)) { lightClock = 0f; lightsGreen = !lightsGreen; Chime(lightsGreen?1.5f:.62f); }
        for(int p=0;p<humanCount;p++) MoveRunner(k,p,dt);
        for (int i = 0; i < botRunnerAlive.Length; i++)
        {
            if (!botRunnerAlive[i] || botPosition[i].x>=760 || i==0 && shoveTarget>=0) continue;
            if(specialists[i]){
                if(lightsGreen && lightClock>.12f && lightClock<2.95f)
                    botPosition[i].x=Mathf.Min(760f,botPosition[i].x+84f*dt);
                continue;
            }
            if(staggerUntil[i+2]>trialTime) continue;
            if (lightsGreen && lightClock > .04f+.48f*(1f-nerve[i]) && lightClock < 2.15f + nerve[i] * .95f)
                botPosition[i].x = Mathf.Min(760f, botPosition[i].x + (68f + (i % 4) * 6f) * dt);
            else if (!lightsGreen && botPosition[i].x < 760f && Random.value < dt * (.10f + nerve[i] * .19f))
            {
                botStrikes[i]++;
                if (botStrikes[i] >= RedStrikeLimit)
                {
                    if (shotTarget < 0 && shotBotTarget < 0)
                    {
                        shotBotTarget = i;
                        shotTimer = 0f;

                    }
                    else botRunnerAlive[i] = false;
                }
            }
        }
        for (int b=0; b<rivalBots; b++)
            if (botRunnerAlive[b] && botPosition[b].x>=760)
                arrival.Walk(b+2,b==0 ? bullyLane : TrackLane(b+2),dt);
        if (trialTime < RedLightDuration) return;
        for(int p=0;p<humanCount;p++){
            playerWon[p] = playerAlive[p] && runner[p]>760f && (p==0?redStrikes1:redStrikes2)<RedStrikeLimit;
            playerAlive[p] = playerWon[p];
        }
        for(int b=0;b<rivalBots;b++) if(botPosition[b].x<760f)botRunnerAlive[b]=false;
        CompleteTrial(LivingHumans>0,LivingHumans>0?"Los supervivientes alcanzaron la meta.":"Se acabó el tiempo fuera de la zona verde.");
    }

    private readonly ContestantInput[] controls={new ContestantInput(true),new ContestantInput(false)};
    private int LivingHumans => (playerAlive[0]?1:0)+(playerAlive[1]?1:0);

    private void MoveRunner(Keyboard k, int p, float dt)
    {
        if (!playerAlive[p] || (p==0?redStrikes1:redStrikes2)>=RedStrikeLimit || staggerUntil[p]>trialTime) return;
        if(runner[p]<=760 && Pressed(k,controls[p].Push) && trialTime>=playerStrikeReady[p]){
            int target=-1;float reach=2.4f;
            for(int b=0;b<rivalBots;b++){
                if(!botRunnerAlive[b] || botPosition[b].x>=760)continue;
                float d=Vector2.Distance(new Vector2(raceLane[p],TrackDepth(p)),new Vector2(b==0?bullyLane:TrackLane(b+2),TrackDepth(b+2)));
                if(d<reach){target=b+2;reach=d;}
            }
            playerStrikeReady[p]=trialTime+.75f;lastShove[p]=trialTime;
            if(target>=0){raceImpulse[target]=-105;staggerUntil[target]=trialTime+.6f;lastShoved[target]=trialTime;}
        }
        Vector2 move=controls[p].Direction(k);
        if (move==Vector2.zero) { redHeld[p] = false; return; }
        bool safe = runner[p]>760f;
        if (lightsGreen || safe) redHeld[p] = false;
        playerMoving[p] = true;
        if (lightsGreen || safe){
            runner[p]=Mathf.Clamp(runner[p]+move.y*96f*dt,0,980);
            raceLane[p]=Mathf.Clamp(raceLane[p]+move.x*5.25f*dt,-7.8f,7.8f);
        }
        if (!lightsGreen && runner[p]<=760f)
        {
            if (lightClock < .22f) return;
            bool movedThisFrame = !redHeld[p];
            redHeld[p] = true;
            if (movedThisFrame)
            {
                if (p == 0) redStrikes1++; else redStrikes2++;
                int strikes = p == 0 ? redStrikes1 : redStrikes2;
                if (strikes >= RedStrikeLimit && shotTarget < 0 && shotBotTarget<0) StartGuardShot(p);
            }
            return;
        }
    }

    private readonly float[] playerStrikeReady=new float[2];
    private void ForceBridgeJump(int attacker,int slot,int step){
        // A shove sends the victim onto the next row before their own turn.
        bool forced=Random.value<.5f;
        if(slot<2)ChooseBridge(slot,forced);
        else{
            int bot=slot-2;
            forced=safeBridge[step,1] ^ (mistakeAt[bot]==step);
            knownGlass[step]=true;
            botPosition[bot]=new Vector2(step+1,forced?1:0);
            if(safeBridge[step,forced?1:0])botStep[bot]++;
            else{botRunnerAlive[bot]=false;bridgeFallAt[bot]=trialTime;}
            botClock[bot]=2f;
        }
        lastShove[attacker]=lastShoved[slot]=trialTime;
    }
    private void UpdateBridge(Keyboard k)
    {
        if (trialTime >= BridgeDuration)
        {
            for (int p=0; p<humanCount; p++)
                if (bridgeStep[p]<8) playerAlive[p]=false;
            for (int b=0; b<rivalBots; b++)
                if (botStep[b]<8) botRunnerAlive[b]=false;
            CompleteTrial(LivingHumans>0, LivingHumans>0
                ? "Se acabó el tiempo. Quienes cruzaron el puente siguen en juego."
                : "Se acabó el tiempo antes de cruzar las ocho filas.");
            return;
        }
        for(int p=0;p<humanCount;p++){
            int step=bridgeStep[p];
            if(!playerAlive[p] || step<=0 || step>=8 || trialTime<playerStrikeReady[p] || !Pressed(k,controls[p].Push))continue;
            playerStrikeReady[p]=trialTime+.8f;lastShove[p]=trialTime;
            for(int b=0;b<rivalBots;b++){
                if(!botRunnerAlive[b] || botStep[b]!=step || (botPosition[b].y>.5f)!=bridgeRight[p])continue;
                ForceBridgeJump(p,b+2,step);
                bridgeShoveText=$"J{p+1} empujó a un rival";bridgeShoveUntil=trialTime+1.2f;
                break;
            }
        }
        for(int p=0;p<humanCount;p++){
            bool left=Pressed(k,controls[p].Left) || (humanCount==1 && Pressed(k,Key.LeftArrow));
            bool right=Pressed(k,controls[p].Right) || (humanCount==1 && Pressed(k,Key.RightArrow));
            if(left!=right)ChooseBridge(p,right);
        }
        if(LivingHumans==0){CompleteTrial(false,"Acumulaste tres errores al elegir los cristales.");return;}
        bool humansAcross=BridgeTeamAcross;
        bool botsCrossing=false;
        for (int i=0;i<rivalBots;i++)
        {
            int step=botStep[i];
            if (!botRunnerAlive[i] || step>=8) continue;
            botsCrossing=true;
            if ((botClock[i]-=Time.deltaTime*(humansAcross?2.6f:1f))>0) continue;
            if(step>0 && nerve[i]>.5f && trialTime>=shoveReady[i+2]){
                shoveReady[i+2]=trialTime+4;
                bool lane=botPosition[i].y>.5f;
                for(int slot=0;slot<2+rivalBots;slot++){
                    if(slot==i+2 || !RiderAlive(slot) || trialTime<shoveReady[slot]) continue;
                    int other=slot<2?bridgeStep[slot]:botStep[slot-2];
                    bool side=slot<2?bridgeRight[slot]:botPosition[slot-2].y>.5f;
                    if(other!=step || lane!=side)continue;
                    ForceBridgeJump(i+2,slot,step);
                    shoveReady[slot]=trialTime+3;
                    if(LivingHumans==0){
                        CompleteTrial(false,"Un empujón te hizo caer sobre el cristal equivocado. Era tu tercer error.");
                        return;
                    }
                    bridgeShoveText=slot>=2?"Un rival empujó a otro concursante":
                        !playerAlive[slot]?$"J{slot+1} eliminado por un empujón · 3 errores":
                        bridgeStep[slot]==step?$"¡Empujón! J{slot+1} suma un error":$"¡Empujón! J{slot+1} aterrizó a salvo";
                    bridgeShoveUntil=trialTime+1.25f;
                    break;
                }
            }
            bool right = safeBridge[step,1] ^ (mistakeAt[i]==step);
            bool safe = safeBridge[step,right ? 1 : 0];
            knownGlass[step]=true;
            if (!safe) botRunnerAlive[i]=false;
            else botStep[i]++;
            botPosition[i]=new Vector2(step+1,right?1:0);
            if (!safe) { bridgeFallAt[i]=trialTime; Chime(.6f); }
            botClock[i]=specialists[i] ? 1.6f+1.2f*(1f-craft[i]) : 1.8f+2f*(1f-nerve[i]);
        }
        if (humansAcross && !botsCrossing) CompleteTrial(true, "El recuento terminó. Los supervivientes cruzaron el puente.");
    }

    private bool BridgeTeamAcross =>
        (!playerAlive[0] || bridgeStep[0]>=8) && (humanCount==1 || !playerAlive[1] || bridgeStep[1]>=8);

    private void ChooseBridge(int p, bool right)
    {
        if (p >= humanCount || !playerAlive[p] || bridgeStep[p] >= 8) return;
        knownGlass[bridgeStep[p]] = true;
        if (safeBridge[bridgeStep[p], right ? 1 : 0]) { bridgeRight[p]=right; bridgeStep[p]++; Chime(1.3f); }
        else {
            if(++bridgeMistakes[p]>=3)playerAlive[p]=false;
            Chime(.58f);
        }
    }

    private void StartKidnap()
    {
        screen = Screen.Kidnap;
        phaseTime = 0f;
    }

    private void StartGuardShot(int player)
    {
        cueSpeaker.pitch=1; cueSpeaker.PlayOneShot(impactTone);
        shotTarget = player;
        shotBotTarget = -1;
        shotTimer = 0f;
    }

    private void BeginTrial(int index)
    {
        trialIndex = index;
        if (index == (int)Trial.RedLight) arrival = new FinishArea();
        screen = Screen.Round;
        trialTime = 0f;
        phaseTime = 0f;
        runner = new float[2];
        botStrikes = new int[rivalBots];
        redStrikes1 = redStrikes2 = 0;
        shotTarget = shotBotTarget = killedPlayer = -1;
        shotTimer = 0f;
        raceLane[0]=-2.3f;raceLane[1]=2.3f;
        System.Array.Clear(playerStrikeReady,0,2);
        shoveReady=new float[rivalBots+2]; bridgeShoveUntil=0;
        lastShove=new float[shoveReady.Length];lastShoved=new float[shoveReady.Length];
        System.Array.Fill(lastShove,float.NegativeInfinity);System.Array.Fill(lastShoved,float.NegativeInfinity);
        for(int i=0;i<shoveReady.Length;i++) shoveReady[i]=Random.Range(2f,5f);
        bullyLane=-2.8f; bullyReady=1.1f; shoveTarget=-1;
        raceImpulse=new float[rivalBots+2];staggerUntil=new float[rivalBots+2];
        jumpTimer = new float[2];

        playerMoving = new bool[2];
        tugTiming.Reset();
        tugProgress = 42f;
        bridgeRight[0] = false; bridgeRight[1] = true;
        bridgeStep = new int[2]; bridgeMistakes = new int[2];
        for (int i = 0; i < 8; i++)
        {
            bool safeRight = insiderTrusted ? (i == 0 || i == 3 || i == 5 || i == 6) : Random.value > 0.5f;
            safeBridge[i, 0] = !safeRight;
            safeBridge[i, 1] = safeRight;
        }
        insiderRouteRevealed = index == (int)Trial.Bridge && insiderTrusted;
        finalPosition = new Vector2[2];
        botPosition = new Vector2[rivalBots];
        if ((Trial)index == Trial.RedLight)
            for (int i=0;i<rivalBots;i++) botPosition[i].x=Random.Range(0f,6f);

        playerWon = new bool[2];
        lightsGreen = true; lightClock = 0f;
        redHeld[0] = redHeld[1] = false;
        PrepareContest();
        bridgeFallAt = new float[rivalBots];
        System.Array.Fill(bridgeFallAt, float.NegativeInfinity);
        if ((Trial)index == Trial.Rope) PrepareRopeRound();
        if ((Trial)index == Trial.Final) PrepareFinal();
        if ((Trial)index == Trial.Carousel) PrepareCarousel();
    }

    private void CompleteTrial(bool success, string message)
    {
        if (screen != Screen.Round) return;
        cueSpeaker.pitch=1;
        cueSpeaker.PlayOneShot(success?victoryTone:lossTone);
        resultMessage = message;
        if (success) ResolveRoster();
        screen = success
            ? isPractice ? Screen.Result
            : trialIndex == (int)Trial.Final ? Screen.Victory
            : trialIndex == (int)Trial.RedLight ? Screen.Vote
            : trialIndex == (int)Trial.Tug ? Screen.Insider
            : trialIndex == (int)Trial.Bridge ? Screen.Betrayal
            : Screen.Result
            : trialIndex==(int)Trial.Final && champion>=2 ? Screen.Victory : Screen.GameOver;
        if(screen==Screen.Victory) phaseTime=0;
        if (screen == Screen.Betrayal)
        {
            insiderBetrayed = insiderTrusted;
            phaseTime = 0f;
        }
    }

    private void Advance()
    {
        if (trialIndex + 1 >= TrialNames.Length) { screen = Screen.Ending; return; }
        BeginTrial(trialIndex + 1);
        phaseTime = 0f;
        screen = Screen.Interlude;
    }

    private void StartGame(int players)
    {
        isPractice = false;
        humanCount = players;
        playerAlive = new[] { true, players == 2 };
        trialIndex = 0;
        CreateRoster();
        insiderTrusted = false;
        insiderRouteRevealed = false;
        insiderBetrayed = false;
        StartKidnap();
    }

    private void ResolveInsiderChoice(bool trust)
    {
        insiderTrusted = trust;
        resultMessage = trust
            ? "Nerea dibuja ocho huellas en tu manga. Al retirarse, vuelve a encender su radio."
            : "Nerea se marcha. No sabes si era una aliada o si formaba parte de otra trampa.";
        screen = Screen.Result;
    }

    private void SetupStyles()
    {
        titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 34, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.82f, 0.36f) } };
        bodyStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 20, wordWrap = true, normal = { textColor = Color.white } };
        smallStyle = new GUIStyle(bodyStyle) { fontSize = 16 };
        survivorNumber=new GUIStyle(smallStyle){
            fontSize=27,fontStyle=FontStyle.Bold,wordWrap=false,padding=new RectOffset(),
            normal={textColor=SurvivorMint}
        };
        survivorLabel=new GUIStyle(smallStyle){
            fontSize=14,fontStyle=FontStyle.Bold,wordWrap=false,padding=new RectOffset()
        };
        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 20, fontStyle = FontStyle.Bold, normal = { textColor = Color.white }, hover = { textColor = Color.yellow } };
        buttonStyle.normal.background=pixel;
        buttonStyle.hover.background=pixel;
        buttonStyle.active.background=pixel;
        buttonStyle.border=new RectOffset();
        buttonStyle.hover.textColor=new Color(1,.86f,.52f);
    }

    private static Vector2 UiOrigin(out float scale)
    {
        var screenSize = new Vector2(UnityEngine.Screen.width, UnityEngine.Screen.height);
        scale = Mathf.Max(.001f, Mathf.Min(screenSize.x / 960f, screenSize.y / 540f));
        return (screenSize - new Vector2(960f, 540f) * scale) * .5f;
    }

    private void OnGUI()
    {
        if (pixel == null) return;
        if (titleStyle == null) SetupStyles();
        Vector2 origin = UiOrigin(out uiScale);
        Matrix4x4 previousMatrix = GUI.matrix;
        Color previousBackgroundColor = GUI.backgroundColor;
        GUI.matrix = Matrix4x4.TRS(origin, Quaternion.identity, Vector3.one * uiScale);
        GUI.backgroundColor = new Color(0.78f, 0.16f, 0.34f);
        if(paused)DrawPauseMenu();
        else if(lanMenu) DrawLan();
        else if (screen == Screen.Title) DrawTitle();
        else if (screen == Screen.Kidnap) DrawKidnap();
        else if (screen == Screen.Welcome) DrawWelcome();
        else if (screen == Screen.Victory) DrawVictory();
        else if (screen == Screen.Practice) DrawPracticeEntry();
        else if (screen == Screen.Controls) DrawControls();
        else if (screen == Screen.Round) DrawRound();
        else if (screen == Screen.Result) DrawResult();
        else if (screen == Screen.Insider) DrawInsider();
        else if (screen == Screen.Betrayal) DrawBetrayal();
        else if (screen == Screen.GameOver) DrawGameOver();
        else if (screen == Screen.Vote || screen == Screen.Exit) DrawVote();
        else if (screen == Screen.Interlude) DrawInterlude();
        else DrawEnding();
        if(!paused && (lanMenu
            ? lan!=null && lan.Playing && lan.Story==LanArena.Beat.Play
            : screen==Screen.Round || screen==Screen.Result))
        {
            DrawSurvivors(origin);
            if (lanMenu || screen==Screen.Round) DrawTrialClock(origin);
        }
        GUI.backgroundColor = previousBackgroundColor;
        GUI.matrix = previousMatrix;
    }

    private void DrawSurvivors(Vector2 origin)
    {
        int alive=0;
        if(lanMenu){
            foreach(byte life in lan.Life)if(life>0)alive++;
        }else alive=LivingHumans+RemainingRivals();

        // Anchor to the viewport even when the play area is letterboxed.
        float x=960+origin.x/uiScale-164, y=12-origin.y/uiScale;
        Fill(new Rect(x,y+3,150,42),new Color(0,0,0,.3f));
        Fill(new Rect(x,y,150,42),new Color(.025f,.055f,.085f,.96f));
        Fill(new Rect(x,y,4,42),SurvivorMint);
        // Pixel silhouette, independent of the font's icon support.
        Fill(new Rect(x+18,y+10,8,8),SurvivorMint);
        Fill(new Rect(x+16,y+20,12,3),SurvivorMint);
        Fill(new Rect(x+14,y+23,16,8),SurvivorMint);
        Label(new Rect(x+34,y,56,42),alive.ToString(),survivorNumber);
        Label(new Rect(x+89,y,54,42),"VIVOS",survivorLabel);
    }

    private void DrawTitle()
    {
        if(menuBackdrop!=null)
        {
            float w=UnityEngine.Screen.width/uiScale,h=UnityEngine.Screen.height/uiScale;
            var full=new Rect((960-w)/2,(540-h)/2,w,h);
            GUI.DrawTexture(full,menuBackdrop,ScaleMode.ScaleAndCrop);
            Fill(full,new Color(.025f,.04f,.075f,.20f));
        }
        Fill(new Rect(28,36,381,465),new Color(.035f,.058f,.085f,.96f));
        Fill(new Rect(28,36,381,5),new Color(.98f,.67f,.27f));
        Label(new Rect(36,68,365,61),"LA ÚLTIMA RONDA",titleStyle);
        Label(new Rect(43,129,352,45),$"{TrialNames.Length} pruebas  ·  {SoloSize} a {LanArena.Count} participantes",bodyStyle);
        if (ModeButton(new Rect(55,193,327,48),$"INDIVIDUAL  ·  {SoloSize} participantes")) StartGame(1);
        if (ModeButton(new Rect(55,251,327,48),$"DÚO LOCAL  ·  {DuoSize} participantes")) StartGame(2);
        if(ModeButton(new Rect(55,309,327,38),$"RED LOCAL  ·  {LanArena.Count} participantes"))lanMenu=true;
        Fill(new Rect(55,353,327,1),new Color(.34f,.44f,.47f));
        Label(new Rect(53,361,329,28),"PRACTICAR",smallStyle);
        if (ModeButton(new Rect(55,397,327,36),"Tira y afloja"))
            OpenTugPractice();
        if (ModeButton(new Rect(55,442,327,36),"Saltar la cuerda"))
            OpenRopePractice();
    }

    private void DrawKidnap()
    {
        Fill(new Rect(0, 0, 960, 540), new Color(0.025f, 0.035f, 0.07f, 0.2f));
        Fill(new Rect(70, 65, 820, 108), new Color(0f, 0f, 0f, 0.82f));
        string card = phaseTime < 3f ? StoryCards[0] : phaseTime < 6f ? StoryCards[1] : phaseTime < 9f ? StoryCards[2] : StoryCards[3];
        Label(new Rect(100, 78, 760, 78), card, bodyStyle);
        Label(new Rect(350, 475, 260, 28), "CINEMÁTICA  ·  " + Mathf.CeilToInt(12f - phaseTime), smallStyle);
    }

    private void DrawRound()
    {
        if((Trial)trialIndex!=Trial.Cookie && stage25D!=null)
            stage25D.DrawRoles(playerAlive,humanCount,nightHostile,botRunnerAlive,smallStyle);
        if ((Trial)trialIndex != Trial.Carousel)
        {
            Fill(new Rect(230,9,500,85),new Color(.035f,.055f,.085f,.9f));
            float segment=500f/TrialNames.Length;
            for(int i=0;i<TrialNames.Length;i++)
                Fill(new Rect(230+i*segment,92,segment-2,3),i<=trialIndex?new Color(.98f,.72f,.30f):new Color(.26f,.32f,.38f));
            Label(new Rect(230, 15, 500, 45), TrialNames[trialIndex], titleStyle);
            Label(new Rect(230,65,500,32),$"PRUEBA {trialIndex+1}/{TrialNames.Length}",smallStyle);
        }
        switch ((Trial)trialIndex)
        {
            case Trial.RedLight: DrawRedLight(); break;
            case Trial.Cookie: DrawCookie(); break;
            case Trial.Carousel: DrawCarousel(); break;
            case Trial.Night: DrawNight(); break;
            case Trial.Tug: DrawTug(); break;
            case Trial.Bridge: DrawBridge(); break;
            case Trial.Rope: DrawRopeRound(); break;
            case Trial.Final: DrawFinal(); break;
        }
        if (trialIndex == (int)Trial.Bridge) DrawBridgeHint();
    }

    private void DrawRedLight()
    {
        Fill(new Rect(205,95,550,47),new Color(.04f,.07f,.10f,.88f));
        Fill(new Rect(205,95,7,47),lightsGreen?new Color(.26f,.89f,.56f):new Color(1,.28f,.33f));
        string signal = !lightsGreen ? "ROJA · DETENTE" : lightClock > 2.55f ? "ATENCIÓN · VA A GIRAR" : "VERDE · AVANZA";
        Label(new Rect(205,94,550,46),signal,titleStyle);
        if(shoveTarget>=0) Label(new Rect(135,355,690,42),"¡Brazalete rojo! Prepárate para el empujón.",bodyStyle);
        string Status(int i) => !playerAlive[i] ? "Eliminado" : runner[i]>760f ? "Zona verde" : $"Faltas {(i==0?redStrikes1:redStrikes2)}/{RedStrikeLimit}";
        Label(new Rect(30,460,630,30),$"J1 {Status(0)}"+
            (humanCount==2?$"     J2 {Status(1)}":""),smallStyle);
        Fill(new Rect(700, 462, 220, 16), new Color(0.04f, 0.07f, 0.1f, 0.82f));
        Fill(new Rect(704, 466, 212f * Mathf.Clamp01(runner[playerAlive[0]?0:1] / 760f), 8), new Color(0.35f, 0.86f, 0.69f));
    }

    private void DrawTrialClock(Vector2 origin)
    {
        Trial trial = lanMenu ? (Trial)(lan.Round-1) : (Trial)trialIndex;
        if (trial==Trial.Final) return;
        if (trial==Trial.Carousel && (lanMenu ? !lan.DoorsOpen : carouselPhase!=CarouselPhase.Doors)) return;
        float remaining = lanMenu ? lan.TimeLeft : trial switch
        {
            Trial.RedLight => RedLightDuration-trialTime,
            Trial.Cookie => cookieTimeLeft,
            Trial.Carousel => carouselClock,
            Trial.Night => NightDuration-trialTime,
            Trial.Tug => TugDuration-trialTime,
            Trial.Bridge => BridgeDuration-trialTime,
            Trial.Rope => RopeDuration-trialTime,
            _ => 0f
        };
        // Tracing has its own deadline, even when the network round lasts longer.
        if (lanMenu && trial==Trial.Cookie && !LanDead && lanCookieRound==2 && cookieStarted && cookieResult==0)
            remaining = Mathf.Min(remaining,cookieTimeLeft);
        int seconds = Mathf.Max(0, Mathf.CeilToInt(remaining));
        float x=14-origin.x/uiScale, y=12-origin.y/uiScale;
        bool urgent=seconds<=5;
        Fill(new Rect(x,y+3,150,42),new Color(0,0,0,.3f));
        Fill(new Rect(x,y,150,42),urgent ? new Color(.72f,.06f,.16f,.97f) : new Color(.025f,.055f,.085f,.96f));
        Fill(new Rect(x,y,4,42),urgent ? Color.white : new Color(1,.79f,.31f));
        Label(new Rect(x+4,y,146,42),$"{seconds/60:00}:{seconds%60:00}",titleStyle);
    }

    private void DrawBridge()
    {
        Fill(new Rect(115,426,730,68),new Color(.03f,.05f,.10f,.93f));
        if(trialTime<bridgeShoveUntil || BridgeTeamAcross)
            TimingCaption(new Rect(74,393,812,29),trialTime<bridgeShoveUntil?bridgeShoveText:"Esperando a los últimos participantes");
        Label(new Rect(74,430,812,26),$"J1 · Paso {bridgeStep[0]}/8 · Errores {bridgeMistakes[0]}/3"+
            (humanCount==2?$"      J2 · Paso {bridgeStep[1]}/8 · Errores {bridgeMistakes[1]}/3":""),smallStyle);
    }

    private void DrawBridgeHint()
    {
        string route = insiderRouteRevealed ? "PISTA DE NEREA: " : "PASOS OBSERVADOS: ";
        for (int i = 0; i < 8; i++) route += !insiderRouteRevealed && !knownGlass[i] ? "·   " : safeBridge[i, 1] ? "D  " : "I  ";
        Label(new Rect(110,461,740,28), route, smallStyle);
    }

    private void DrawResult()
    {
        Fill(new Rect(120, 120, 720, 310), new Color(0.03f, 0.05f, 0.1f, 0.78f));
        Label(new Rect(170, 155, 620, 55), "PRUEBA SUPERADA", titleStyle);
        Label(new Rect(190, 225, 580, 60), resultMessage, bodyStyle);
        if ((Trial)trialIndex == Trial.Cookie && ally >= 0)
        {
            Label(new Rect(150,290,660,58), $"Participante {ally+humanCount+1:000}: «Comparte tu ración y esta noche te cubro».", bodyStyle);
            if (GUI.Button(new Rect(185,365,275,55),"COMPARTIR",buttonStyle))
            {
                share = true;
                doubleCross = nerve[ally] > .58f;
                Advance();
            }
            else if (GUI.Button(new Rect(500,365,275,55),"GUARDAR RACIÓN",buttonStyle)) Advance();
            return;
        }
        if (GUI.Button(new Rect(350, 365, 260, 55), isPractice ? "VOLVER AL MENÚ" : "SIGUIENTE PRUEBA", buttonStyle))
        {
            if (isPractice) screen = Screen.Title;
            else Advance();
        }
    }

    private void DrawInsider()
    {
        Fill(new Rect(0, 0, 960, 540), new Color(0.035f, 0.045f, 0.08f, 0.28f));
        Fill(new Rect(75, 70, 810, 400), new Color(0.12f, 0.15f, 0.22f, 0.72f));
        Fill(new Rect(105, 100, 750, 340), new Color(0.06f, 0.08f, 0.13f, 0.64f));
        Label(new Rect(165, 115, 630, 52), "EL GUARDIA ENMASCARADO", titleStyle);
        Label(new Rect(175, 190, 610, 95), "Soy Nerea. Estoy infiltrada entre los guardias para sacar pruebas.\nPuedo revelarte qué paneles del puente son seguros.", bodyStyle);
        Label(new Rect(170, 300, 620, 42), "¿Confías en ella?", bodyStyle);
        if (GUI.Button(new Rect(220, 365, 220, 60), "CONFIAR", buttonStyle)) ResolveInsiderChoice(true);
        if (GUI.Button(new Rect(520, 365, 220, 60), "NO CONFIAR", buttonStyle)) ResolveInsiderChoice(false);
        Label(new Rect(180, 440, 600, 26), "Tu decisión cambia la siguiente prueba.", smallStyle);
    }

    private void DrawBetrayal()
    {
        Fill(new Rect(0, 0, 960, 540), new Color(0.025f, 0.025f, 0.06f, 0.22f));
        Fill(new Rect(0, 365, 960, 175), new Color(0.11f, 0.13f, 0.19f, 0.5f));
        Fill(new Rect(70, 70, 820, 116), new Color(0f, 0f, 0f, 0.72f));
        string text = insiderBetrayed
            ? "Nerea pulsa la alarma. «Te di ocho pasos seguros para que llegaras hasta mi cámara». Los VIP ya te esperan al otro lado de la cuerda."
            : "La infiltrada se queda atrás para distraer a los guardias. Dos muñecas esperan en los extremos de la pasarela.";
        Label(new Rect(110, 84, 740, 90), text, bodyStyle);
        Label(new Rect(335, 475, 290, 28), "SIGUIENTE PRUEBA EN " + Mathf.CeilToInt(6f - phaseTime), smallStyle);
    }

    private void DrawGameOver()
    {
        Fill(new Rect(0, 0, 960, 540), new Color(0.04f, 0.025f, 0.06f, 0.25f));
        Fill(new Rect(131,100,698,347),new Color(.055f,.065f,.09f,.95f));
        Fill(new Rect(131,100,698,5),new Color(.92f,.22f,.35f));
        Label(new Rect(100, 115, 760, 65), "FIN DE LA PARTIDA", titleStyle);
        Label(new Rect(160, 215, 640, 75), resultMessage, bodyStyle);
        Label(new Rect(150, 305, 660, 45), "Llegaron hasta: " + TrialNames[Mathf.Clamp(trialIndex, 0, TrialNames.Length - 1)], smallStyle);
        if (GUI.Button(new Rect(365, 375, 230, 55), "VOLVER AL MENÚ", buttonStyle)) screen = Screen.Title;
    }

    private void DrawEnding()
    {
        Fill(new Rect(0, 0, 960, 540), new Color(0.035f, 0.06f, 0.11f, 0.25f));
        Fill(new Rect(131,94,698,336),new Color(.045f,.105f,.12f,.95f));
        Fill(new Rect(131,94,698,5),new Color(.98f,.73f,.35f));
        Label(new Rect(100, 110, 760, 68), WinnerTitle(), titleStyle);
        Label(new Rect(160, 215, 640, 72), insiderBetrayed ? "La cinta de la alarma lleva la firma de Nerea. Al salir, te llevas la grabación como prueba." : "La puerta se cierra detrás de ti. En tu bolsillo queda una tarjeta de Nerea: «Ahora puedes contarlo».", bodyStyle);
        if (GUI.Button(new Rect(365, 345, 230, 60), "JUGAR DE NUEVO", buttonStyle)) screen = Screen.Title;
    }

    private void Fill(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, pixel);
        GUI.color = Color.white;
    }

    private GUIStyle fittedTitle, fittedButton, fittedCaption;
    private readonly GUIContent measuredText=new GUIContent();

    // Measure in logical GUI coordinates and keep the shared style unchanged.
    private GUIStyle FitLine(Rect rect,string text,GUIStyle source,ref GUIStyle fitted)
    {
        if(fitted==null)fitted=new GUIStyle(source){wordWrap=false};
        measuredText.text=text;
        fitted.fontSize=source.fontSize;
        float width=rect.width-18f,height=rect.height-4f;
        while(fitted.fontSize>1){
            Vector2 size=fitted.CalcSize(measuredText);
            if(size.x<=width && size.y<=height)break;
            float scale=Mathf.Min(width/size.x,height/size.y);
            fitted.fontSize=Mathf.Clamp(Mathf.FloorToInt(fitted.fontSize*scale),1,fitted.fontSize-1);
        }
        return fitted;
    }

    private bool ModeButton(Rect rect,string text)
    {
        return GUI.Button(rect,text,FitLine(rect,text,buttonStyle,ref fittedButton));
    }

    private void Label(Rect rect, string text, GUIStyle style)
    {
        if(style==titleStyle)style=FitLine(rect,text,style,ref fittedTitle);
        GUI.Label(rect, text, style);
    }

    private static bool Pressed(Keyboard k, Key key) => k[key].wasPressedThisFrame;

    private int RemainingRivals()
    {
        if (botRunnerAlive == null) return 0;
        int remaining = 0;
        for (int i = 0; i < botRunnerAlive.Length; i++) if (botRunnerAlive[i]) remaining++;
        return remaining;
    }


}
