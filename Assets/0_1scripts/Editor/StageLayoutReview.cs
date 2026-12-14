using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

[InitializeOnLoad]
public static class StageLayoutReview
{
    static StageLayoutReview(){ EditorApplication.update+=Tick; }
    public static void Run()
    {
        BuildContestantAnimator.Create();
        EditorSceneManager.OpenScene("Assets/0_0Scenes/LaUltimaRonda.unity");
        SessionState.SetBool("StageLayoutReview",true);
        EditorApplication.EnterPlaymode();
    }
    public static void RunNetwork()
    {
        SessionState.SetBool("NetworkReview",true);
        EditorSceneManager.OpenScene("Assets/0_0Scenes/LaUltimaRonda.unity");
        EditorApplication.EnterPlaymode();
    }
    static void ValidateNetwork(PixelSurvivalGame game)
    {
        Type type=typeof(PixelSurvivalGame).Assembly.GetType("LanArena");
        object host=Activator.CreateInstance(type,Private,null,new object[]{true,(ushort)0,null},null);
        var guests=new System.Collections.Generic.List<object>();
        object Property(object obj,string name)=>type.GetProperty(name,Private).GetValue(obj);
        void TickPeer(object obj){
            type.GetField("sendAt",Private).SetValue(obj,0f);
            type.GetMethod("Tick",Private).Invoke(obj,new object[]{Vector2.zero,false,false,false,.02f,Vector2.zero,false,(byte)0,false,false});
        }
        try{
            ushort code=Read<ushort>(host,"Code");
            for(int p=1;p<4;p++){
                guests.Add(Activator.CreateInstance(type,Private,null,new object[]{false,code,System.Net.IPAddress.Loopback},null));
                for(int n=0;n<12;n++){foreach(var client in guests)TickPeer(client);TickPeer(host);System.Threading.Thread.Sleep(5);}
                Check((int)Property(guests[p-1],"Local")==p,"LAN handshake "+p);
            }
            var stage=Read<CampaignStage25D>(game,"stage25D");
            for(int humans=2;humans<=4;humans++){
                type.GetField("<Seats>k__BackingField",Private).SetValue(host,(1<<humans)-1);
                for(int round=1;round<=8;round++){
                    Array.Fill(Read<byte[]>(host,"Life"),(byte)3);
                    Call(host,"Begin",round);
                    var story=type.GetField("Story",Private);
                    story.SetValue(host,Enum.Parse(story.FieldType,"Play"));
                    for(int n=0;n<8;n++){TickPeer(host);foreach(var client in guests)TickPeer(client);}
                    for(int p=0;p<humans-1;p++){
                        Check((int)Property(guests[p],"Round")==round,"LAN round snapshot");
                        Check(Read<byte[]>(guests[p],"Life").SequenceEqual(Read<byte[]>(host,"Life")),"LAN life snapshot");
                        Call(stage,"PresentLan",guests[p],-1);
                    }
                    if(humans==4)CaptureArena("LAN_"+round);
                }
            }
            Debug.Log("NETWORK_REVIEW_PASS loopback handshake, eight scenes and life snapshots for 2, 3, 4 seats");
        }finally{
            foreach(var client in guests)((IDisposable)client).Dispose();
            ((IDisposable)host).Dispose();
        }
    }
    const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
    static T Read<T>(object o,string n)=>(T)o.GetType().GetField(n,Private).GetValue(o);
    static object Call(object o,string n,params object[] a)=>o.GetType().GetMethod(n,Private).Invoke(o,a);
    static void Check(bool ok,string msg){if(!ok) throw new Exception(msg);}
    static readonly int[] PreviewTrials = {0,2,4,1,7,7,6};
    static readonly string[] PreviewNames = {"Meta","Carrusel","Cuerda","Antesala","Cena","Azoteas","Salto"};
    static int preview = -1, captureAfter;

