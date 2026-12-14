using System.Collections.Generic;
using UnityEngine;

// Coordinates are in track space. LAN sends the resulting positions in its normal snapshots.
internal sealed class FinishArea
{
    private readonly bool[] occupied = new bool[100];
    private readonly Vector2[] targets = new Vector2[102];
    internal readonly Vector2[] Positions = new Vector2[102];

    internal bool Walk(int id, float lane, float dt)
    {
        if (targets[id].y == 0)
        {
            int best = -1;
            float cost = float.MaxValue;
            for (int i = 0; i < occupied.Length; i++)
            {
                if (occupied[i]) continue;
                float x = (i % 10 - 4.5f) * 1.6f;
                float distance = Mathf.Abs(x - lane) + (i / 10) * 1.25f;
                if (distance >= cost) continue;
                cost = distance;
                best = i;
                targets[id] = new Vector2(x, 33f + (i / 10) * 1.2f);
            }
            occupied[best] = true;
            Positions[id] = new Vector2(lane, 31f);
        }
        Positions[id] = Vector2.MoveTowards(Positions[id], targets[id], 5.5f * dt);
        return Positions[id] != targets[id];
    }

    internal Vector3 Feet(int id, Vector3 track, ref bool walking)
    {
        Vector2 p = Positions[id];
        if (p.y == 0) return track;
        walking = p != targets[id];
        return new Vector3(p.x, track.y, p.y);
    }
}

/// <summary>Builds the campaign arenas as small, perspective 3D sets while keeping play on a readable plane.</summary>
public sealed partial class CampaignStage25D : MonoBehaviour
{
    private const int Title = 0, Kidnap = 1, Round = 2, Result = 3, Insider = 4, Betrayal = 5, Ending = 6, GameOver = 7, Vote = 8, Interlude = 9, Welcome = 11, Victory = 13;
    private const int RedLight = (int)PixelSurvivalGame.Trial.RedLight, Cookie = (int)PixelSurvivalGame.Trial.Cookie,
        Carousel = (int)PixelSurvivalGame.Trial.Carousel, Night = (int)PixelSurvivalGame.Trial.Night,
        Tug = (int)PixelSurvivalGame.Trial.Tug, Bridge = (int)PixelSurvivalGame.Trial.Bridge, Rope = (int)PixelSurvivalGame.Trial.Rope, Final = (int)PixelSurvivalGame.Trial.Final;
    private bool builtTowers;
    private int rosterSlots = 31;
    internal FinishArea Arrival = new FinishArea();
    internal float[] TrackLanes={-2.3f,2.3f};
    internal float RivalLane;
    private int rosterHumans = 1;
    private readonly List<GameObject> actors = new List<GameObject>();
    private Transform stageRoot;
    private Camera sceneCamera;
    private Material floorMat, roomFloorMat, wallMat, darkMat, greenMat, grassMat, redMat, pinkMat, blueMat, glassMat, goldMat, whiteMat, woodMat, skinMat;
    private readonly List<(SpriteRenderer image,CastSkin skin)> spectators=new List<(SpriteRenderer,CastSkin)>();
    private float[] tugPullAt, tugEffort;
    private float leftSurge, rightSurge;
    private Sprite[] dollFrames;
    private GameObject ropeMarker, doll, van;
    private ArenaCharacterArt characterArt;
    private readonly Dictionary<GameObject, ArenaCharacterPose> poses = new Dictionary<GameObject, ArenaCharacterPose>();
    private readonly HashSet<Renderer> cutaway = new HashSet<Renderer>();
    private readonly RaycastHit[] obstructionHits = new RaycastHit[64];
    private float sizeVelocity;
    private Renderer signalLamp;
    private GameObject leftTree,rightTree;
    private float tugEnd;
    private bool[] tugAllies;
    public void SetFinishTrees(GameObject left,GameObject right){leftTree=left; rightTree=right;}
    private Vector3[] jumpStart, jumpEnd;
    private float[] jumpBlend;
    private Material sandstone, terracotta, trackSoil;
    private Texture2D aggregate, floorTiles;
    private SpriteRenderer dollRenderer;
    private LineRenderer shotTrail, tugRope, tugRopeFiberA, tugRopeFiberB;
    private readonly List<GameObject> bridgeLeft = new List<GameObject>();
    private readonly List<GameObject> bridgeRight = new List<GameObject>();
    private int lastScreen = -1, lastTrial = -1;
    private float animClock, ropeCenter, ropeSpeed, dollFrame;
    private Vector3 cameraVelocity;
    private bool cameraReady;
    private static readonly Color FieldGreen = new Color(.20f, .37f, .24f);
    private static readonly Color WarmLight = new Color(1f, .79f, .50f);

    private void Awake()
    {
        sceneCamera = Camera.main;
        if (sceneCamera == null) sceneCamera = FindAnyObjectByType<Camera>();
        if (sceneCamera != null)
        {
            sceneCamera.orthographic = true;
            sceneCamera.fieldOfView = 48f;
            sceneCamera.nearClipPlane = .1f;
            sceneCamera.farClipPlane = 160f;
            sceneCamera.backgroundColor = new Color(.035f, .045f, .09f);
            AimCamera(new Vector3(0f, 1.2f, 1.5f));
        }

        floorMat = MakeMaterial(new Color(.18f, .21f, .25f));
        roomFloorMat = MakeMaterial(new Color(.24f, .29f, .21f));
        wallMat = MakeMaterial(new Color(.18f, .20f, .27f));
        darkMat = MakeMaterial(new Color(.025f, .035f, .07f));
        greenMat = MakeMaterial(new Color(.03f, .34f, .23f));
        grassMat = MakeMaterial(FieldGreen);
        redMat = MakeMaterial(new Color(.78f, .035f, .045f));
        pinkMat = MakeMaterial(new Color(.90f, .17f, .33f));
        blueMat = MakeMaterial(new Color(.12f, .39f, .72f));
        glassMat = MakeGlassMaterial(new Color(.48f, .75f, .84f, .55f));
        goldMat = MakeMaterial(new Color(.98f, .70f, .24f));
        whiteMat = MakeMaterial(new Color(.82f, .87f, .90f));
        woodMat = MakeMaterial(new Color(.32f, .19f, .12f));
        skinMat = MakeMaterial(new Color(.91f, .69f, .48f));
        characterArt = new ArenaCharacterArt();
        sandstone=MakeMaterial(new Color(.78f,.62f,.40f));
        terracotta=MakeMaterial(new Color(.57f,.24f,.16f));
        trackSoil=MakeMaterial(new Color(.85f,.71f,.5f));
        aggregate=SurfacePrint(false); floorTiles=SurfacePrint(true);
        trackSoil.SetTexture("_BaseMap",aggregate);
        trackSoil.SetTextureScale("_BaseMap",new Vector2(9,29));
        floorMat.SetTexture("_BaseMap",floorTiles);
        floorMat.SetTextureScale("_BaseMap",new Vector2(9,10));
        dollFrames = LoadDollFrames();
        if (stageRoot == null)
        {
            var root = new GameObject("2.5D Campaign Stage");
            stageRoot = root.transform;
        }
        BuildStage(Title, RedLight);
    }

