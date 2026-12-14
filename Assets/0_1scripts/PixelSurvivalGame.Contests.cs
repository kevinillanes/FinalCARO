using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class PixelSurvivalGame
{
    private enum Temperament { Agresivo, Temeroso, Prudente, Competitivo }
    private Temperament[] temperament;
    private float[] nerve, craft, botClock;
    private int[] botStep, cracks;
    private readonly int[] wounds = new int[2];
    private static readonly string[] ShapeNames = { "Estrella", "Círculo", "Triángulo", "Paraguas" };
    private int cookieShape, chosenDoor;
    private int[] botCookieShape, botCookieDoor;
    private float doorReveal, sugarLift;
    private const int CookieSteps = 240; // Divisible by every polygon's side count and by the five baked sections.
    private const float CookieTolerance = 9f, CookieSeconds = 42f;
    private const float CrackGrowth = .36f, FinalCrackHold = .85f;
    private static readonly Rect CookieRect = new Rect(330, 144, 300, 300);
    private readonly Vector2[] cookiePath = new Vector2[CookieSteps + 1];
    private int cookiePlayer, cookieIndex, cookiePointerIndex;
    private Vector2 lastCookiePointer;
    private bool cookieTracing, cookieStarted, cookieSlipped;
    private float cookieTimeLeft;
    private readonly Vector2[][] cookieFractures = new Vector2[3][];
    private readonly float[] fractureStart = new float[3];
    private float cookieVisualTime;
    private readonly Texture2D[,] cookieFaces=new Texture2D[4,6];
    private readonly float[] shield = new float[2], cooldown = new float[2];
    private readonly bool[] knownGlass = new bool[8];
    private int[] nightPursuit;
    private bool[] nightHostile = new bool[0];
    private bool[] tugAllies = System.Array.Empty<bool>();
    private Vector2[] knockback;
    private int ballots, yes, no, ally;
    private bool share, doubleCross;
    private const float NightDuration = 22f;
    private const int NightHealth = 3;

    private const int SoloSize=50, DuoSize=80;
    private bool[] specialists;

    // Pick attackers before ranking the remaining survivors for defensive skill.
    internal static int AssignNightAttackers(bool[] hostile,System.Predicate<int> eligible,
        System.Func<int,float> aggression,int friend,int traitor)
    {
        System.Array.Clear(hostile,0,hostile.Length);
        int bots=0;
        for(int i=0;i<hostile.Length;i++) if(eligible(i)) bots++;
        int quota=System.Math.Min(8,(bots+3)/4);
        int leader=-1;
        for(int n=0;n<quota;n++){
            int best=-1;
            for(int i=0;i<hostile.Length;i++){
                if(!eligible(i) || hostile[i] || i==friend) continue;
                if(i==traitor){best=i;break;}
                if(best<0 || aggression(i)>aggression(best))best=i;
            }
            if(best<0)break;
            hostile[best]=true;
            if(n==0)leader=best;
        }
        return leader;
    }

    // Rank only survivors at round start. Never replace an eliminated contestant.
    internal static bool[] SelectSpecialists(int count,int round,int humans,System.Predicate<int> eligible,System.Func<int,float> skill,bool practice=false)
    {
        var selected=new bool[count];
        var aptitude=new float[count];
        int bots=0;
        for(int i=0;i<count;i++)if(eligible(i)){
            bots++;
            // Each contestant has a different strength in each event.
            aptitude[i]=.65f*skill(i)+.35f*((i*37+round*53+i*round*13)%101)/100f;
        }
        int quota=round switch {
            1 => (bots*3+4)/5,
            2 => (bots*2+2)/3,
            // Preserve enough defenders for two tug teams before thinning the field.
            4 => System.Math.Max(13-humans,(bots*4+4)/5),
            7 when practice => System.Math.Max(System.Math.Max(2,humans),(bots+1)/2),
            6 or 7 => LateRoundRivals(round,bots,humans),
            _ => 0
        };
        if(round==5){
            quota=System.Math.Max(1,(bots+humans+1)/2-humans);
        }
        for(int n=0;n<quota;n++){
            int best=-1;
            for(int i=0;i<count;i++)
                if(!selected[i] && eligible(i) && (best<0 || aptitude[i]>aptitude[best]))best=i;
            if(best<0)break;
            selected[best]=true;
        }
        return selected;
    }

    internal static int LateRoundRivals(int round,int bots,int humans)
    {
        // Goals count everyone, including humans. Never fill a vacancy with a dead NPC.
        int total=bots+humans;
        int target=round==6 ? Mathf.Clamp((total*2+2)/3,5,7)
                            : Mathf.Clamp((total+1)/2,2,4);
        int reserve=round==6 ? 2 : 1;
        return Mathf.Min(bots,Mathf.Max(reserve,target-humans));
    }

    // Spread mistakes across the actual panels or jumps, never during the result screen.
    internal static int[] MistakeSchedule(bool[] skilled,int stages,System.Predicate<int> active)
    {
        int[] mistakes=new int[skilled.Length];
        System.Array.Fill(mistakes,-1);
        int count=0;
        for(int i=0;i<skilled.Length;i++)if(!skilled[i] && active(i))count++;
        int offset=Random.Range(0,stages),rank=0;
        for(int i=0;i<skilled.Length;i++)
            if(!skilled[i] && active(i))mistakes[i]=(offset+rank++*stages/count)%stages;
        return mistakes;
    }

    private int[] mistakeAt;

    private void CreateRoster()
    {
        rivalBots = (humanCount==1 ? SoloSize : DuoSize)-humanCount;
        botRunnerAlive = new bool[rivalBots];
        nerve = new float[rivalBots];
        craft = new float[rivalBots];
        temperament=new Temperament[rivalBots];
        for (int i = 0; i < rivalBots; i++)
        {
            botRunnerAlive[i] = true;
            var trait=temperament[i]=i==0?Temperament.Agresivo:(Temperament)Random.Range(0,4);
            nerve[i]=trait==Temperament.Temeroso?Random.Range(.05f,.42f):
                trait==Temperament.Prudente?Random.Range(.24f,.58f):Random.Range(.56f,1f);
            craft[i]=trait==Temperament.Prudente || trait==Temperament.Competitivo?Random.Range(.53f,1f):Random.Range(.12f,.82f);
        }
        ballots = yes = no = 0;
        ally = -1;
        share = doubleCross = false;
    }

    private int nightLeader;
    private void PrepareContest()
    {
        nightHostile = new bool[rivalBots];
        nightLeader=(Trial)trialIndex==Trial.Night
            ? AssignNightAttackers(nightHostile,i=>botRunnerAlive[i],i=>nerve[i],
                share && !doubleCross ? ally : -1,share && doubleCross ? ally : -1)
            : -1;
        specialists=SelectSpecialists(rivalBots,trialIndex+1,LivingHumans,
            i=>botRunnerAlive[i] && !nightHostile[i] && (trialIndex!=0 || i!=0),i=>craft[i],isPractice);
        if (!isPractice && ((Trial)trialIndex==Trial.Bridge || (Trial)trialIndex==Trial.Rope))
            mistakeAt=MistakeSchedule(specialists,(Trial)trialIndex==Trial.Bridge?8:RopeTurns,i=>botRunnerAlive[i]);
        if ((Trial)trialIndex == Trial.Tug)
        {
            tugAllies=specialists;
        }
        if ((Trial)trialIndex == Trial.Cookie) PrepareCookie();
        botClock = new float[rivalBots];
        botStep = new int[rivalBots];
        knockback = new Vector2[rivalBots];
        nightPursuit=new int[rivalBots];System.Array.Fill(nightPursuit,-1);
        cracks = new int[rivalBots + 2];
        System.Array.Clear(knownGlass, 0, knownGlass.Length);
        for (int p = 0; p < 2; p++)
        {
            wounds[p] = 0;
            cooldown[p] = shield[p] = 0f;
            if ((Trial)trialIndex == Trial.Night) finalPosition[p] = new Vector2(-1.5f + 3f*p, -3f);
        }
        for (int i = 0; i < rivalBots; i++)
        {
            if((Trial)trialIndex!=Trial.Night)
                nightHostile[i] = !specialists[i] && (i==ally && share ? doubleCross : nerve[i]>.58f);
            botClock[i] = Random.Range(.3f, 1.6f);
            if ((Trial)trialIndex == Trial.Night)
                botPosition[i] = new Vector2(-6.5f + (i % 11)*1.3f, -6f + (i / 11)*1.55f);
        }
    }

    private void ResolveRoster()
    {
        if ((Trial)trialIndex == Trial.Tug)
            for (int i = 0; i < rivalBots; i++)
                if (!tugAllies[i]) botRunnerAlive[i] = false;
        if ((Trial)trialIndex == Trial.Cookie)
        {
            // Allow the rest of the room its full turn even if the humans finished early.
            for (int i = 0; i < rivalBots; i++)
                while (botRunnerAlive[i] && botStep[i] < 5) CutBotCookie(i);
            for (int i = 0; i < rivalBots; i++)
                if (botRunnerAlive[i]) { ally = i; break; }
        }
    }

    private void DrawVote()
    {
        Fill(new Rect(120, 80, 720, 385), new Color(.04f,.06f,.10f,.95f));
        Label(new Rect(145, 100, 670, 60), screen == Screen.Exit ? "LA PUERTA ABIERTA" : "LA ASAMBLEA", titleStyle);
        if (screen == Screen.Exit)
        {
            Label(new Rect(175, 180, 610, 100), $"Seguir: {yes}   ·   Salir: {no}\nLos cerrojos ceden. Esta vez el grupo vuelve a casa.", bodyStyle);
            if (GUI.Button(new Rect(355,345,250,55),"VOLVER AL MENÚ",buttonStyle)) screen = Screen.Title;
            return;
        }
        Label(new Rect(170,168,620,95),"Guardia: «También cuentan los votos de quienes quieren marcharse».\nSe necesita mayoría para continuar. Un empate abre las puertas.",bodyStyle);
        if (ballots < LivingHumans)
        {
            Label(new Rect(180,275,600,40), $"Turno de J{(playerAlive[0]?ballots+1:2)}   ·   {RemainingRivals()+LivingHumans} votantes",smallStyle);
            if (GUI.Button(new Rect(230,345,220,55),"SEGUIR",buttonStyle)) CastVote(true);
            else if (GUI.Button(new Rect(510,345,220,55),"SALIR",buttonStyle)) CastVote(false);
        }
        else
        {
            Label(new Rect(180,265,600,60), $"Seguir: {yes}   ·   Salir: {no}",bodyStyle);
            if (GUI.Button(new Rect(345,345,270,55),"ABRIR EL ACTA",buttonStyle))
                OpenVoteResult();
        }
    }

    private void OpenVoteResult()
    {
        if (yes > no) Advance();
        else screen = Screen.Exit;
    }

    private void CastVote(bool stay)
    {
        Chime(stay?1.3f:.9f);
        if (stay) yes++; else no++;
        if (++ballots != LivingHumans) return;
        for (int i = 0; i < rivalBots; i++)
        {
            if (!botRunnerAlive[i]) continue;
            if (nerve[i] + .28f*craft[i] - .09f*botStrikes[i] > .53f) yes++; else no++;
        }
    }

    private void DrawInterlude()
    {
        string line;
        switch ((Trial)trialIndex)
        {
            case Trial.Cookie: line = "El recuento termina. Bajo cada tapa de metal espera una figura de azúcar."; break;
            case Trial.Carousel: line = phaseTime < 3f ? "Al otro lado del comedor se encienden las bombillas de un carrusel. Los guardias abren las puertas de colores." : "Nerea: «Mira cada puerta. Si marca tres de cuatro, solo cabe una persona más»."; break;
            case Trial.Night: line = phaseTime < 3f ? "Las bandejas vuelven vacías. Alguien ha escondido las raciones bajo una litera." : "Por los altavoces: «Esta noche los guardias harán el recuento desde fuera»."; break;
            case Trial.Tug: line = "Al amanecer, una cuerda reúne a los supervivientes. Tira cuando la aguja roja toque el arco blanco."; break;
            case Trial.Rope: line = "La cuerda dará dieciocho vueltas. Puede acelerar o frenar en cada giro. Salta cuando se acerque a tus pies."; break;
            case Trial.Final: line = towers?"Los VIP observan las tres torres. Salta hacia la azotea móvil, recoge un objeto y protege el borde. Solo queda un ganador.":"Han servido la última cena. Recoge un objeto del salón y sobrevive hasta que quede un participante."; break;
            default: line = "Las puertas se abren sobre ocho pares de cristales. Desde la fila de atrás alguien susurra: «Recuerda dónde pisó el primero. Si compartes panel, pueden empujarte»."; break;
        }
        Fill(new Rect(40,365,880,140),new Color(.02f,.03f,.06f,.92f));
        Label(new Rect(70,374,820,85),line,bodyStyle);
        Label(new Rect(80,464,800,30),"ESPACIO para continuar",smallStyle);
    }

    private void CutBotCookie(int i)
    {
        if (specialists[i] && cracks[i+2]>=2 || Random.value < .62f + craft[i]*.34f - (botCookieShape[i]==3?.14f:botCookieShape[i]==0?.07f:0)) botStep[i]++;
        else if (++cracks[i+2] >= 3) botRunnerAlive[i] = false;
    }

    private void PrepareCookie()
    {
        botCookieShape = new int[rivalBots]; botCookieDoor=new int[rivalBots];
        for(int i=0;i<rivalBots;i++){
            botCookieDoor[i]=nerve[i]>.7f?3:craft[i]>.72f?1:Random.Range(0,4);
            botCookieShape[i]=Random.Range(0,4);
        }
        BeginCookieTurn(playerAlive[0]?0:1);
    }

    private void ChooseCookieDoor(int door)
    {
        if(chosenDoor>=0 || door<0 || door>3) return;
        chosenDoor=door;
        doorReveal=.75f;
        cookieShape=Random.Range(0,4);
        for(int i=0;i<=CookieSteps;i++)
            cookiePath[i]=CookieRect.center+CookiePoint(i/(float)CookieSteps)*(CookieRect.width/180f);
        Chime(1.32f);
    }

    private void FinishCookie(bool success)
    {
        if(lanMenu && lan!=null){cookieResult=(byte)(success?5:6);return;}
        playerAlive[cookiePlayer]=success;
        if(cookiePlayer==0 && playerAlive[1]) BeginCookieTurn(1);
        else CompleteTrial(LivingHumans>0,LivingHumans>0?"Las latas de los supervivientes vuelven enteras.":"La última figura se rompió.");
    }

    private void BeginCookieTurn(int player)
    {
        cookiePlayer = player;
        chosenDoor=-1; doorReveal=0; sugarLift=0;
        cookieIndex = 0;
        cookieTracing = cookieStarted = cookieSlipped = false;
        cookieTimeLeft = CookieSeconds;
        cookieVisualTime = 0f;
        System.Array.Clear(cookieFractures, 0, cookieFractures.Length);
    }

    private void UpdateCookie(float dt)
    {
        for (int i = 0; i < rivalBots; i++)
        {
            if (!botRunnerAlive[i] || botStep[i] >= 5 || (botClock[i] -= dt) > 0f) continue;
            CutBotCookie(i);
            botClock[i] = 1.8f - .6f*craft[i] + .04f*botCookieDoor[i];
        }
        Mouse mouse = Mouse.current;
        Vector2 pointer = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
        pointer.y = UnityEngine.Screen.height - pointer.y;
        Vector2 origin = UiOrigin(out float scale);
        StepCookieTurn((pointer - origin) / scale, mouse?.leftButton.wasPressedThisFrame == true,
            mouse?.leftButton.isPressed == true, dt);
    }

    private void StepCookieTurn(Vector2 pointer, bool pressed, bool held, float dt)
    {
        if(chosenDoor<0) return;
        if(doorReveal>0){doorReveal-=dt;return;}
        if(sugarLift>0){
            sugarLift=Mathf.Max(0,sugarLift-dt);
            if(sugarLift==0)FinishCookie(true);
            return;
        }
        cookieVisualTime += dt;
        if (cracks[cookiePlayer] == cookieFractures.Length)
        {
            if (cookieVisualTime - fractureStart[2] >= FinalCrackHold)
                FinishCookie(false);
            return;
        }
        if (cookieStarted)
        {
            cookieTimeLeft -= dt;
            if (cookieTimeLeft <= 0f)
            {
                FinishCookie(false);
                return;
            }
        }
        if (!held)
        {
            cookieTracing = false;
            return;
        }
        if (!cookieTracing)
        {
            if (!pressed || Vector2.Distance(pointer, cookiePath[cookieIndex]) > CookieTolerance) return;
            cookieTracing = cookieStarted = true;
            cookieSlipped = false;
            lastCookiePointer = pointer;
            cookiePointerIndex = cookieIndex;
            return;
        }

        // Validate the swept segment too: a fast drag across the centre cannot skip an edge.
        int samples = Mathf.CeilToInt(Vector2.Distance(lastCookiePointer, pointer) / 3f);
        for (int i = 1; i <= samples; i++)
        {
            Vector2 point = Vector2.Lerp(lastCookiePointer, pointer, i / (float)samples);
            int nearest = cookiePointerIndex;
            float distance = (point - cookiePath[nearest]).sqrMagnitude;
            int last = Mathf.Min(cookiePointerIndex + 6, CookieSteps);
            for (int j = Mathf.Max(0, cookiePointerIndex - 6); j <= last; j++)
            {
                float candidate = (point - cookiePath[j]).sqrMagnitude;
                if (candidate >= distance) continue;
                nearest = j;
                distance = candidate;
            }
            if (distance > CookieTolerance * CookieTolerance)
            {
                cookieTracing = false;
                cookieSlipped = true;
                AddCookieFracture(cookiePath[nearest], point);
                Chime(.58f);
                return;
            }
            cookiePointerIndex = nearest;
            cookieIndex = Mathf.Max(cookieIndex, nearest);
            if (cookieIndex == CookieSteps)
            {
                Chime(1.65f);
                cookieTracing=false;sugarLift=.65f;
                return;
            }
        }
        lastCookiePointer = pointer;
    }

    private void AddCookieFracture(Vector2 origin, Vector2 slip)
    {
        int index = cracks[cookiePlayer]++;
        bool final = index == cookieFractures.Length - 1;
        Vector2 radial = (origin - CookieRect.center).normalized;
        float side = Vector2.Dot(slip-origin,Vector2.Perpendicular(radial)) >= 0f ? 1f : -1f;
        if (index == 1) side = -side;
        Vector2 direction = (final ? -radial : radial) + Vector2.Perpendicular(radial) * (.30f * side);
        Vector2 rim = CookieRect.center + direction.normalized * (CookieRect.width * .47f);
        Vector2 across = Vector2.Perpendicular((rim-origin).normalized) * side;
        int segments = final ? 9 : 5;
        var path = new Vector2[segments+1];
        path[0] = origin;
        for (int i=1; i<segments; i++)
        {
            float t = i/(float)segments;
            float kink = (i%2==0 ? -1f : 1f)*Mathf.Sin(t*Mathf.PI)*(final ? 9f : 4f);
            path[i] = Vector2.Lerp(origin,rim,t) + across*kink;
        }
        path[segments] = rim;
        cookieFractures[index] = path;
        fractureStart[index] = cookieVisualTime;
    }

    private void DrawCookieFractures()
    {
        if (Event.current.type != EventType.Repaint) return;
        for (int i=0; i<cracks[cookiePlayer]; i++)
        {
            var path = cookieFractures[i];
            float progress = Mathf.Clamp01((cookieVisualTime-fractureStart[i])/CrackGrowth);
            float reach = (path.Length-1)*Mathf.Sqrt(progress);
            for (int j=0; j<Mathf.CeilToInt(reach); j++)
            {
                Vector2 end = Vector2.Lerp(path[j],path[j+1],reach-j);
                DrawSugarSplit(path[j],end,i==2 ? 4f : 2.8f);
            }
            if(progress<1){
                for(int chip=0;chip<5;chip++){
                    Vector2 fling=new Vector2((chip-2)*6,-15-(chip%2)*7)*progress+Vector2.up*12*progress*progress;
                    CookieMark(path[0]+fling,3.7f*(1-progress)+1,new Color(1,.68f,.25f,1-progress));
                }
            }
            // A finer branch opens behind the growing tip.
            if (reach>2f)
            {
                Vector2 direction = path[2]-path[1];
                Vector2 fork = path[2]+direction*.55f+Vector2.Perpendicular(direction)*.66f;
                DrawSugarSplit(path[2],Vector2.Lerp(path[2],fork,reach-2f),1.7f);
            }
        }
    }

    private void DrawSugarSplit(Vector2 start, Vector2 end, float width)
    {
        Vector2 delta = end - start;
        Matrix4x4 saved = GUI.matrix;
        GUI.matrix = saved * Matrix4x4.TRS(start,Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg),Vector3.one);
        Fill(new Rect(-.5f,-width*.5f,delta.magnitude+1f,width+1.2f),new Color(.99f,.75f,.38f));
        Fill(new Rect(-.5f,-width*.5f,delta.magnitude+1f,width),new Color(.23f,.105f,.055f));
        GUI.matrix = saved;
    }

    private void DrawCookie()
    {
        if(chosenDoor<0 || doorReveal>0)
        {
            Fill(new Rect(72,382,816,112),new Color(.04f,.07f,.11f,.96f));
            Label(new Rect(80,382,800,34),$"J{(lanMenu?lan.Local:cookiePlayer)+1} · Elige una puerta. La figura se sortea al entrar.",smallStyle);
            for(int d=0;d<4;d++){
                var rect=new Rect(90+d*196,428,176,48);
                if(GUI.Button(rect,(d+1).ToString(),buttonStyle)) ChooseCookieDoor(d);
            }
            return;
        }
        bool broken = cracks[cookiePlayer] == cookieFractures.Length;
        if(sugarLift>0 || broken || cookieSlipped)
            TimingCaption(new Rect(210,102,540,34),sugarLift>0?"¡Figura intacta!":broken?"Figura rota":"¡Una grieta!");

        const int sectionSize = CookieSteps / 5;
        GUI.DrawTexture(CookieRect, CookieFace(cookieIndex / sectionSize));
        for (int i = cookieIndex / sectionSize * sectionSize; i < cookieIndex; i++)
            CookieMark(cookiePath[i], 4f, new Color(.37f, .95f, .59f));
        DrawCookieFractures();
        if(sugarLift>0){
            float t=1-sugarLift/.65f;
            for(int j=0;j<18;j++){
                Vector2 p=cookiePath[j*CookieSteps/18];
                CookieMark(p+(p-CookieRect.center).normalized*(5+22*t)+Vector2.up*(8*t*t),4*(1-t)+1,new Color(1,.89f,.52f,1-t));
            }
        }
        if (!broken && sugarLift<=0)
        {
            for (int i = 4; i <= 12 && cookieIndex + i <= CookieSteps; i += 4)
                CookieMark(cookiePath[cookieIndex + i], 5f, new Color(.18f, .17f, .12f));
            CookieMark(cookiePath[cookieIndex], 13f, new Color(.16f, .10f, .06f));
            CookieMark(cookiePath[cookieIndex], 8f, Color.white);
        }

        string turn = lanMenu ? $"J{lan.Local+1}   ·   " : humanCount == 2 ? $"Turno de J{cookiePlayer + 1} de 2   ·   " : "";
        Fill(new Rect(85, 450, 790, 42), new Color(.035f, .055f, .085f, .96f));
        Label(new Rect(90, 451, 780, 40),
            $"{turn}{ShapeNames[cookieShape]}   ·   {100 * cookieIndex / CookieSteps} %   ·   Grietas {cracks[cookiePlayer]}/3", smallStyle);
    }

    private void CookieMark(Vector2 point, float size, Color color)
    {
        Fill(new Rect(point.x - size * .5f, point.y - size * .5f, size, size), color);
    }

    private static readonly Vector2[] UmbrellaEdge={new Vector2(68,4),new Vector2(48,-5),new Vector2(29,4),new Vector2(8,-4),new Vector2(8,45),new Vector2(1,59),new Vector2(-14,61),new Vector2(-24,50),new Vector2(-19,41),new Vector2(-11,48),new Vector2(-4,44),new Vector2(-4,-4),new Vector2(-29,4),new Vector2(-48,-5),new Vector2(-68,4)};
    private Vector2 CookiePoint(float t) => ShapePoint(cookieShape,t);
    internal static Vector2 ShapePoint(int cookieShape,float t)
    {
        if(cookieShape==3)
        {
            float u=Mathf.Repeat(t,1f);
            if(u<.48f){float angle=Mathf.PI*(1+u/.48f);return new Vector2(68*Mathf.Cos(angle),4+68*Mathf.Sin(angle));}
            Vector2[] v=UmbrellaEdge;
            float segment=(u-.48f)/.52f*(v.Length-1);
            int k=Mathf.Min((int)segment,v.Length-2);
            return Vector2.Lerp(v[k],v[k+1],segment-k);
        }
        if(cookieShape==1) return CookieVertex(t,66);
        int sides=cookieShape==0?10:cookieShape==2?3:4;
        float step=Mathf.Repeat(t,1)*sides;
        int a=Mathf.FloorToInt(step), b=(a+1)%sides;
        float shift=cookieShape==3?.125f:0f;
        Vector2 first=CookieVertex(a/(float)sides+shift,cookieShape==0 && a%2==1?32:72);
        Vector2 next=CookieVertex(b/(float)sides+shift,cookieShape==0 && b%2==1?32:72);
        return Vector2.Lerp(first,next,step-a);
    }

    private static Vector2 CookieVertex(float turn,float radius)
    {
        float angle=(turn-.25f)*Mathf.PI*2;
        return new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
    }

    private Texture2D CookieFace(int completed,int shape=-1)
    {
        if(shape<0)shape=cookieShape;
        if(cookieFaces[shape,completed]!=null) return cookieFaces[shape,completed];
        const int size=180;
        var pixels=new Color32[size*size];
        var middle=new Vector2(90,90);
        for(int y=0;y<size;y++)
        for(int x=0;x<size;x++)
        {
            Vector2 p=new Vector2(x+.5f,y+.5f);
            float radius=(p-new Vector2(90,90)).magnitude;
            if(radius>89.8f) continue;
            float grain=((x*31+y*17+x*y*3)%19)/160f;
            Color color=Color.Lerp(new Color(.98f,.71f,.31f),new Color(.72f,.38f,.12f),(.34f*x+.66f*y)/size+grain);
            if(radius>86) color*=.72f;
            else if(radius>83.8f) color=Color.Lerp(color,Color.white,.22f);
            color.a=Mathf.Clamp01(90-radius);
            pixels[(size-1-y)*size+x]=color;
        }
        // Draw the same contour the moving tip follows. Render the groove before its highlight.
        for(int pass=0;pass<2;pass++)
        for(int n=0;n<720;n++)
        {
            var point=middle+ShapePoint(shape,n/720f);
            int cx=Mathf.RoundToInt(point.x),cy=Mathf.RoundToInt(point.y);
            int radius=pass==0?3:1;
            Color32 ink=pass==0?new Color(.47f,.24f,.08f):n<completed*144?new Color(.37f,.95f,.59f):new Color(1f,.81f,.42f);
            for(int dy=-radius;dy<=radius;dy++)
            for(int dx=-radius;dx<=radius;dx++)
                if(dx*dx+dy*dy<=radius*radius) pixels[(size-1-cy-dy)*size+cx+dx]=ink;
        }
        var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){name="Dalgona "+completed,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        texture.SetPixels32(pixels);
        texture.Apply(false,true);
        cookieFaces[shape,completed]=texture;
        return texture;
    }

    private void UpdateNight(Keyboard k,float dt)
    {
        for (int p = 0; p < humanCount; p++)
        {
            if(!playerAlive[p]) continue;
            Vector2 d = p == 0 ? new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0))
                : new Vector2((k.rightArrowKey.isPressed?1:0)-(k.leftArrowKey.isPressed?1:0),(k.upArrowKey.isPressed?1:0)-(k.downArrowKey.isPressed?1:0));
            playerMoving[p] = d.sqrMagnitude > 0f;
            Vector2 pos = finalPosition[p] + ArenaView.GroundInput(d)*dt*4.6f;
            finalPosition[p] = ArenaView.MoveBetweenBunks(finalPosition[p],pos);
            if(Pressed(k,controls[p].Attack) && trialTime>=playerStrikeReady[p]){
                int target=-1;float reach=1.65f;
                for(int b=0;b<rivalBots;b++){
                    float distance=Vector2.Distance(pos,botPosition[b]);
                    if(nightHostile[b] && botRunnerAlive[b] && distance<reach){reach=distance;target=b;}
                }
                playerStrikeReady[p]=trialTime+.65f;lastShove[p]=trialTime;
                if(target>=0){
                    knockback[target]=(botPosition[target]-pos).normalized*8;
                    lastShoved[target+2]=trialTime;botClock[target]=trialTime+.75f;
                    if(++botStep[target]>=2)botRunnerAlive[target]=false;
                }
            }
            shield[p] -= dt; cooldown[p] -= dt;
            if (Pressed(k,p==0?Key.Space:Key.Enter) && cooldown[p]<=0f) { shield[p]=.85f; cooldown[p]=2.4f; }
        }
        for (int i=0;i<rivalBots;i++)
        {
            if (!botRunnerAlive[i]) continue;
            int p = !playerAlive[0] ? 1 : playerAlive[1] && (botPosition[i]-finalPosition[1]).sqrMagnitude < (botPosition[i]-finalPosition[0]).sqrMagnitude ? 1:0;
            bool hostile = nightHostile[i];
            int civilian=-1;
            Vector2 target = new Vector2(Mathf.Sin(i+trialTime*.35f)*6f,2f+Mathf.Cos(i*2+trialTime*.4f)*3f);
            if(hostile){
                float distance=Vector2.Distance(botPosition[i],finalPosition[p]);
                if(i==nightLeader && distance<=3.1f)nightLeader=-1;
                if(i==nightLeader || distance<=3.1f)nightPursuit[i]=p;
                int chasing=nightPursuit[i];
                if(chasing>=0 && playerAlive[chasing] && (i==nightLeader || Vector2.Distance(botPosition[i],finalPosition[chasing])<=5.3f)){
                    p=chasing;target=finalPosition[p];
                }else{
                    nightPursuit[i]=-1;
                    float nearest=float.PositiveInfinity;
                    for(int j=0;j<rivalBots;j++){
                        if(!botRunnerAlive[j] || nightHostile[j] || (specialists[j] && botStep[j]>=2))continue;
                        float d=(botPosition[j]-botPosition[i]).sqrMagnitude;
                        if(d<nearest){nearest=d;civilian=j;}
                    }
                    if(civilian>=0)target=botPosition[civilian];
                }
            }
            if (i==ally && share && !doubleCross) target=finalPosition[p]+Vector2.right;
            Vector2 before=botPosition[i];
            botPosition[i] = ArenaView.MoveBetweenBunks(before,before+knockback[i]*dt);
            knockback[i] *= Mathf.Exp(-3.6f*dt);
            Vector2 waypoint=ArenaView.BunkWaypoint(botPosition[i],target);
            botPosition[i]=ArenaView.MoveBetweenBunks(botPosition[i],Vector2.MoveTowards(botPosition[i],waypoint,dt*(1.1f+nerve[i]*1.35f)));
            if (!hostile || Vector2.Distance(botPosition[i],target)>.85f) continue;
            if(civilian>=0){
                if(trialTime>=botClock[i]){
                    botClock[i]=trialTime+1.8f;
                    lastShove[i+2]=lastShoved[civilian+2]=trialTime;
                    knockback[civilian]=(target-botPosition[i]).normalized*5f;
                    if(++botStep[civilian]>=3)botRunnerAlive[civilian]=false;
                }
                continue;
            }
            if(nightPursuit[i]<0)continue;
            bool defended = shield[p]>0 || (share && !doubleCross && ally>=0 && botRunnerAlive[ally] && Vector2.Distance(botPosition[ally],target)<1.8f);
            Vector2 away = botPosition[i]-target;
            if (away.sqrMagnitude < .01f) away = Vector2.up;
            knockback[i] = away.normalized * (defended ? 14f : 7f);
            if (botClock[i] > trialTime) continue;
            botClock[i] = trialTime + 1.8f;
            lastShove[i+2]=trialTime;
            if(!defended)lastShoved[p]=trialTime;
            if (defended) { if (++botStep[i]>=2) botRunnerAlive[i]=false; }
            else { wounds[p]++; shield[p]=1.4f; cueSpeaker.pitch=.9f; cueSpeaker.PlayOneShot(impactTone); }
            if (wounds[p]>=NightHealth) { playerAlive[p]=false; if(LivingHumans==0){CompleteTrial(false,"Nadie sobrevivió al recuento.");return;} }
        }
        if (trialTime>=NightDuration) CompleteTrial(true,"Se encendieron las luces. El equipo sigue en pie.");
    }

    private void DrawHealth(float center, float top, int player, int life, string status,int maximum=NightHealth)
    {
        life=Mathf.Clamp(life,0,maximum);
        if(life==0)status="Eliminado";
        var tint=life>=3 ? new Color(.19f,.84f,.56f) :
                 life==2 ? new Color(1f,.72f,.19f) : new Color(1f,.23f,.28f);
        Fill(new Rect(center-174,top,348,60),new Color(.025f,.04f,.075f,.94f));
        Label(new Rect(center-170,top+3,340,26),$"J{player+1}   ·   VIDA {life}/{maximum}   ·   {status}",smallStyle);
        float stride=324f/maximum;
        for(int i=0;i<maximum;i++){
            var segment=new Rect(center-159+i*stride,top+33,stride-6,15);
            Fill(segment,i<life?tint:new Color(.22f,.25f,.31f));
            if(i<life)Fill(new Rect(segment.x,segment.y,segment.width,3),Color.Lerp(tint,Color.white,.35f));
        }
    }

    private void DrawNight()
    {
        if (share && trialTime < 6f) Label(new Rect(120,375,720,45),doubleCross ? "Tu aliado señala tu litera: «¡La ración está ahí!»" : "Tu aliado: «Quédate cerca. Yo cubro tu espalda».",bodyStyle);
        for(int p=0;p<humanCount;p++){
            int life=playerAlive[p]?NightHealth-wounds[p]:0;
            string status=shield[p]>0?"Cubierto":cooldown[p]>0?"Recuperando":"Bloqueo listo";
            DrawHealth(humanCount==1?480:290+p*380,430,p,life,status);
        }
    }
}