    static void PreparePreview(PixelSurvivalGame game)
    {
        Call(game,"StartGame",2);
        var alive = Read<bool[]>(game,"botRunnerAlive");
        // Deliberately leave only even roster indices alive to check team assignment.
        for (int i=0;i<alive.Length;i++) alive[i] = i%2==0;
        if(preview==4) Read<bool[]>(game,"playerAlive")[0]=false;
        if(preview>=4) for(int i=4;i<alive.Length;i++) alive[i]=false;
        Call(game,"BeginTrial",PreviewTrials[preview]);
        if (preview==0)
        {
            var runner=Read<float[]>(game,"runner");
            runner[0]=runner[1]=730;
            game.GetType().GetField("trialTime",Private).SetValue(game,8f);
        }
        if (preview==1)
        {
            Call(game,"OpenCarouselDoors");
            for(int step=0;step<22;step++) Call(game,"UpdateCarouselBots",.05f);
        }
        if (preview==2)
        {
            int allies=2+Read<bool[]>(game,"tugAllies").Count(a=>a);
            Check(Math.Abs(2*allies-(2+alive.Count(a=>a)))<=1,"Uneven tug teams after eliminations");
        }
        Call(game,"LateUpdate");
        if(preview==2) Read<CampaignStage25D>(game,"stage25D").PlayTugPull(0,true,1);
        captureAfter=Time.frameCount+6;
    }

