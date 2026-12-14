using UnityEngine;
using UnityEngine.InputSystem;

internal sealed class TugTiming
{
    internal const float InitialTarget=315f, Tolerance=23.4f;
    internal float Target {get;private set;}
    internal float Angle {get;private set;}
    private float lastTime, previousTarget, changedAt;
    private int credited, hits;
    private const float BaseSpeed=360f/2.2f*1.30f;
    internal float Speed=>BaseSpeed*(1f+System.Math.Min(.30f,.025f*hits));

    internal void Reset()
    {
        Target=InitialTarget;
        Angle=180f;
        lastTime=0;
        credited=hits=0;
        changedAt=float.NegativeInfinity;
    }

    internal void Advance(float elapsed)
    {
        Angle=(Angle+System.Math.Max(0,elapsed-lastTime)*Speed)%360f;
        lastTime=elapsed;
    }

    // Include the angle visible on the last rendered frame, with bounded LAN delay.
    private bool OnArc(float center,float delay)
    {
        float delta=(Angle-center+540f)%360f-180f;
        return delta>=-Tolerance && delta<=Tolerance+Speed*System.Math.Min(delay,.1f);
    }

    internal bool Pull(int player,float delay)
    {
        int bit=1<<player;
        if(OnArc(Target,delay)){
            previousTarget=Target;
            Target=(Target+Random.Range(140f,240f))%360f;
            changedAt=lastTime;
            credited=bit;
            hits++;
            return true;
        }
        // Teammates can share a beat, but each player scores only once on that arc.
        if(lastTime-changedAt>.12f || (credited&bit)!=0 || !OnArc(previousTarget,delay))return false;
        credited|=bit;
        return true;
    }
}

public sealed partial class PixelSurvivalGame
{
    private const float TugDuration=27f;
    private readonly TugTiming tugTiming=new TugTiming();
    private Texture2D tugDial;

    private void UpdateTug(Keyboard keys,float dt)
    {
        tugTiming.Advance(trialTime);
        for(int p=0;p<humanCount;p++){
            if(!playerAlive[p])continue;
            bool pull=p==0?Pressed(keys,Key.Space)||Pressed(keys,Key.A):Pressed(keys,Key.Enter)||Pressed(keys,Key.RightArrow);
            if(!pull || !tugTiming.Pull(p,dt))continue;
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

    private void DrawTug()=>DrawTugDial(tugTiming.Angle,tugTiming.Target,tugProgress,false);
    private void DrawTugDial(float needle,float center,float force,bool network)
    {
        if(tugDial==null){
            const int size=144;
            var ink=new Color32[size*size];
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++){
                float dx=x-71.5f,dy=y-71.5f;
                float angle=Mathf.Atan2(dx,dy)*Mathf.Rad2Deg;
                bool target=Mathf.Abs(Mathf.DeltaAngle(angle,TugTiming.InitialTarget))<=TugTiming.Tolerance;
                float edge=Mathf.Abs(Mathf.Sqrt(dx*dx+dy*dy)-65)-(target?4.8f:1.3f);
                Color color=edge>0?new Color(.1f,.1f,.12f):target?Color.white:Color.gray;
                color.a=Mathf.Clamp01(1.6f-edge);
                ink[y*size+x]=color;
            }
            tugDial=new Texture2D(size,size,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear};
            tugDial.SetPixels32(ink);tugDial.Apply(false,true);
        }
        Vector3 pivot=new Vector3(480,369,0);
        var matrix=GUI.matrix;
        GUI.matrix=matrix*Matrix4x4.TRS(pivot,Quaternion.Euler(0,0,center-TugTiming.InitialTarget),Vector3.one)*Matrix4x4.Translate(-pivot);
        GUI.DrawTexture(new Rect(435,324,90,90),tugDial);
        GUI.matrix=matrix*Matrix4x4.TRS(pivot,Quaternion.Euler(0,0,needle),Vector3.one)*Matrix4x4.Translate(-pivot);
        Fill(new Rect(478,325,4,29),new Color(1,.1f,.12f));
        GUI.matrix=matrix;
        Fill(new Rect(476,365,8,8),Color.white);
        Fill(new Rect(370,450,220,5),new Color(.20f,.25f,.31f));
        Fill(new Rect(370,450,force*2.2f,5),new Color(.27f,.71f,.52f));
        Fill(new Rect(501,447,2,11),Color.white);
        TimingCaption(new Rect(300,461,360,29),$"Fuerza {Mathf.RoundToInt(force)} %   ·   Meta 60 %");
        if(!network && isPractice && GUI.Button(new Rect(14,64,150,31),"Volver al menú")) screen=Screen.Title;
    }
}