    private void LateUpdate()
    {
        animClock+=Time.deltaTime;
        for(int i=0;i<spectators.Count;i++)
        {
            var person=spectators[i];
            person.image.sprite=characterArt.Frame(person.skin,CastMotion.Idle,1,(Mathf.FloorToInt(animClock*6)+i)%5);
        }
    }

    private void OnDestroy()
    {
        foreach(var icon in itemIcons)if(icon!=null){Destroy(icon.texture);Destroy(icon);}
        if (carouselCanopy != null) Destroy(carouselCanopy);
        if (bankGlass != null) Destroy(bankGlass);
        if (stageRoot != null) Destroy(stageRoot.gameObject);
        characterArt?.Dispose();
        Destroy(aggregate); Destroy(floorTiles); Destroy(trackSoil);
        Material[] materials = { floorMat, roomFloorMat, wallMat, darkMat, greenMat, grassMat, redMat, pinkMat, blueMat, glassMat, goldMat, whiteMat, woodMat, skinMat, sandstone, terracotta };
        foreach (Material material in materials) if (material != null) Destroy(material);
        if (dollFrames != null) foreach (Sprite sprite in dollFrames) if (sprite != null) Destroy(sprite);
    }

    public void Present(int screen, int trial, int humanCount, float phase, float progress, float progress2, bool greenLight,
        int shotVictim, float jumpOne, float jumpTwo, bool movingOne, bool movingTwo, Vector2 playerOne, Vector2 playerTwo, Vector2[] bots,
        bool[] playerAlive, bool[] botAlive, bool[] bridgeSide, bool[] nightHostile, bool[] knownGlass, bool[,] safeBridge, bool[] tugTeams)
    {
        trial = Mathf.Clamp(trial, 0, Final);
        rosterHumans = humanCount;
        tugAllies=tugTeams;
        if(trial==Rope){int riders=0;foreach(bool b in botAlive)if(b)riders++;foreach(bool p in playerAlive)if(p)riders++;if(lastTrial!=Rope || !IsTrialSet(lastScreen)) swingSpan=Mathf.Max(9.7f,1.4f+.63f*riders);}
        bool rosterChanged=rosterSlots!=2+botAlive.Length || (trial==Final && builtTowers!=Towers);
        rosterSlots = 2 + botAlive.Length;
        if (!rosterChanged && trial==lastTrial && IsTrialSet(screen) && IsTrialSet(lastScreen))
            lastScreen=screen;
        else if (rosterChanged || screen != lastScreen || trial != lastTrial)
        {
            if(trial==Tug && IsTrialSet(screen))
            {
                int left=humanCount,right=0;
                for(int i=0;i<botAlive.Length;i++) if(botAlive[i]) { if(tugAllies[i])left++;else right++; }
                tugEnd=Mathf.Max(6.3f,2.1f+1.28f*(Mathf.Max(left,right)-1));
            }
            BuildStage(screen, trial);
        }
        if (sceneCamera != null)
        {
            FrameArena(screen, trial, phase, humanCount, playerAlive[0]?progress:progress2, playerAlive[1]?progress2:progress, playerAlive[0]?playerOne:playerTwo, playerAlive[1]?playerTwo:playerOne);
        }
        UpdateActors(screen == Interlude ? Round : screen, trial, humanCount, phase, progress, progress2, greenLight, shotVictim, jumpOne, jumpTwo, movingOne, movingTwo,
            playerOne, playerTwo, bots, playerAlive, botAlive, bridgeSide, nightHostile, knownGlass, safeBridge);
    }

    private static bool IsTrialSet(int screen) => screen==Round || screen==Result || screen==GameOver || screen==Interlude;

    private void BuildStage(int screen, int trial)
    {
        builtTowers=Towers;
        lastScreen = screen;
        lastTrial = trial;
        carouselPlatform = null;
        cutaway.Clear();
        poses.Clear(); spectators.Clear();
        signalLamp=null;
        cameraReady=false;
        foreach (Transform child in stageRoot) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        actors.Clear(); bridgeLeft.Clear(); bridgeRight.Clear(); ropeMarker = doll = van = null; dollRenderer = null;
        shotTrail = tugRope = tugRopeFiberA = tugRopeFiberB = null;
        ArenaView.KeyLight(stageRoot);
        AddLight("Stage Key Light", new Vector3(-5f, 11f, -7f), 1.15f, 15f);
        AddLight("Warm Fill", new Vector3(6f, 8f, 5f), .75f, 11f);
        if (screen == Kidnap) { BuildKidnap(); return; }
        if (screen == Round || screen == Interlude) BuildTrial(trial);
        else if (screen == Vote || screen == Welcome) { BuildDormitory(); if (screen == Welcome) BuildWelcome(); }
        else if (screen == Insider || screen == Betrayal) BuildNarrativeRoom(screen);
        else if (screen == Result || screen == GameOver) BuildTrial(trial);
        else if (screen == Victory || screen == Ending) BuildWinnerExit();
        else BuildLobby();

    }

    private void BuildTrial(int trial)
    {
        switch (trial)
        {
            case RedLight: BuildRedLight(); break;
            case Cookie: BuildCookieRoom(); break;
            case Carousel: BuildCarousel(); break;
            case Night: BuildDormitory(); break;
            case Tug: BuildTug(); break;
            case Bridge: BuildBridge(); break;
            case Rope: BuildSwingDeck(); break;
            default: BuildFinal(); break;
        }
    }

    private void BuildLobby()
    {
        sceneCamera.backgroundColor = new Color(.025f, .035f, .075f);
        Box("Lobby Floor", new Vector3(0f, -.32f, 1f), new Vector3(20f, .6f, 25f), floorMat);
        Box("Back Wall", new Vector3(0f, 3.2f, 11.5f), new Vector3(20f, 7f, .6f), wallMat);
        PaintWall("Dormitory Background", new Vector3(0f, 3.2f, 11.08f), new Vector2(19.5f, 6.6f));
        Box("Left Wall", new Vector3(-9.8f, .25f, 1f), new Vector3(.5f,.5f,22f), wallMat);
        Box("Right Wall", new Vector3(9.8f, 2.8f, 1f), new Vector3(.5f, 6f, 22f), wallMat);
        for (int i = 0; i < 8; i++)
        {
            Box("Wall Light " + i, new Vector3(-7.8f + i * 2.2f, 4.8f, 11.12f), new Vector3(.16f, 2.3f, .13f), i % 2 == 0 ? pinkMat : blueMat);
            Box("Floor Stripe " + i, new Vector3(-8.7f + i * 2.5f, .015f, -5f), new Vector3(.035f, .025f, 13f), goldMat);
        }
        for (int i = 0; i < 7; i++) actors.Add(Actor(false));
        actors.Add(Actor(true)); actors.Add(Actor(true));
    }