    static void CaptureArena(string name)
    {
        var camera=Camera.main;
        var oldTarget=camera.targetTexture;
        var oldActive=RenderTexture.active;
        var target=RenderTexture.GetTemporary(960,540,24);
        var texture=new Texture2D(960,540,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture=target;
            camera.Render();
            RenderTexture.active=target;
            texture.ReadPixels(new Rect(0,0,960,540),0,0);
            texture.Apply();
            System.IO.File.WriteAllBytes("Logs/Actual_"+name+".png",texture.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture=oldTarget;
            RenderTexture.active=oldActive;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.Destroy(texture);
        }
    }
    static void Tick()
    {
        if(!Application.isPlaying||Time.frameCount<5) return;
        if(SessionState.GetBool("NetworkReview",false)){
            SessionState.SetBool("NetworkReview",false);
            try{ValidateNetwork(UnityEngine.Object.FindAnyObjectByType<PixelSurvivalGame>());EditorApplication.Exit(0);}
            catch(Exception ex){Debug.LogError("NETWORK_REVIEW_FAIL "+ex);EditorApplication.Exit(1);}
            return;
        }
        if(preview<0 && !SessionState.GetBool("StageLayoutReview",false)) return;
        SessionState.SetBool("StageLayoutReview",false);
        try
        {
            var g=UnityEngine.Object.FindAnyObjectByType<PixelSurvivalGame>();
            if(preview>=0)
            {
                if(Time.frameCount<captureAfter) return;
                CaptureArena(PreviewNames[preview]);
                if(++preview<PreviewTrials.Length) PreparePreview(g);
                else
                {
                    preview=-1;
                    Debug.Log("STAGE_LAYOUT_PASS 18 carousel configurations, balanced tug, doll, menu, cookies and camera previews");
                    EditorApplication.Exit(0);
                }
                return;
            }
            Validate(g);
            preview=0;
            PreparePreview(g);
        }
        catch(Exception ex){Debug.LogError("STAGE_LAYOUT_FAIL "+ex);EditorApplication.Exit(1);}
    }
    static void ValidateCookieTracing(PixelSurvivalGame game)
    {
        var previousMouse = Mouse.current;
        var focusRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
        var background = InputSystem.settings.backgroundBehavior;
        // A batch-mode Play session has no focused Game view to receive pointer events.
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        var mouse = InputSystem.AddDevice<Mouse>();
        void Move(Vector2 point, bool held, float dt = .03f)
        {
            float scale = Mathf.Min(Screen.width / 960f, Screen.height / 540f);
            Vector2 center = new Vector2(Screen.width, Screen.height) * .5f;
            Vector2 screenPoint = center + new Vector2(point.x - 480f, 270f - point.y) * scale;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screenPoint }.WithButton(MouseButton.Left, held));
            InputSystem.Update();
            Call(game, "UpdateCookie", dt);
        }
        try
        {
            int shapes = 0;
            for (int round = 0; round < 24 && (round<4 || shapes!=15); round++)
            {
                int players = 1 + round % 2;
                Call(game, "StartGame", players);
                Call(game, "BeginTrial", 1);

                var path = Read<Vector2[]>(game, "cookiePath");
                for (int p = 0; p < players; p++)
                {
                    Check(Read<int>(game, "cookiePlayer") == p, "Cookie turn handoff");
                    Check(Read<int>(game,"chosenDoor")==-1,"Door carried over");
                    Call(game,"ChooseCookieDoor",p);
                    Move(path[0],false,1f);
                    shapes |= 1 << Read<int>(game,"cookieShape");
                    var fractures = Read<Vector2[][]>(game, "cookieFractures");
                    Check(fractures.All(f => f == null), "Cracks carried into a fresh cookie");
                    Move(path[0], false, 60f);
                    Check(Read<float>(game, "cookieTimeLeft") == 42f, "Clock ran before pickup");
                    Move(path[path.Length / 2], true);
                    Check(!Read<bool>(game, "cookieStarted"), "Started away from the marked point");
                    Move(path[0], false);
                    Move(path[0], true);
                    Check(Read<bool>(game, "cookieTracing"),
                        $"Mouse missed start {path[0]} at {mouse.position.ReadValue()}, screen {Screen.width}x{Screen.height}, current {Mouse.current == mouse}, held {mouse.leftButton.isPressed}, edge {mouse.leftButton.wasPressedThisFrame}");
                    Move(path[0], true);
                    Check(Read<int>(game, "cookieIndex") == 0, "Stationary mouse advanced");
                    Move(path[path.Length / 2], true);
                    Move(path[path.Length / 2], true);
                    Check(Read<int[]>(game, "cracks")[p] == 1, "Shortcut should cause exactly one crack");
                    Check(fractures[0]!=null && Vector2.Distance(fractures[0][0],path[0])<25f &&
                          Vector2.Distance(fractures[0][0],fractures[0][^1])>20f, "Crack did not spread from the slip");
                    int checkpoint = Read<int>(game, "cookieIndex");
                    Move(path[checkpoint], false);
                    Move(path[checkpoint], true);
                    for (int i = checkpoint + 1; i < path.Length; i++)
                    {
                        if (i == path.Length / 2)
                        {
                            for (int back = i - 1; back >= i - 10; back--) Move(path[back], true);
                            for (int forward = i - 9; forward < i; forward++) Move(path[forward], true);
                            Check(Read<int[]>(game, "cracks")[p] == 1, "Retracing the groove caused a crack");
                            Move(path[i - 1], false);
                            Move(path[0], false);
                            Check(Read<int>(game, "cookieIndex") == i - 1, "Lift changed progress");
                            Move(path[i - 1], true);
                        }
                        Move(path[i], true);
                    }
                    Check(Read<float>(game,"sugarLift")>0,"No cookie release animation");
                    Move(path[0],true,.7f);
                    if (p + 1 < players)
                    {
                        Move(path[0], true);
                        Check(Read<object>(game, "screen").ToString() == "Round" && !Read<bool>(game, "cookieStarted"),
                            "Held button started the next player's clock");
                    }
                }
                Check(Read<object>(game, "screen").ToString() == "Result", "Full contour did not clear round");
            }
            Check(shapes == 15, "Missing cookie shape");
            Call(game, "BeginTrial", 1);
            Call(game,"StartGame",1); Call(game,"BeginTrial",1); Call(game,"ChooseCookieDoor",0);
            Move(Vector2.zero,false,1f);
            var edge = Read<Vector2[]>(game, "cookiePath");
            for (int crack = 0; crack < 3; crack++)
            {
                Vector2 resume = edge[Read<int>(game, "cookieIndex")];
                Move(resume, false);
                Move(resume, true);
                Move(edge[edge.Length / 2], true);
            }
            var finalCrack = Read<Vector2[][]>(game,"cookieFractures")[2];
            Check(finalCrack!=null && Vector2.Distance(finalCrack[0],finalCrack[^1])>175f,"Final crack did not cross the cookie");
            Move(edge[0], false, .4f);
            Check(Read<object>(game,"screen").ToString()=="Round", "Game over covered the fracture animation");
            Move(edge[0], true, .5f);
            Check(Read<object>(game, "screen").ToString() == "GameOver", "Third crack should break the cookie");
            Call(game, "BeginTrial", 1);
            Call(game,"StartGame",1); Call(game,"BeginTrial",1); Call(game,"ChooseCookieDoor",2);
            Move(Vector2.zero,false,1f);
            Vector2 start = Read<Vector2[]>(game, "cookiePath")[0];
            Move(start, false);
            Move(start, true);
            Move(start, false, 43f);
            Check(Read<object>(game, "screen").ToString() == "GameOver", "Clock stopped on release");
            Debug.Log("COOKIE_TRACE_PASS four shapes, mouse input, shortcuts, resume, handoff, cracks and timeout");
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            if (previousMouse != null) previousMouse.MakeCurrent();
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = focusRouting;
        }
    }

    private static void ValidateSurvival(PixelSurvivalGame g)
    {
        var oldRouting=InputSystem.settings.editorInputBehaviorInPlayMode;
        var oldBackground=InputSystem.settings.backgroundBehavior;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        var previous=Keyboard.current;
        var keyboard=InputSystem.AddDevice<Keyboard>();
        void Keys(params Key[] keys){
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));
            InputSystem.Update();
        }
        try{
            for(int lost=0;lost<2;lost++){
                Call(g,"StartGame",2); Call(g,"BeginTrial",0);
                Call(g,"StartGuardShot",lost); Call(g,"UpdateRedLight",keyboard,.5f);
                Check(!Read<bool[]>(g,"playerAlive")[lost] && Read<bool[]>(g,"playerAlive")[1-lost],"Shot eliminated teammate");
                Call(g,"BeginTrial",1);
                Check(Read<int>(g,"cookiePlayer")==1-lost,"Dead contestant received a cookie");
            }
            Call(g,"StartGame",2);Call(g,"BeginTrial",1);
            Call(g,"FinishCookie",false);
            Check(Read<int>(g,"cookiePlayer")==1 && Read<object>(g,"screen").ToString()=="Round","Cookie loss stopped partner");
            Call(g,"FinishCookie",true);
            Check(Read<object>(g,"screen").ToString()=="Result" && !Read<bool[]>(g,"playerAlive")[0],"Cookie survivor failed");
            Call(g,"StartGame",2);Call(g,"BeginTrial",1);Call(g,"FinishCookie",true);Call(g,"FinishCookie",false);
            Check(Read<bool[]>(g,"playerAlive")[0] && !Read<bool[]>(g,"playerAlive")[1],"Second cookie loss propagated");
            Call(g,"StartGame",1);
            var nightBots=Read<bool[]>(g,"botRunnerAlive");
            Array.Clear(nightBots,0,nightBots.Length);
            nightBots[2]=nightBots[13]=nightBots[14]=true;
            Call(g,"BeginTrial",3);
            var assigned=Read<bool[]>(g,"nightHostile");
            int leader=Read<int>(g,"nightLeader");
            Check(assigned.Count(v=>v)==1 && leader>=0 && assigned[leader] && nightBots[leader],"Small dorm has no active attacker");
            Check(!Read<bool[]>(g,"specialists")[leader],"Attacker was given civilian protection");
            g.GetType().GetField("nightLeader",Private).SetValue(g,-1);
            Array.Clear(nightBots,0,nightBots.Length);nightBots[0]=nightBots[1]=true;
            var hostile=Read<bool[]>(g,"nightHostile");hostile[0]=true;hostile[1]=false;
            var spots=Read<Vector2[]>(g,"botPosition");
            spots[0]=Vector2.zero;spots[1]=new Vector2(.3f,0);
            Read<Vector2[]>(g,"finalPosition")[0]=new Vector2(7,0);
            Read<float[]>(g,"botClock")[0]=0;
            Call(g,"UpdateNight",keyboard,0f);
            Check(Read<int[]>(g,"botStep")[1]==1,"Aggressor did not hit a nearby civilian");
            Read<Vector2[]>(g,"finalPosition")[0]=Vector2.right;
            Call(g,"UpdateNight",keyboard,0f);
            Check(Read<int[]>(g,"nightPursuit")[0]==0,"Aggressor ignored the player");
            Read<Vector2[]>(g,"finalPosition")[0]=new Vector2(7,0);
            Call(g,"UpdateNight",keyboard,0f);
            Check(Read<int[]>(g,"nightPursuit")[0]==-1,"Aggressor did not break pursuit");
            Call(g,"BeginTrial",5);
            Read<int[]>(g,"bridgeStep")[0]=Read<int[]>(g,"botStep")[0]=1;
            Read<float[]>(g,"botClock")[0]=-1;
            Read<float[]>(g,"nerve")[0]=1;
            g.GetType().GetField("trialTime",Private).SetValue(g,6f);
            Call(g,"UpdateBridge",keyboard);
            Check(Read<float[]>(g,"lastShoved")[0]==6,"Adjacent bridge rival did not shove the player");
            foreach(int players in new[]{1,2}){
                Call(g,"StartGame",players);Call(g,"BeginTrial",5);Keys();
                var steps=Read<int[]>(g,"bridgeStep");
                if(players==2)steps[1]=8;
                System.Array.Fill(Read<float[]>(g,"botClock"),10f);
                g.GetType().GetField("trialTime",Private).SetValue(g,29f);
                Call(g,"UpdateBridge",keyboard);
                Check(Read<bool[]>(g,"playerAlive")[0] && Read<bool[]>(g,"botRunnerAlive")[0] &&
                    Read<object>(g,"screen").ToString()=="Round","Bridge closed while players were crossing");
                var route=Read<bool[,]>(g,"safeBridge");
                for(int row=0;row<8;row++)Call(g,"ChooseBridge",0,route[row,1]);
                Call(g,"UpdateBridge",keyboard);
                Check(steps[0]==8 && Read<object>(g,"screen").ToString()=="Round","Bridge did not wait for rivals");
                System.Array.Fill(Read<int[]>(g,"botStep"),8);
                Call(g,"UpdateBridge",keyboard);
                Check(Read<object>(g,"screen").ToString()=="Betrayal","Bridge failed to advance after crossing");
            }
            Debug.Log("RIVAL_BEHAVIOR_PASS");
            Call(g,"StartGame",2);Call(g,"BeginTrial",4);Keys();
            float strength=Read<float>(g,"tugProgress");
            // The first arc is centered 135 degrees ahead of the needle.
            float firstHit=135f/(360f/2.2f*1.30f);
            g.GetType().GetField("trialTime",Private).SetValue(g,firstHit);
            Keys(Key.Space,Key.Enter);Call(g,"UpdateTug",keyboard,.02f);
            Check(Read<float>(g,"tugProgress")>strength+4f,"Both players must contribute on press");
            Keys();Call(g,"UpdateTug",keyboard,2f);
            Check(Read<bool[]>(g,"playerAlive").All(v=>v),"A pause between pulls eliminated a player");
            for(int mask=0;mask<4;mask++){
                Call(g,"StartGame",2); Call(g,"BeginTrial",6); Keys();
                var periods=Read<float[]>(g,"ropePeriods");
                Check(periods[0]>=2.2f && periods.Distinct().Count()==18,"Expected a slow start and 18 different speeds");
                for(int i=1;i<periods.Length;i++)
                    Check(Mathf.Abs(periods[i]-periods[i-1])>=.14f,"Rope speed change too small");
                Call(g,"UpdateRopeRound",keyboard,1.49f);
                Keys((mask&1)!=0?Key.Space:Key.None,(mask&2)!=0?Key.Enter:Key.None);
                Call(g,"UpdateRopeRound",keyboard,.03f);
                Keys();Call(g,"UpdateRopeRound",keyboard,.41f);
                var alive=Read<bool[]>(g,"playerAlive");
                Check(alive[0]==((mask&1)!=0) && alive[1]==((mask&2)!=0),"Independent rope input "+mask);
                if(mask==0){Check(Read<object>(g,"screen").ToString()=="GameOver","Both out");continue;}
                float total=0;
                for(int turn=0;turn<18;turn++){
                    g.GetType().GetField("ropeTurn",Private).SetValue(g,turn);
                    total+=(float)g.GetType().GetProperty("RotationSeconds",Private).GetValue(g);
                }
                Check(Mathf.Abs(total-33.481f)<.01f,"Rope duration");
                Call(g,"BeginTrial",7); Call(g,"LateUpdate");
                Check(Read<bool>(g,"towers")==(mask==3),"Final route "+mask);
            }
            foreach(int players in new[]{1,2}){
            Call(g,"StartGame",players);
            var lastRivals=Read<bool[]>(g,"botRunnerAlive");
            Array.Clear(lastRivals,0,lastRivals.Length);
            lastRivals[3]=true;
            Call(g,"BeginTrial",6);
            float seconds=0;
            while(seconds<38 && Read<object>(g,"screen").ToString()=="Round"){
                float phase=Read<float>(g,"ropePhase"),target=.66f;
                float period=(float)g.GetType().GetProperty("RotationSeconds",Private).GetValue(g);
                const float dt=.04f;
                bool jump=phase<=target && phase+dt/period>=target;
                Keys(jump?Key.Space:Key.None,jump && players==2?Key.Enter:Key.None);
                Call(g,"UpdateRopeRound",keyboard,dt); seconds+=dt;
            }
            Check(Read<object>(g,"screen").ToString()=="Result" && Mathf.Abs(seconds-33.481f)<.09f,"Full rope run drifted: "+seconds);
            Call(g,"BeginTrial",7);
            Check(lastRivals[3] && lastRivals.Count(v=>v)==1,"Last rival lost or replaced before final");
            Call(g,"EliminateRider",5);
            Check(!lastRivals[3],"Final rival cannot be eliminated");
            }
            Call(g,"StartGame",1);
            var bots=Read<bool[]>(g,"botRunnerAlive");
            for(int b=0;b<bots.Length;b++) bots[b]=b<2;
            Call(g,"BeginTrial",7);
            Call(g,"EliminateRider",0);
            for(int i=1;i<=2400 && Read<object>(g,"screen").ToString()=="Round";i++){
                g.GetType().GetField("trialTime",Private).SetValue(g,i*.05f);
                Call(g,"UpdateFinal",keyboard,.05f);
            }
            Check(Read<int>(g,"champion")>=2 && bots.Count(v=>v)==1 && Read<object>(g,"screen").ToString()=="Victory","NPC duel did not produce one winner");
            Call(g,"StartGame",2); Call(g,"BeginTrial",0);
            foreach(int victim in new[]{0,3}){
                float lane=victim==0?-2.3f:-5.25f;
                g.GetType().GetField("bullyLane",Private).SetValue(g,lane);
                g.GetType().GetField("bullyWindup",Private).SetValue(g,.01f);
                g.GetType().GetField("shoveTarget",Private).SetValue(g,victim);
                Call(g,"UpdateTrackRival",.02f);
                Check(Read<float[]>(g,"raceImpulse")[victim]<0 && Read<float[]>(g,"staggerUntil")[victim]>0,"Missing shove on slot "+victim);
            }
            Call(g,"BeginTrial",7);
            System.Array.Fill(Read<bool[]>(g,"botRunnerAlive"),false);
            var fighters=Read<Array>(g,"finalists");
            void SetFighter(int id,string field,object value){
                var data=fighters.GetValue(id);
                data.GetType().GetField(field).SetValue(data,value);fighters.SetValue(data,id);
            }
            SetFighter(0,"pos",new Vector2(-6,0));SetFighter(1,"pos",new Vector2(-5.5f,0));
            SetFighter(0,"item",1);SetFighter(1,"hp",2);SetFighter(1,"dodge",.2f);
            Check((int)fighters.GetValue(0).GetType().GetField("hp").GetValue(fighters.GetValue(0))==4,"Expected four lives");
            Keys(Key.E);Call(g,"UpdateFinal",keyboard,.02f);
            Check(Read<bool[]>(g,"playerAlive")[1],"Dodge ignored");
            Keys();Call(g,"UpdateFinal",keyboard,.02f);
            SetFighter(1,"dodge",0f);SetFighter(0,"nextAttack",0f);
            Keys(Key.Q);Call(g,"UpdateFinal",keyboard,.02f);
            Check((bool)fighters.GetValue(0).GetType().GetField("pushing").GetValue(fighters.GetValue(0)),"Q did not push");
            SetFighter(0,"nextAttack",0f);Keys(Key.E);Call(g,"UpdateFinal",keyboard,.02f);
            Check(Read<int>(g,"champion")==0 && Read<object>(g,"screen").ToString()=="Victory","Last human did not win");
            Debug.Log("SURVIVAL_PASS full rope round, all four rope outcomes, cookie handoffs, shots, shoves, dodge, both finals, human and NPC victories");
        }finally{
            InputSystem.RemoveDevice(keyboard);
            if(previous!=null)previous.MakeCurrent();
            InputSystem.settings.backgroundBehavior=oldBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode=oldRouting;
        }
    }

    public static void Validate(PixelSurvivalGame g)
    {
        UnityEngine.Random.InitState(3079);
        Check(Read<Texture2D>(g,"menuBackdrop")!=null,"Missing title backdrop");
        var stage=Read<CampaignStage25D>(g,"stage25D");
        var root=Read<Transform>(stage,"stageRoot");
        Call(g,"StartGame",1); Call(g,"BeginTrial",0); Call(g,"LateUpdate");
        var cast=Read<System.Collections.Generic.List<GameObject>>(stage,"actors");
        Check(cast[0].GetComponent<SpriteRenderer>().sprite.texture.name=="Green_Unarmed_Hair_237","Missing contestant");
        var contestants = cast.Where(a => a.activeSelf && a.transform.Find("Dorsal") != null).ToArray();
        string Badge(GameObject actor)=>actor.transform.Find("Dorsal").GetComponent<SpriteRenderer>().sprite.name;
        Check(contestants.Length == 50 && contestants.Select(Badge).Distinct().Count()==50,"Expected 50 unique solo participants");
        Check(Badge(cast[0])=="001" && Badge(cast[2])=="002","Solo roster numbering");
        Check(contestants.Select(a=>a.GetComponent<SpriteRenderer>().sprite.texture.name).Distinct().Count()==6,"Hair palettes missing");
        Check(cast[cast.Count-1].transform.Find("Dorsal")==null,"Guard has a contestant badge");
        Check(cast[cast.Count-1].GetComponent<SpriteRenderer>().sprite.texture.name=="Red_Rifle","Missing guard");
        var playerImage=cast[0].GetComponent<SpriteRenderer>();
        Read<bool[]>(g,"playerMoving")[0]=true;
        Read<float[]>(g,"runner")[0]=10;
        Call(g,"LateUpdate");
        Check(playerImage.sprite.name.Contains("_Walk_"),"Directional walk");
        Read<bool[]>(g,"playerAlive")[0]=false;
        Call(g,"LateUpdate");
        Check(playerImage.sprite.name.Contains("_Death_"),"Missing elimination pose");
        var pose=((System.Collections.IDictionary)Read<object>(stage,"poses"))[cast[0]];
        pose.GetType().GetField("deathStarted",Private).SetValue(pose,Time.time-.62f);
        Call(g,"LateUpdate");
        Check(playerImage.sprite.name.EndsWith("_6"),"Elimination must hold final frame");
        Check(root.Cast<Transform>().Count(t=>t.name.StartsWith("Arbolito_"))==2,"Missing trees");
        Check(Read<GameObject>(stage,"doll").transform.position.y<.1f,"Doll elevated");
        ValidateCookieTracing(g);
        Call(g,"BeginTrial",1); Call(g,"LateUpdate");
        for(int n=0;n<=5;n++) Check(((Texture2D)Call(g,"CookieFace",n,-1)).width==180,"Cookie");
        foreach(int people in new[]{1,2})
        foreach(int total in new[]{20,23,people==1?50:80})
        for(int layout=0;layout<3;layout++)
        {
            Call(g,"StartGame",people);
            var alive=Read<bool[]>(g,"botRunnerAlive");
            Check(alive.Length==(people==1?49:78) && alive.All(v=>v),"Incorrect starting roster");
            for(int i=0;i<alive.Length;i++) alive[i]=i<total-people;
            Call(g,"BeginTrial",2); Call(g,"LateUpdate");
            var capacities=Read<int[]>(g,"capacity");
            int first=capacities.Max();
            int pair=Read<int>(g,"closedPair");
            Check(first>=2 && 7*first>=total-5 && capacities.Count(v=>v==first)==7 && capacities.Count(v=>v==0)==2,"Expected seven rooms sized for the surviving crowd");
            Call(g,"StartCarouselSpin");
            Check(capacities.Count(v=>v==first)==7 && capacities.Count(v=>v==0)==2 && pair!=Read<int>(g,"closedPair"),"Next spin must preserve capacity for the same crowd and change closed pair");
            Call(g,"OpenCarouselDoors");
            Check(!(bool)Call(g,"SetCarouselRoom",0,Array.IndexOf(capacities,0)),"Entered a closed door");
            var openDoors=Enumerable.Range(0,capacities.Length).Where(d=>capacities[d]>0).ToArray();
            int plan=(int)Call(g,"ChooseCarouselDoor",0);
            var entries=(Vector2[])typeof(PixelSurvivalGame).GetField("CarouselDoors",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
            var start=Read<Vector2[]>(g,"botPosition")[0];
            Check(plan==openDoors.OrderBy(d=>(entries[d]-start).sqrMagnitude).First(),"Skipped the closest free door");
            int otherDoor=openDoors.First(d=>d!=plan);
            Call(g,"SetCarouselRoom",0,otherDoor);
            Check((int)Call(g,"ChooseCarouselDoor",0)==plan,"Human entry attracted an NPC");
            Call(g,"SetCarouselRoom",0,-1);
            for(int n=0;n<PixelSurvivalGame.DoorSeconds*20;n++){
                if(n==0) for(int p=0;p<people;p++) Call(g,"SetCarouselRoom",p,openDoors[p]);
                g.GetType().GetField("carouselClock",Private).SetValue(g,PixelSurvivalGame.DoorSeconds-n*.05f);
                Call(g,"UpdateCarouselBots",.05f);
            }
            var rooms=Read<int[]>(g,"carouselRoom");
            var pos=Read<Vector2[]>(g,"botPosition");
            var counts=Read<int[]>(g,"roomCount");
            Check(counts.Sum()+Enumerable.Range(0,total-people).Count(i=>rooms[i+2]<0)==total,"Occupancy");
            Check(counts.Select((count,d)=>count<=capacities[d]).All(valid=>valid),"Overfull room");
            for(int i=0;i<total-people;i++) Check(rooms[i+2]>=0||pos[i].magnitude>4.1f,"Stranded on carousel: "+i);
            for(int d=0;d<counts.Length;d++)
                Check(counts[d]==rooms.Count(r=>r==d),"Room count differs from actual arrivals");
        }
        var frames=root.Cast<Transform>().Where(t=>t.name.StartsWith("Habitación ")).Take(9).ToArray();
        Check(frames.Length==9 && frames.All(t=>t.Find("Techo continuo")!=null),"Open roof");
        // A human takes the last place while a bot with a reservation is at the threshold.
        Call(g,"BeginTrial",2);
        Read<int[]>(g,"capacity")[0]=2;
        Call(g,"OpenCarouselDoors");
        Call(g,"SetCarouselRoom",0,0);
        Call(g,"SetCarouselRoom",1,0);
        var doors=(Vector2[])typeof(PixelSurvivalGame).GetField("CarouselDoors",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
        Read<Vector2[]>(g,"botPosition")[0]=doors[0];
        Read<float[]>(g,"botClock")[0]=1;
        Call(g,"UpdateCarouselBots",.05f);
        Check(Read<int[]>(g,"roomCount")[0]==2 && Read<int[]>(g,"carouselRoom")[2]!=0,"Bot entered a full room");
        Call(g,"BeginTrial",4); Call(g,"LateUpdate");
        var actors=Read<System.Collections.Generic.List<GameObject>>(stage,"actors").Where(a=>a.activeSelf).ToArray();
        Check(actors.Length==80 && actors.Select(a=>a.transform.position.z).Distinct().Count()==1,"Tug lineup");
        Check(Badge(actors[1])=="002" && Badge(actors[2])=="003" && Badge(actors[^1])=="080","Co-op roster numbering");
        Check(actors.Select(a=>a.GetComponent<SpriteRenderer>().sprite.texture.name).Distinct().Count()==7,"Hair lost in pull animation");
        Check(actors.All(a=>a.GetComponent<SpriteRenderer>().sprite.name.Contains("_Pull_")),"Missing grip pose");
        stage.PlayTugPull(0,true,1);
        Read<float[]>(stage,"tugPullAt")[0]=Time.time-.26f;
        Call(g,"LateUpdate");
        Check(actors[0].GetComponent<SpriteRenderer>().sprite.name.EndsWith("_3"),"Missing accented pull");
        var camera=Camera.main;
        foreach(var a in actors){
            var p=camera.WorldToViewportPoint(a.transform.position);
            Check(p.x>.01f && p.x<.99f && p.y>.02f && p.y<.98f,"Tug cropped");
        }
        Call(g,"BeginTrial",3); Call(g,"LateUpdate");
        Check(cast.Any(a=>a.GetComponent<SpriteRenderer>().sprite.texture.name.StartsWith("Green_Flashlight")),"Missing flashlight");
        Call(g,"BeginTrial",7); Call(g,"LateUpdate");
        Check(Read<bool>(g,"towers"),"Two survivors require towers");
        foreach(int lost in new[]{0,1}){
            Call(g,"StartGame",2); Read<bool[]>(g,"playerAlive")[lost]=false;
            Call(g,"BeginTrial",7); Call(g,"LateUpdate");
            Check(!Read<bool>(g,"towers") && Read<bool[]>(g,"playerAlive")[1-lost],"Solo survivor requires dinner");
        }
        var vipSkins=root.Cast<Transform>().Where(t=>t.name=="VIP de traje negro" && t.gameObject.activeSelf)
            .Select(t=>t.GetComponent<SpriteRenderer>().sprite.texture.name).Distinct().ToArray();
        Check(vipSkins.Contains("Black_Unarmed") && vipSkins.Contains("Black_Knife"),"Missing VIP variants");
        ValidateSurvival(g);
    }
}
