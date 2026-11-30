using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class PixelSurvivalGame
{
    private const int CampaignBots=50;
    private const float TugDuration=27f;
    private readonly bool[] tugAttempted=new bool[2];
    private readonly string[] tugFeedback=new string[2];
    private readonly int[] tugMisses=new int[2];
    private float tugBeat;


    private void PrepareTugTiming()
    {
        System.Array.Clear(tugMisses,0,2);
        tugBeat=0;

        for(int p=0;p<humanCount;p++)
        {
            if (!playerAlive[p]) continue;
            ResetDial(p);
            tugAttempted[p]=false;
            tugFeedback[p]="Prepara el tirón";
        }
    }

    private float TugWidth()=>Mathf.Lerp(.16f,.13f,Mathf.Clamp01(trialTime/TugDuration));

    private void UpdateTug(Keyboard keys,float dt)
    {
        float previous=tugBeat;
        tugBeat+=dt/Mathf.Lerp(1.55f,1.04f,Mathf.Clamp01(trialTime/TugDuration));
        if(previous<.47f && tugBeat>=.47f) Chime(1.5f);
        for(int p=0;p<humanCount;p++)
        {
            if (!playerAlive[p]) continue;
            bool press=p==0?Pressed(keys,Key.Space)||Pressed(keys,Key.A):Pressed(keys,Key.Enter)||Pressed(keys,Key.RightArrow);
            if(!press || tugAttempted[p]) continue;
            tugAttempted[p]=true;
            float width=TugWidth();
            float error=DialError(p,previous,tugBeat);
            bool hit=error<=width*.5f,perfect=error<=width*.18f;
            stage25D.PlayTugPull(p,true,perfect?1f:hit?.75f:.24f);
            tugProgress+=(perfect?10f:hit?6.5f:-6f)/LivingHumans;
            tugFeedback[p]=perfect?"¡Perfecto!":hit?"Buen tirón":"Fuera de tiempo";
            tugMisses[p]=hit?0:tugMisses[p]+1;
            if(tugMisses[p]>=3)playerAlive[p]=false;
            Chime(perfect?1.7f:hit?1.25f:.6f);
        }
        if(tugBeat>=1f)
        {
            tugBeat%=1f;
            for(int p=0;p<humanCount;p++)
            {
                if(!playerAlive[p]) continue;
                if(!tugAttempted[p])
                {
                    tugProgress-=3f/LivingHumans;
                    tugFeedback[p]="Sin tirón";
                    if(++tugMisses[p]>=3) playerAlive[p]=false;
                }
                ResetDial(p);
                tugAttempted[p]=false;
            }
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

    private void DrawTug()
    {
        TimingCaption(new Rect(155,320,650,26),$"Pulsa en verde · Dorado da más fuerza · {Mathf.CeilToInt(Mathf.Max(0,TugDuration-trialTime))} s");
        for(int p=0;p<humanCount;p++)
        {
            float x=humanCount==1?480:320+p*320;
            if(playerAlive[p]) DrawTimingDial(new Vector2(x,376),p,tugBeat,TugWidth());
            string result=playerAlive[p]?$"{tugFeedback[p]} · Fallos {tugMisses[p]}/3":"FUERA";
            TimingCaption(new Rect(x-160,411,320,27),$"J{p+1} · {(p==0?"ESPACIO / A":"ENTER / →")} · {result}");
        }
        Fill(new Rect(370,450,220,5),new Color(.20f,.25f,.31f));
        Fill(new Rect(370,450,tugProgress*2.2f,5),new Color(.27f,.71f,.52f));
        Fill(new Rect(501,447,2,11),Color.white);
        TimingCaption(new Rect(135,461,690,29),$"Fuerza {Mathf.RoundToInt(tugProgress)} % · Llega a 100 % o acaba con 60 %");
        if(isPractice && GUI.Button(new Rect(12,12,122,31),"Volver al menú")) screen=Screen.Title;
    }
}
