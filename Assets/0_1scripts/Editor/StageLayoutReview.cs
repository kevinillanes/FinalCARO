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
        if(preview<0 && !SessionState.GetBool("StageLayoutReview",false)) return;
        SessionState.SetBool("StageLayoutReview",false);
        try
        {
            var g=UnityEngine.Object.FindFirstObjectByType<PixelSurvivalGame>();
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
            Call(g,"StartGame",1);Call(g,"BeginTrial",3);
            var nightBots=Read<bool[]>(g,"botRunnerAlive");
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
            Debug.Log("RIVAL_BEHAVIOR_PASS");
            Call(g,"BeginTrial",6);
            foreach(float sign in new[]{-1f,1f})
            foreach(float turn in new[]{.2f,1f}){
                Read<float[]>(g,"dialSign")[0]=sign;
                Read<float[]>(g,"dialTurn")[0]=turn;
                Read<float[]>(g,"targetPhase")[0]=.66f;
                float Angle(float time)=>(float)Call(g,"DialPosition",0,time)*360;
                Check(Mathf.Abs(Mathf.DeltaAngle(Angle(0),Angle(1)))<.001f,"Needle jumped between rotations");
                Check(Mathf.Abs(Mathf.DeltaAngle(Angle(.66f),315f))<.001f,"Needle missed the fixed target");
                for(int tick=1;tick<100;tick++){
                    float time=tick/100f;
                    float e=(float)Call(g,"DialError",0,time,time);
                    bool onArc=Mathf.Abs(Mathf.DeltaAngle(Angle(time),315f))<=18f;
                    Check(onArc==(e<=.05f),"White arc disagrees with input");
                }
            }
            for(int mask=0;mask<4;mask++){
                Call(g,"StartGame",2); Call(g,"BeginTrial",6); Keys();
                var targets=Read<float[]>(g,"targetPhase");
                targets[0]=.64f; targets[1]=.72f;
                Keys((mask&1)!=0?Key.Space:Key.None);Call(g,"UpdateRopeRound",keyboard,.64f*1.75f);
                Keys((mask&2)!=0?Key.Enter:Key.None);Call(g,"UpdateRopeRound",keyboard,.08f*1.75f);
                Keys();Call(g,"UpdateRopeRound",keyboard,.12f*1.75f);
                var alive=Read<bool[]>(g,"playerAlive");
                Check(alive[0]==((mask&1)!=0) && alive[1]==((mask&2)!=0),"Independent rope input "+mask);
                if(mask==0){Check(Read<object>(g,"screen").ToString()=="GameOver","Both out");continue;}
                float total=0;
                for(int turn=0;turn<20;turn++){
                    g.GetType().GetField("ropeTurn",Private).SetValue(g,turn);
                    total+=(float)g.GetType().GetProperty("RotationSeconds",Private).GetValue(g);
                }
                Check(Mathf.Abs(total-29.4f)<.01f,"Rope duration");
                Call(g,"BeginTrial",7); Call(g,"LateUpdate");
                Check(Read<bool>(g,"towers")==(mask==3),"Final route "+mask);
            }
            Call(g,"StartGame",1);Call(g,"BeginTrial",6);
            float seconds=0;
            while(seconds<38 && Read<object>(g,"screen").ToString()=="Round"){
                float phase=Read<float>(g,"ropePhase"),target=Read<float[]>(g,"targetPhase")[0];
                float period=(float)g.GetType().GetProperty("RotationSeconds",Private).GetValue(g);
                const float dt=.04f;
                Keys(phase<=target && phase+dt/period>=target ? Key.Space:Key.None);
                Call(g,"UpdateRopeRound",keyboard,dt); seconds+=dt;
            }
            Check(Read<object>(g,"screen").ToString()=="Result" && Mathf.Abs(seconds-29.4f)<.09f,"Full rope run drifted: "+seconds);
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
            System.Array.Clear(Read<bool[]>(g,"botRunnerAlive"),0,50);
            var fighters=Read<Array>(g,"finalists");
            void SetFighter(int id,string field,object value){
                var data=fighters.GetValue(id);
                data.GetType().GetField(field).SetValue(data,value);fighters.SetValue(data,id);
            }
            SetFighter(0,"pos",new Vector2(-6,0));SetFighter(1,"pos",new Vector2(-5.5f,0));
            SetFighter(0,"item",1);SetFighter(1,"hp",2);SetFighter(1,"dodge",.2f);
            Call(g,"Strike",0,1,false);
            Check(Read<bool[]>(g,"playerAlive")[1],"Dodge ignored");
            SetFighter(1,"dodge",0f);Call(g,"Strike",0,1,false);Keys();Call(g,"UpdateFinal",keyboard,.02f);
            Check(Read<int>(g,"champion")==0 && Read<object>(g,"screen").ToString()=="Victory","Last human did not win");
            Debug.Log("SURVIVAL_PASS full 29.4s round, all four rope outcomes, cookie handoffs, shots, shoves, dodge, both finals, human and NPC victories");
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
        Check(contestants.Length == 51 && contestants.Select(Badge).Distinct().Count()==51,"Duplicate solo participant numbers");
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
        for(int n=0;n<=5;n++) Check(((Texture2D)Call(g,"CookieFace",n)).width==180,"Cookie");
        foreach(int people in new[]{1,2})
        foreach(int total in new[]{20,23,50+people})
        for(int layout=0;layout<3;layout++)
        {
            Call(g,"StartGame",people);
            var alive=Read<bool[]>(g,"botRunnerAlive");
            for(int i=0;i<alive.Length;i++) alive[i]=i<total-people;
            Call(g,"BeginTrial",2); Call(g,"LateUpdate");
            var capacities=Read<int[]>(g,"capacity");
            Check(capacities.Distinct().Count()==4,"Missing room sizes");
            Call(g,"OpenCarouselDoors");
            for(int n=0;n<340;n++){
                if(n==0) for(int p=0;p<people;p++) Call(g,"SetCarouselRoom",p,p);
                g.GetType().GetField("carouselClock",Private).SetValue(g,17f-n*.05f);
                Call(g,"UpdateCarouselBots",.05f);
            }
            var rooms=Read<int[]>(g,"carouselRoom");
            var pos=Read<Vector2[]>(g,"botPosition");
            var counts=Read<int[]>(g,"roomCount");
            Check(counts.Sum()+Enumerable.Range(0,total-people).Count(i=>rooms[i+2]<0)==total,"Occupancy");
            Check(counts.Select((count,d)=>count<=capacities[d]).All(valid=>valid),"Overfull room");
            for(int i=0;i<total-people;i++) Check(rooms[i+2]>=0||pos[i].magnitude>4.1f,"Stranded on carousel: "+i);
            Check(counts.Sum()==Math.Min(total,capacities.Sum()),$"Unused places ({people} humans, {total} riders, layout {layout}): {string.Join(",",counts)} / {string.Join(",",capacities)}");
        }
        var frames=root.Cast<Transform>().Where(t=>t.name.StartsWith("Habitación ")).Take(9).ToArray();
        Check(frames.Length==9 && frames.All(t=>t.Find("Techo continuo")!=null),"Open roof");
        // A human takes the last place while a bot with a reservation is at the threshold.
        Call(g,"BeginTrial",2);
        Read<int[]>(g,"capacity")[0]=2;
        Call(g,"OpenCarouselDoors");
        Call(g,"SetCarouselRoom",0,0);
        Call(g,"SetCarouselRoom",1,0);
        Read<int[]>(g,"destination")[0]=0;
        var doors=(Vector2[])typeof(PixelSurvivalGame).GetField("CarouselDoors",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
        Read<Vector2[]>(g,"botPosition")[0]=doors[0];
        Read<float[]>(g,"botClock")[0]=1;
        Call(g,"UpdateCarouselBots",.05f);
        Check(Read<int[]>(g,"roomCount")[0]==2 && Read<int[]>(g,"destination")[0]!=0,"Bot entered a full room");
        Call(g,"BeginTrial",4); Call(g,"LateUpdate");
        var actors=Read<System.Collections.Generic.List<GameObject>>(stage,"actors").Where(a=>a.activeSelf).ToArray();
        Check(actors.Length==52 && actors.Select(a=>a.transform.position.z).Distinct().Count()==1,"Tug lineup");
        Check(Badge(actors[1])=="002" && Badge(actors[2])=="003" && Badge(actors[^1])=="052","Co-op roster numbering");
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