    private void BuildKidnap()
    {
        sceneCamera.backgroundColor = new Color(.012f, .02f, .045f);
        Box("Night Road", new Vector3(0f, -.3f, 1f), new Vector3(25f, .5f, 32f), darkMat);
        for (int i = 0; i < 9; i++)
        {
            Box("Road Mark " + i, new Vector3(-10f + i * 2.5f, -.02f, -7f + (i % 2) * 15f), new Vector3(.08f, .025f, 3.2f), whiteMat);
            Box("Street Lamp " + i, new Vector3(-10f + i * 2.5f, 2.9f, 8f), new Vector3(.12f, 5.8f, .12f), wallMat);
            Sphere("Lamp Glow " + i, new Vector3(-10f + i * 2.5f, 5.8f, 8f), .23f, goldMat);
        }
        van=Vehicle("MinivanBlack");
        for (int i = 0; i < 4; i++) actors.Add(Actor(i == 0));
        actors.Add(Actor(true)); actors.Add(Actor(true));
    }

    private GameObject Vehicle(string spriteName)
    {
        var vehicle=new GameObject(spriteName);
        vehicle.transform.SetParent(stageRoot,false);
        vehicle.transform.rotation=ArenaView.Rotation;
        var renderer=vehicle.AddComponent<SpriteRenderer>();
        renderer.sprite=Resources.Load<Sprite>("Vehicles/"+spriteName);
        renderer.spriteSortPoint=SpriteSortPoint.Pivot;
        return vehicle;
    }

    private void BuildRedLight()
    {
        sceneCamera.backgroundColor = new Color(.47f, .64f, .71f);
        BuildCourtyard();
        Box("Pista de albero", new Vector3(0f, -.35f, 10f), new Vector3(18f, .7f, 58f), trackSoil);
        Box("Left Track Boundary", new Vector3(-8.4f, .035f, 10f), new Vector3(.08f, .035f, 56f), whiteMat);
        Box("Right Track Boundary", new Vector3(8.4f, .035f, 10f), new Vector3(.08f, .035f, 56f), whiteMat);
        for (int lane = -1; lane <= 1; lane++)
            Box("Track Lane Divider " + lane, new Vector3(lane * 4.2f, .025f, 10f), new Vector3(.035f, .025f, 48f), whiteMat);
        Box("Start Line", new Vector3(0f, .04f, -12f), new Vector3(16.5f, .07f, .18f), whiteMat);
        Box("Finish Line", new Vector3(0f, .04f, 31f), new Vector3(16.5f, .07f, .2f), redMat);
        Box("Zona de salvados",new Vector3(0,-.34f,38.6f),new Vector3(18,.72f,15),greenMat);
        for(int side=-1;side<=1;side+=2)
            Box("Borde de llegada",new Vector3(side*8.4f,.04f,38.6f),new Vector3(.09f,.03f,15),whiteMat);
        if(leftTree!=null) Instantiate(leftTree,new Vector3(-3.6f,.0f,44.8f),Quaternion.identity,stageRoot);
        if(rightTree!=null) Instantiate(rightTree,new Vector3(3.6f,.0f,44.8f),Quaternion.Euler(0,37f,0),stageRoot);
        Box("Galería de llegada",new Vector3(0,2.75f,48f),new Vector3(17,5.5f,4),sandstone);
        Box("Cornisa de control",new Vector3(0,5.62f,48),new Vector3(17.6f,.34f,4.6f),terracotta);
        for(int side=-1;side<=1;side+=2){
            Box("Portón de salida",new Vector3(side*5,1.72f,45.93f),new Vector3(3.4f,3.45f,.18f),blueMat);
            for(int pane=0;pane<3;pane++) Box("Ventana de vigilancia",new Vector3(side*(2+pane*2.25f),4.45f,45.9f),new Vector3(1.65f,.75f,.15f),glassMat);
        }
        BuildDoll();
        doll.transform.localRotation=Quaternion.Euler(0,ArenaView.Yaw,0);
        Cylinder("Poste de señal",new Vector3(7.8f,.81f,31.2f),.10f,1.62f,darkMat);
        signalLamp=Sphere("Semáforo de meta",new Vector3(7.8f,1.77f,31.2f),.4f,greenMat).GetComponent<Renderer>();
        for (int i = 0; i < rosterSlots; i++) actors.Add(Actor(false));
        actors.Add(Actor(true)); actors.Add(Actor(true)); actors.Add(Actor(true));
        var trailObject = new GameObject("Guard Shot Trail"); trailObject.transform.SetParent(stageRoot, false);
        shotTrail = trailObject.AddComponent<LineRenderer>();
        shotTrail.positionCount = 2; shotTrail.startWidth = .055f; shotTrail.endWidth = .025f;
        shotTrail.material = goldMat; shotTrail.startColor = new Color(1f, .9f, .55f); shotTrail.endColor = new Color(1f, .34f, .1f);
        shotTrail.enabled = false;
    }

    private void BuildTug()
    {
        sceneCamera.backgroundColor = new Color(.28f, .49f, .71f);
        for (int i = 0; i < 7; i++)
        {
            float x = -10f + (i % 4) * 6.4f;
            float z = 8f + (i / 4) * 5f;
            Sphere("High Cloud", new Vector3(x, 8f + (i % 3) * .8f, z), 2.1f, whiteMat).transform.localScale = new Vector3(3.2f, 1.1f, 1.5f);
        }
        for (int i = 0; i < 2; i++)
        {
            float x = (i==0?-1:1)*(tugEnd+1.6f)*.5f;
            Box("Floating Team Platform", new Vector3(x,2.4f,1.5f),new Vector3(tugEnd-.2f,.65f,4.6f),i==0?blueMat:redMat);
            for (int p = 0; p < 4; p++)
                Cylinder("Platform Support", new Vector3(x - 2.8f + p * 1.85f, -1.1f, i == 0 ? -1f : 4f), .16f, 6f, whiteMat);
        }
        tugPullAt=new float[rosterSlots];
        tugEffort=new float[rosterSlots];
        System.Array.Fill(tugPullAt,-10f);
        leftSurge=rightSurge=0;
        ropeCenter = .5f; ropeSpeed = 0f;
        tugRope = CreateRopeLine("Tug Rope", .19f, new Color(.34f, .19f, .12f), woodMat);
        tugRopeFiberA = CreateRopeLine("Tug Rope Twist A", .045f, new Color(.61f, .39f, .23f), woodMat);
        tugRopeFiberB = CreateRopeLine("Tug Rope Twist B", .045f, new Color(.20f, .11f, .08f), woodMat);
        ropeMarker = Box("Rope Marker", new Vector3(0f, 4.15f, 1.5f), new Vector3(.34f, .52f, .38f), goldMat);
        for (int i=0;i<rosterSlots;i++) actors.Add(Actor(false));
    }

