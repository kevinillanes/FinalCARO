using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class PixelSurvivalGame
{
    private const int CampaignSize=100;
    private const float TugDuration=27f;
    private const float TugSweep=2.2f;
    private const float TugTarget=315f, TugTolerance=36f;
    private readonly int[] lastPullSweep={-1,-1};
    private Texture2D tugDial;
    private GUIStyle tugKeyStyle;
    private float TugAngle(float time)=>180+360*Mathf.PingPong(time/TugSweep,1);

    private void UpdateTug(Keyboard keys,float dt)
    {
        for(int p=0;p<humanCount;p++){
            if(!playerAlive[p])continue;
            bool pull=p==0?Pressed(keys,Key.Space)||Pressed(keys,Key.A):Pressed(keys,Key.Enter)||Pressed(keys,Key.RightArrow);
            int sweep=Mathf.FloorToInt(trialTime/TugSweep);
            if(!pull || lastPullSweep[p]==sweep)continue;
            float currentError=Mathf.Abs(Mathf.DeltaAngle(TugAngle(trialTime),TugTarget));
            float visibleError=Mathf.Abs(Mathf.DeltaAngle(TugAngle(Mathf.Max(0,trialTime-dt)),TugTarget));
            if(Mathf.Min(currentError,visibleError)>TugTolerance)continue;
            lastPullSweep[p]=sweep;
            stage25D.PlayTugPull(p,true,.85f);
            tugProgress+=9f/LivingHumans;
            Chime(1.18f);
        }
        if(LivingHumans==0){CompleteTrial(false,"El último participante soltó la cuerda.");return;}
        for(int i=0;i<rivalBots;i++)
        {
            if(!botRunnerAlive[i] || (botClock[i]-=dt)>0) continue;
            stage25D.PlayTugPull(i+2,tugAllies[i],.36f);
            tugProgress+=(tugAllies[i]?1:-1)*(.22f+.32f*nerve[i]);
            botClock[i]=1.4f+(1f-craft[i])*.8f;
        }
        tugProgress=Mathf.Clamp(tugProgress-dt*.45f,0,100);
        if(tugProgress<=0 || tugProgress>=100 || trialTime>=TugDuration)
        {
            bool won=tugProgress>=60;
            if(!won) System.Array.Clear(playerAlive,0,2);
            CompleteTrial(won,won?"El último tirón fue de tu equipo.":"El equipo rival se llevó la cuerda.");
        }
    }

    private void DrawTug()=>DrawTugDial(trialTime,tugProgress,false);
    private void DrawTugDial(float elapsed,float force,bool network)
    {
        if(tugDial==null){
            const int size=144;
            var ink=new Color32[size*size];
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++){
                float dx=x-71.5f,dy=y-71.5f;
                float angle=Mathf.Atan2(dx,dy)*Mathf.Rad2Deg;
                bool target=Mathf.Abs(Mathf.DeltaAngle(angle,TugTarget))<=TugTolerance;
                float edge=Mathf.Abs(Mathf.Sqrt(dx*dx+dy*dy)-65)-(target?4.8f:1.3f);
                Color color=edge>0?new Color(.1f,.1f,.12f):target?Color.white:Color.gray;
                color.a=Mathf.Clamp01(1.6f-edge);
                ink[y*size+x]=color;
            }
            tugDial=new Texture2D(size,size,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear};
            tugDial.SetPixels32(ink);tugDial.Apply(false,true);
        }
        Vector3 pivot=new Vector3(480,369,0);
        GUI.DrawTexture(new Rect(435,324,90,90),tugDial);
        var matrix=GUI.matrix;
        GUI.matrix=matrix*Matrix4x4.TRS(pivot,Quaternion.Euler(0,0,TugAngle(elapsed)),Vector3.one)*Matrix4x4.Translate(-pivot);
        Fill(new Rect(478,325,4,29),new Color(1,.1f,.12f));
        GUI.matrix=matrix;
        var cap=new Rect(450,360,60,18);
        Fill(cap,Color.white);Fill(new Rect(451,361,58,16),new Color(.05f,.05f,.07f));
        if(tugKeyStyle==null)tugKeyStyle=new GUIStyle(smallStyle){fontSize=11,fontStyle=FontStyle.Bold,padding=new RectOffset()};
        GUI.Label(cap,network || humanCount==1?"ESPACIO":"J1 + J2",tugKeyStyle);
        TimingCaption(new Rect(105,410,750,31),network || humanCount==1?"Tira en el arco blanco · ESPACIO o A":"Tiren en el arco blanco · J1: ESPACIO o A · J2: ENTER o →");
        Fill(new Rect(370,450,220,5),new Color(.20f,.25f,.31f));
        Fill(new Rect(370,450,force*2.2f,5),new Color(.27f,.71f,.52f));
        Fill(new Rect(501,447,2,11),Color.white);
        TimingCaption(new Rect(135,461,690,29),$"Fuerza {Mathf.RoundToInt(force)} % · Llega a 100 % o acaba con 60 %");
        if(!network && isPractice && GUI.Button(new Rect(12,12,122,31),"Volver al menú")) screen=Screen.Title;
    }
}