    private void BuildBridge()
    {
        jumpStart=new Vector3[rosterSlots]; jumpEnd=new Vector3[rosterSlots]; jumpBlend=new float[rosterSlots];
        sceneCamera.backgroundColor = new Color(.012f, .018f, .055f);
        Box("Bridge Departure",new Vector3(0,2.4f,-8.05f),new Vector3(5,.3f,2.1f),floorMat);
        Box("Bridge Void Base", new Vector3(0f, -5f, 3f), new Vector3(22f, .4f, 30f), darkMat);
        Box("Desembarco",new Vector3(0,2.4f,11.45f),new Vector3(5,.4f,4),floorMat);
        for(int lane=-1;lane<=1;lane+=2)
            Box("Viga longitudinal",new Vector3(lane*2.12f,2.15f,1.1f),new Vector3(.16f,.18f,20),goldMat);
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 5; i++)
                Cylinder("Bridge Suspension Cable", new Vector3(side * 2.6f, 4.8f, -6f + i * 3.6f), .045f, 11f, glassMat);
        for (int i = 0; i < 8; i++)
        {
            float z = -6f + i * 2.05f;
            GameObject left = Box("Left Glass Panel " + i, new Vector3(-1.05f, 2.4f, z), new Vector3(1.9f, .22f, 1.78f), glassMat);
            GameObject right = Box("Right Glass Panel " + i, new Vector3(1.05f, 2.4f, z), new Vector3(1.9f, .22f, 1.78f), glassMat);
            bridgeLeft.Add(left); bridgeRight.Add(right);
        }
        for (int i=0;i<rosterSlots;i++) actors.Add(Actor(false));
    }

    private Transform vestibule;
    private readonly Transform[] sugarDoors=new Transform[4];

    private void BuildSugarVestibule()
    {
        vestibule=new GameObject("Antesala de las cuatro puertas").transform;
        vestibule.SetParent(stageRoot,false);
        vestibule.SetPositionAndRotation(new Vector3(60,0,30),Quaternion.Euler(0,ArenaView.Yaw,0));
        Box("Pavimento",new Vector3(0,-.15f,0),new Vector3(17,.3f,11),roomFloorMat,vestibule);
        Box("Fondo de galería",new Vector3(0,2.35f,4),new Vector3(17,4.7f,.32f),wallMat,vestibule);
        for(int d=0;d<4;d++){
            float x=(d-1.5f)*3.8f;
            for(int side=-1;side<=1;side+=2)
                Box("Jamba",new Vector3(x+side*1.4f,1.85f,2),new Vector3(.39f,3.7f,4),sandstone,vestibule);
            Box("Dintel",new Vector3(x,3.82f,2),new Vector3(3.2f,.35f,4),terracotta,vestibule);
            var hinge=new GameObject("Puerta "+(d+1)).transform;
            hinge.SetParent(vestibule,false);hinge.localPosition=new Vector3(x-1.2f,0,-.14f);
            sugarDoors[d]=hinge;
            Box("Hoja",new Vector3(1.2f,1.8f,0),new Vector3(2.4f,3.6f,.18f),d%2==0?blueMat:pinkMat,hinge);
            var number=new GameObject("Número "+(d+1)).AddComponent<TextMesh>();
            number.transform.SetParent(hinge,false);
            number.transform.localPosition=new Vector3(1.2f,2.2f,-.14f);
            number.anchor=TextAnchor.MiddleCenter;
            number.fontSize=64;
            number.characterSize=.16f;
            number.text=(d+1).ToString();
            Box("Umbral",new Vector3(x,.025f,-.75f),new Vector3(2.55f,.05f,1.25f),goldMat,vestibule);
        }
        vestibule.gameObject.SetActive(false);
    }

    internal void ShowSugarDoors(int turn,int chosen,float reveal)
    {
        if(vestibule==null)return;
        bool choosing=chosen<0 || reveal>0;
        bool leaving=vestibule.gameObject.activeSelf && !choosing;
        vestibule.gameObject.SetActive(choosing);
        if(!choosing){if(leaving)cameraReady=false;return;}
        float t=chosen<0?0:Mathf.SmoothStep(0,1,1-reveal/.75f);
        for(int d=0;d<4;d++)sugarDoors[d].localRotation=Quaternion.Euler(0,d==chosen?-82*t:0,0);
        float x=chosen<0?0:(chosen-1.5f)*3.8f;
        Vector3 feet=vestibule.TransformPoint(new Vector3(x*t,.04f,Mathf.Lerp(-3.6f,1.4f,t)));
        PlaceActor(actors[turn],feet,false,t>0,0);
        if(chosen>=0){
            var pose=poses[actors[turn]];
            actors[turn].GetComponent<SpriteRenderer>().sprite=characterArt.Frame(pose.Skin,t<.32f?CastMotion.Interact:CastMotion.Walk,3,(int)(t*11)%6,pose.Participant,pose.Human);
        }
        AimCamera(vestibule.TransformPoint(new Vector3(x*t*.4f,1.7f,0)),false,Mathf.Max(4.9f,8.7f/sceneCamera.aspect)-t*.4f);
    }

    private GameObject[] cookieTins;
    private Vector3[] cookiePlaces;
    private Vector3 cookieGuard;
    private float cookieHalfWidth, cookieHalfDepth;

    private Vector3 CookiePlace(int slot,bool occupied)
    {
        var tin=cookieTins[slot];
        if(tin!=null && tin.activeSelf!=occupied)tin.SetActive(occupied);
        return cookiePlaces[slot];
    }

    private void FrameCookieRoom(bool story)
    {
        float size=Mathf.Max((cookieHalfWidth+2.9f)/sceneCamera.aspect,
            (cookieHalfDepth*.58f+2.1f)/(story?.65f:.87f));
        // The story caption occupies the lower third of the viewport.
        Vector3 focus=Vector3.up*.9f;
        if(story)focus-=ArenaView.Rotation*Vector3.up*(size*.31f);
        AimCamera(focus,false,size);
    }

    private void BuildCookieRoom()
    {
        BuildSugarVestibule();
        sceneCamera.backgroundColor=new Color(.018f,.024f,.05f);
        // The second local slot is unused in solo. LAN uses one slot per participant.
        int count=rosterSlots-(rosterHumans==1?1:0);
        int columns=count<=50?13:count<=80?16:17;
        int rows=(count+columns-1)/columns;
        const float spacing=1.65f, rowGap=4.6f;
        cookieHalfWidth=columns*spacing*.5f;
        cookieHalfDepth=(rows-1)*rowGap*.5f;
        cookieTins=new GameObject[rosterSlots];
        cookiePlaces=new Vector3[rosterSlots];
        var room=new GameObject("Obrador").transform;
        room.SetParent(stageRoot,false);
        Box("Pavimento del obrador",new Vector3(0,-.3f,0),new Vector3(2*cookieHalfWidth+6,.6f,2*cookieHalfDepth+9),darkMat,room);
        PaintWall("Mural del obrador",new Vector3(0,2.4f,cookieHalfDepth+2.7f),new Vector2(2*cookieHalfWidth+6,4.8f),room);
        room.localRotation=Quaternion.Euler(0,ArenaView.Yaw,0);
        cookieGuard=room.right*(cookieHalfWidth+1.45f);
        for(int row=0;row<rows;row++)
        {
            float z=row*rowGap-cookieHalfDepth;
            Box("Mesa de azúcar",new Vector3(0,.46f,z-1.15f),new Vector3(2*cookieHalfWidth,.20f,1.04f),woodMat,room);
            for(int side=-1;side<=1;side+=2)
                Box("Soporte",new Vector3(side*(cookieHalfWidth-.45f),.18f,z-1.15f),new Vector3(.18f,.36f,.86f),woodMat,room);
            for(int seat=0;seat<columns;seat++){
                int number=row*columns+seat;
                if(number>=count)break;
                int slot=rosterHumans==1 && number>0 ? number+1 : number;
                float x=(seat-(columns-1)*.5f)*spacing;
                cookiePlaces[slot]=room.TransformPoint(new Vector3(x,.05f,z));
                var tin=Cylinder("Lata de galleta",new Vector3(x,.615f,z-1.15f),.38f,.11f,goldMat,room);
                tin.SetActive(false);
                cookieTins[slot]=tin;
            }
        }
        for (int i = 0; i < rosterSlots; i++) actors.Add(Actor(false));
        actors.Add(Actor(true));
        actors.Add(Actor(true));
    }

    private void BuildDormitory()
    {
        sceneCamera.backgroundColor = new Color(.08f,.10f,.18f);
        // The tilted character sprite extends behind its feet in the isometric view.
        const float muralZ=ArenaView.DormRearLimit+2f;
        const float floorFront=-9f, floorBack=muralZ+.65f;
        Box("Dormitorio",new Vector3(0,-.3f,(floorFront+floorBack)*.5f),new Vector3(21,.6f,floorBack-floorFront),floorMat);
        PaintWall("Mural",new Vector3(0,2.7f,muralZ),new Vector2(20,4.65f));
        for (int side=-1;side<=1;side+=2)
            for (int row=0;row<4;row++)
            {
                float x=8.5f*side,z=-5+row*4;
                for (int level=0;level<2;level++)
                    Box("Colchón",new Vector3(x,.5f+level*1.6f,z),new Vector3(1.8f,.24f,3.5f),blueMat);
                for (int corner=0;corner<4;corner++)
                    Box("Poste",new Vector3(x+(corner%2-.5f)*1.8f,1.3f,z+(corner/2-.5f)*3.5f),new Vector3(.11f,2.6f,.11f),whiteMat);
            }
        BuildWardDetails(muralZ);
        for(int i=0;i<rosterSlots;i++) actors.Add(Actor(false));
    }

    private void BuildNarrativeRoom(int screen)
    {
        sceneCamera.backgroundColor = new Color(.018f, .024f, .05f);
        Box("Briefing Room Floor", new Vector3(0f, -.3f, 1f), new Vector3(19f, .6f, 21f), darkMat);
        Box("Muro de obrador",new Vector3(-2.5f,2.5f,9.6f),new Vector3(14,5,.5f),wallMat);
        PaintWall("Mural del obrador",new Vector3(-2.5f,2.5f,9.32f),new Vector2(13.6f,4.65f));
        Box("Pavimento del corredor",new Vector3(6,.01f,11.2f),new Vector3(3.2f,.1f,5.6f),floorMat);
        for(int side=-1;side<=1;side+=2)
            Box("Jamba del corredor",new Vector3(6+side*1.55f,1.9f,11.2f),new Vector3(.25f,3.8f,5.6f),wallMat);
        Box("Luz del acceso",new Vector3(6,3.7f,8.7f),new Vector3(3.35f,.2f,.3f),pinkMat);
        if (screen != Round) { actors.Add(Actor(false)); actors.Add(Actor(true)); actors.Add(Actor(true)); }
    }

    private void UpdateActors(int screen, int trial, int humanCount, float phase, float progress, float progress2, bool greenLight,
        int shotVictim, float jumpOne, float jumpTwo, bool movingOne, bool movingTwo, Vector2 playerOne, Vector2 playerTwo, Vector2[] bots,
        bool[] playerAlive, bool[] botAlive, bool[] bridgeSide, bool[] nightHostile, bool[] knownGlass, bool[,] safeBridge)
    {
        if (HasCarousel || screen==Victory || screen==Ending) return;
        if (screen == Kidnap && van != null)
        {
            float x=Mathf.SmoothStep(-10,0,phase/3.5f)+Mathf.SmoothStep(0,14,(phase-9)/3);
            van.transform.position=new Vector3(x,.04f,1.5f);
            for(int i=0;i<actors.Count;i++){
                float boarding=Mathf.InverseLerp(3.6f+i*.59f,5.65f+i*.59f,phase);
                var waiting=new Vector3(-3.6f+i*.9f,.045f,-2.8f+(i%2)*.6f);
                var feet=Vector3.Lerp(waiting,new Vector3(-.35f,.045f,1.5f),boarding);
                PlaceActor(actors[i],feet,i>=4,boarding>0,0,boarding<1);
            }
            AimCamera(new Vector3(x*.42f,1.35f,.7f),false,Mathf.Max(5.5f,8/sceneCamera.aspect));
            return;
        }
        if ((screen == Round || screen == Result || screen == GameOver) && trial == RedLight)
        {
            if (signalLamp!=null){
                signalLamp.sharedMaterial=greenLight?greenMat:redMat;
                float beat=1+.10f*Mathf.Sin(Time.time*(greenLight?5f:12f));
                signalLamp.transform.localScale=Vector3.one*(greenLight?.73f:.91f)*beat;
            }
            if (dollRenderer != null && dollFrames != null && dollFrames.Length > 0)
            {
                // Halfway through the sheet the doll has its back to the contestants.
                float targetFrame = greenLight ? dollFrames.Length / 2 : 0;
                dollFrame = Mathf.MoveTowards(dollFrame, targetFrame, Time.deltaTime * 24f);
                dollRenderer.sprite = dollFrames[Mathf.RoundToInt(dollFrame)];
            }
            if (actors.Count > 0) PlaceActor(actors[0], new Vector3(TrackLanes[0], .05f, RedLightTrackZ(progress)), false, movingOne, 0f, IsAlive(playerAlive, 0), true);
            if (actors.Count > 1) PlaceActor(actors[1], new Vector3(TrackLanes[1], .05f, RedLightTrackZ(progress2)), false, movingTwo, 0f, IsAlive(playerAlive, 1), true);
            if (humanCount < 2 && actors.Count > 1) actors[1].SetActive(false);
            for (int i = 2; i < rosterSlots && i < actors.Count; i++)
            {
                int botIndex = i - 2;
                float botProgress = bots != null && botIndex < bots.Length ? bots[botIndex].x : 0f;
                float x = RedLightBotLane(botIndex);
                float z = Mathf.Lerp(-12f - (botIndex / 8)*1.0f,31f,botProgress/760f);
                bool walking = greenLight;
                PlaceActor(actors[i], Arrival.Feet(i, new Vector3(x, .05f, z), ref walking), false, walking, 0f, IsAlive(botAlive, botIndex),true,hostile:botProgress<760 && botIndex==0 && IsAlive(botAlive,botIndex));
            }
            for (int i = rosterSlots; i < actors.Count; i++) PlaceActor(actors[i], new Vector3(-5f + (i - rosterSlots) * 5f, .05f, 29.5f), true, shotVictim >= 0, 0f);
            if (shotTrail != null)
            {
                shotTrail.enabled = shotVictim >= 0;
                if (shotVictim >= 0)
                {
                    shotTrail.SetPosition(0, new Vector3(0f, 1.4f, 29.5f));
                    if (shotVictim == 1) shotTrail.SetPosition(1, new Vector3(TrackLanes[1], .9f, RedLightTrackZ(progress2)));
                    else if (shotVictim >= 2 && bots != null && shotVictim - 2 < bots.Length)
                    {
                        int bot = shotVictim - 2;
                        shotTrail.SetPosition(1, new Vector3(RedLightBotLane(bot), .9f, actors[shotVictim].transform.position.z));
                    }
                    else shotTrail.SetPosition(1, new Vector3(TrackLanes[0], .9f, RedLightTrackZ(progress)));
                }
            }
        }
        else if ((screen == Round || screen == Result || screen == GameOver) && trial == Night)
        {
            for (int i=0;i<actors.Count;i++)
            {
                Vector2 pos=i==0?playerOne:i==1?playerTwo:bots[i-2];
                PlaceActor(actors[i],new Vector3(pos.x,.05f,pos.y),false,i==0?movingOne:i==1?movingTwo:true,0f,
                    i<2?i<humanCount && playerAlive[i]:IsAlive(botAlive,i-2),hostile:i>=2 && nightHostile[i-2] && IsAlive(botAlive,i-2));
                if(i<humanCount) actors[i].GetComponent<SpriteRenderer>().color=Color.white;
                else if(i>=2 && nightHostile[i-2] && actors[i].activeSelf){
                    var enemy=actors[i];var pose=poses[enemy];
                    float range=Mathf.Min(playerAlive[0]?Vector2.Distance(pos,playerOne):99,playerAlive[1]?Vector2.Distance(pos,playerTwo):99);
                    if(range<2.1f && pose.Skin==CastSkin.Green_Unarmed)
                        enemy.GetComponent<SpriteRenderer>().sprite=characterArt.Frame(pose.Skin,CastMotion.Push,1,(int)(Time.time*9)%6,pose.Participant,hostile:true);
                    if(enemy.transform.Find("Distintivo")==null)
                        Box("Distintivo",new Vector3(.61f,.74f,-.14f),new Vector3(.27f,.19f,.12f),redMat,enemy.transform);
                }
            }
        }
        else if ((screen == Round || screen == Result || screen == GameOver) && trial == Cookie)
        {
            for (int i = 0; i < rosterSlots; i++)
            {
                bool alive=i<2 ? i<humanCount && playerAlive[i] : IsAlive(botAlive,i-2);
                PlaceActor(actors[i],CookiePlace(i,alive),false,false,0,alive);
            }
            PlaceActor(actors[rosterSlots],-cookieGuard,true,false,0);
            PlaceActor(actors[rosterSlots+1],cookieGuard,true,false,0);
        }
        else if ((screen == Round || screen == Result || screen == GameOver) && trial == Tug)
        {
            leftSurge=Mathf.MoveTowards(leftSurge,0,Time.deltaTime*2.8f);
            rightSurge=Mathf.MoveTowards(rightSurge,0,Time.deltaTime*2.8f);
            float pullTarget = Mathf.Lerp(.88f,.12f,Mathf.Clamp01(progress/100f));
            float markerT = ropeCenter = Mathf.SmoothDamp(ropeCenter,pullTarget,ref ropeSpeed,.17f);
            float sag = .12f + Mathf.Clamp01(1f - Mathf.Abs(progress - 50f) / 50f) * .15f + Mathf.Min(.15f,Mathf.Abs(ropeSpeed)*.25f);
            float markerX = Mathf.Lerp(-tugEnd,tugEnd,markerT);
            float markerY = RopeHeight(markerT, sag, animClock);
            if (ropeMarker != null) ropeMarker.transform.localPosition = new Vector3(markerX, markerY + .24f, 1.5f);
            UpdateRope(tugRope, sag, animClock, 0f, 0f);
            UpdateRope(tugRopeFiberA, sag, animClock, .085f, 1.2f);
            UpdateRope(tugRopeFiberB, sag, animClock, -.085f, 3.4f);
            int leftRank=0,rightRank=0;
            for (int i = 0; i < actors.Count; i++)
            {
                bool left=i<2 || tugAllies[i-2];
                if(i<2?i>=humanCount || !playerAlive[i]:!IsAlive(botAlive,i-2)){actors[i].SetActive(false);continue;}
                int rank=left?leftRank++:rightRank++;
                float age=Time.time-tugPullAt[i];
                float cycle=Mathf.Clamp01(age/.48f);
                float lean=Mathf.Sin(cycle*Mathf.PI)*tugEffort[i];
                float x=(1.65f+rank*1.28f+lean*.16f)*(left?-1:1);
                PlaceActor(actors[i],new Vector3(x,2.76f,1.63f),false,false,0,hostile:!left);
                var sr=actors[i].GetComponent<SpriteRenderer>();
                int frame=cycle>=1?0:Mathf.FloorToInt(cycle*6);
                if(tugEffort[i]<.3f) frame=cycle<.5f?1:0;
                sr.sprite=characterArt.Frame(CastSkin.Green_Unarmed,CastMotion.Pull,1,frame,poses[actors[i]].Participant,poses[actors[i]].Human,!left);
                if(i<humanCount) sr.color=Color.white;
                sr.flipX=!left;
            }
        }
        else if ((screen == Round || screen == Result || screen == GameOver) && trial == Bridge)
        {
            for (int i = 0; i < actors.Count; i++)
            {
                int step = Mathf.Clamp(Mathf.RoundToInt(i==0 ? progress : i==1 ? progress2 : bots[i-2].x),0,8);
                float side = i<2 ? (bridgeSide[i]?1:-1) : bots[i-2].y>.5f?1:-1;
                float offset = i<2?0f:((i-2)%5-2)*.23f;
                Vector3 landing=new Vector3(side+offset,2.57f,-8.05f+step*2.05f);
                if(jumpEnd[i]!=landing)
                {
                    bool first=jumpEnd[i]==Vector3.zero;
                    jumpStart[i]=first?landing:actors[i].transform.position;
                    jumpEnd[i]=landing;
                    jumpBlend[i]=first?1f:0f;
                }
                jumpBlend[i]=Mathf.MoveTowards(jumpBlend[i],1f,Time.deltaTime*3.7f);
                float t=jumpBlend[i];
                var feet=Vector3.Lerp(jumpStart[i],landing,t)+Vector3.up*(3.8f*t*(1-t));
                PlaceActor(actors[i],feet,false,t<1,0f,i<2?i<humanCount && playerAlive[i]:IsAlive(botAlive,i-2),jump:t<1?t:-1);
            }
        }
        else if ((trial == Final || trial == Rope) && (IsTrialSet(screen) || screen==Ending)) return;
        else if (screen == Vote || screen == Welcome)
        {
            for(int i=0;i<actors.Count;i++) PlaceActor(actors[i],new Vector3(-6.5f+(i%11)*1.3f,.05f,-6f+(i/11)*1.55f),false,false,0,i<2?i<humanCount && playerAlive[i]:IsAlive(botAlive,i-2));
        }
        else if (screen != Round)
        {
            for (int i = 0; i < actors.Count; i++)
            {
                float x = -6.8f + (i % 7) * 2.2f;
                float z = -3f + (i / 7) * 2.8f;
                PlaceActor(actors[i], new Vector3(x, .05f, z), i == actors.Count - 1, false, 0f);
            }
        }
        if (screen == Round && trial == Bridge)
        {
            for (int i = 0; i < bridgeLeft.Count; i++)
            {
                if (!knownGlass[i]) continue;
                GameObject safe = safeBridge[i, 0] ? bridgeLeft[i] : bridgeRight[i];
                GameObject cracked = safeBridge[i, 0] ? bridgeRight[i] : bridgeLeft[i];
                SetMaterial(safe, greenMat);
                SetMaterial(cracked, redMat);
            }
        }
    }

    internal void ShowTrackRival(bool winding,float windup,float[] stagger,float now,bool alive)
    {
        if(actors.Count<3 || !alive || !poses.ContainsKey(actors[2]))return;
        var rival=actors[2];
        var image=rival.GetComponent<SpriteRenderer>();
        image.color=winding?new Color(1,.45f,.45f):new Color(.89f,.70f,.83f);
        if(winding) image.sprite=characterArt.Frame(CastSkin.Green_Unarmed,CastMotion.Push,1,Mathf.Clamp((int)((.45f-windup)*13),0,5),poses[rival].Participant,hostile:true);
        for(int i=0;i<stagger.Length;i++)
            if(stagger[i]>now && poses.TryGetValue(actors[i],out var pose) && !pose.FallenOnTrack){
                actors[i].GetComponent<SpriteRenderer>().sprite=characterArt.Frame(CastSkin.Green_Unarmed,CastMotion.Hurt,1,(int)((.64f-stagger[i]+now)*10),pose.Participant,pose.Human,i==2);
            }
    }

    internal void ShowCrowdShoves(float[] pushes,float[] hits,float now,bool[] nightAttackers)
    {
        for(int slot=0;slot<pushes.Length && slot<actors.Count;slot++){
            bool hurt=hits[slot]>=pushes[slot];
            float age=now-(hurt?hits[slot]:pushes[slot]);
            var actor=actors[slot];
            if(age>=.32f || !actor.activeSelf || !poses.TryGetValue(actor,out var pose) || pose.FallenOnTrack)continue;
            var image=actor.GetComponent<SpriteRenderer>();
            bool hostile=slot>=2 && (lastTrial==Night?nightAttackers[slot-2]:lastTrial==RedLight?slot==2:!hurt);
            image.sprite=characterArt.Frame(CastSkin.Green_Unarmed,hurt?CastMotion.Hurt:lastTrial==Night?CastMotion.Attack:CastMotion.Push,1,
                Mathf.Clamp((int)(age*19),0,5),pose.Participant,pose.Human,hostile);
        }
    }

    private void BuildDoll()
    {
        var pivot = new GameObject("Doll Turning Pivot");
        pivot.transform.SetParent(stageRoot,false);pivot.transform.localPosition=new Vector3(0,.04f,44.8f);
        doll = pivot;
        pivot.transform.localScale = Vector3.one * 1.5f;
        dollRenderer = pivot.AddComponent<SpriteRenderer>();
        if (dollFrames != null && dollFrames.Length > 0)
        {
            dollFrame = dollFrames.Length / 2;
            dollRenderer.sprite = dollFrames[(int)dollFrame];
        }
        dollRenderer.sortingOrder = 24;
    }

    private GameObject Actor(bool guard)
    {
        GameObject actor = new GameObject(guard ? "Red Guard Sprite" : "Green Player Sprite");
        actor.transform.SetParent(stageRoot, false);
        SpriteRenderer renderer = actor.AddComponent<SpriteRenderer>();
        renderer.sprite=characterArt.Frame(guard?CastSkin.Red_Unarmed:CastSkin.Green_Unarmed,CastMotion.Idle,1,0);
        renderer.sortingOrder = 10;
        actor.transform.localScale = Vector3.one * .72f;
        return actor;
    }

    private GameObject SpriteActor(CastSkin skin, Vector3 position, float height)
    {
        var actor = new GameObject(skin.ToString());
        actor.transform.SetParent(stageRoot, false);
        actor.transform.localPosition = position;
        actor.transform.localScale = Vector3.one * (height / 2.1f);
        var renderer = actor.AddComponent<SpriteRenderer>();
        renderer.sprite=characterArt.Frame(skin,CastMotion.Idle,1,0);
        spectators.Add((renderer,skin));
        renderer.sortingOrder = 12;
        return actor;
    }

    private void PlaceActor(GameObject actor, Vector3 position, bool guard, bool walking, float yaw, bool alive = true, bool showDead = false,float jump=-1,float contactFloor=float.NaN,bool hostile=false)
    {
        if (actor == null) return;
        actor.SetActive(alive || showDead);
        if (!alive && !showDead) return;
        if (!poses.TryGetValue(actor,out var pose))
        {
            int slot=actors.IndexOf(actor);
            CastSkin skin=CastSkin.Green_Unarmed;
            if(guard) skin=lastTrial==RedLight && IsTrialSet(lastScreen) ? CastSkin.Red_Rifle :
                (slot%2==0?CastSkin.Red_Pistol:CastSkin.Red_Unarmed);
            else if((lastScreen==Welcome || lastTrial==Night) && slot%4==0) skin=CastSkin.Green_Flashlight;
            bool usesRoster = IsTrialSet(lastScreen) || lastScreen == Welcome || lastScreen == Vote;
            int number = guard ? 0 : usesRoster && slot >= 2 ? slot - 1 + rosterHumans : slot + 1;
            if(!guard && usesRoster && slot==2){
                Box("Brazalete del rival",new Vector3(-.52f,.78f,-.08f),new Vector3(.27f,.19f,.12f),redMat,actor.transform);
            }
            if (number > 0) actor.name = $"Participante {number:000}";
            pose=new ArenaCharacterPose(skin,number,slot < rosterHumans && !guard ? slot+1 : 0);
            poses.Add(actor,pose);
        }
        float floor=float.IsNaN(contactFloor)?lastTrial==Final?.05f:lastTrial==Rope?.94f:lastTrial==Bridge?2.57f:position.y:contactFloor;
        pose.Draw(actor.transform,position,floor,alive,walking,yaw,characterArt,jump,hostile,
            track:showDead && lastTrial==RedLight);
    }

    private static bool IsAlive(bool[] states, int index) => states == null || index >= states.Length || states[index];

    private static float RedLightTrackZ(float progress) => Mathf.LerpUnclamped(-12f, 31f, progress / 760f);

    private float RedLightBotLane(int botIndex) => botIndex==0?RivalLane: ((botIndex % 8) - 3.5f) * 2.1f;

    private void AimCamera(Vector3 target, bool smooth = false, float framing = 1f)
    {
        var dest=target-ArenaView.Rotation*Vector3.forward*36f;
        sceneCamera.transform.SetPositionAndRotation(smooth && cameraReady ?
            Vector3.SmoothDamp(sceneCamera.transform.position,dest,ref cameraVelocity,.20f) : dest,ArenaView.Rotation);
        sceneCamera.orthographicSize=smooth && cameraReady ? Mathf.SmoothDamp(sceneCamera.orthographicSize,framing,ref sizeVelocity,.22f) : framing;
        sceneCamera.transparencySortMode=TransparencySortMode.Orthographic;
        cameraReady=true;
    }

    private LineRenderer CreateRopeLine(string objectName, float width, Color color, Material material)
    {
        var ropeObject = new GameObject(objectName);
        ropeObject.transform.SetParent(stageRoot, false);
        var line = ropeObject.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.positionCount = 33;
        line.startWidth = width;
        line.endWidth = width * .82f;
        line.numCapVertices = 5;
        line.numCornerVertices = 3;
        line.material = material;
        line.startColor = color;
        line.endColor = color;
        return line;
    }

    public void PlayTugPull(int slot,bool left,float strength)
    {
        if(lastTrial!=Tug || tugRope==null || tugPullAt==null || slot>=tugPullAt.Length) return;
        tugPullAt[slot]=Time.time;
        tugEffort[slot]=strength;
        if(left) leftSurge=Mathf.Max(leftSurge,strength); else rightSurge=Mathf.Max(rightSurge,strength);
        if(slot>=2 || strength<.55f) return;
        int rank=0;
        for(int i=0;i<tugAllies.Length;i++)
            if(tugAllies[i] && actors[i+2].activeSelf)
            {
                tugPullAt[i+2]=Time.time+.018f*Mathf.Min(rank++,12);
                tugEffort[i+2]=strength;
            }
    }

    private float RopeHeight(float t, float sag, float clock)
    {
        float bow = 4f * t * (1f - t);
        float wave=leftSurge*Mathf.Sin(clock*16-t*9)+rightSurge*Mathf.Sin(clock*16-(1-t)*9);
        return 3.44f + .085f*bow*wave - bow * sag*(1-.65f*Mathf.Max(leftSurge,rightSurge)) + Mathf.Sin(t * Mathf.PI * 3f + clock * 5f) * .025f * bow;
    }

    private void UpdateRope(LineRenderer line, float sag, float clock, float strandOffset, float strandPhase)
    {
        if (line == null) return;
        const int points = 33;
        for (int i = 0; i < points; i++)
        {
            float t = i / (float)(points - 1);
            float x = Mathf.Lerp(-tugEnd,tugEnd,t);
            float y = RopeHeight(t, sag, clock) + Mathf.Sin(t * Mathf.PI * 24f + clock * 4f + strandPhase) * strandOffset * .5f;
            float z = 1.5f + Mathf.Cos(t * Mathf.PI * 24f + clock * 4f + strandPhase) * strandOffset;
            line.SetPosition(i, new Vector3(x, y, z));
        }
    }

    private GameObject Box(string name, Vector3 position, Vector3 size, Material material, Transform parent = null)
    {
        var item = GameObject.CreatePrimitive(PrimitiveType.Cube);
        item.name = name; item.transform.SetParent(parent != null ? parent : stageRoot, false);
        item.transform.localPosition = position; item.transform.localScale = size;
        SetMaterial(item, material);
        return item;
    }

    private GameObject Cylinder(string name, Vector3 position, float radius, float height, Material material, Transform parent = null, Vector3? rotation = null)
    {
        var item = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        item.name = name; item.transform.SetParent(parent != null ? parent : stageRoot, false);
        item.transform.localPosition = position; item.transform.localScale = new Vector3(radius * 2f, height * .5f, radius * 2f);
        if (rotation.HasValue) item.transform.localRotation = Quaternion.Euler(rotation.Value);
        SetMaterial(item, material);
        return item;
    }

    private GameObject Sphere(string name, Vector3 position, float size, Material material, Transform parent = null)
    {
        var item = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        item.name = name; item.transform.SetParent(parent != null ? parent : stageRoot, false); item.transform.localPosition = position; item.transform.localScale = Vector3.one * size;
        SetMaterial(item, material); return item;
    }

    private void AddLight(string name, Vector3 position, float intensity, float range)
    {
        var go = new GameObject(name); go.transform.SetParent(stageRoot, false); go.transform.position = position;
        var light = go.AddComponent<Light>(); light.type = LightType.Point; light.color = WarmLight; light.intensity = intensity; light.range = range;
    }

    private static Material MakeMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var material = new Material(shader) { color = color };
        return material;
    }

    private static Material MakeGlassMaterial(Color color)
    {
        Material material = MakeMaterial(color);
        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = 3000;
        return material;
    }

    private static Sprite[] LoadDollFrames()
    {
        var frames = new List<Sprite>();
        for (int i = 0; i < 32; i++)
        {
            Texture2D texture = Resources.Load<Texture2D>("Characters/Doll/Doll_" + i.ToString("D2"));
            if (texture == null) break;
            texture.filterMode = FilterMode.Point;
            frames.Add(Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(.5f, .025f), 64f));
        }
        return frames.ToArray();
    }

    private static void SetMaterial(GameObject item, Material material)
    {
        var renderer = item.GetComponent<Renderer>(); if (renderer != null) renderer.sharedMaterial = material;
    }

}
