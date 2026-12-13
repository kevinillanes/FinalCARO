using UnityEngine;

public sealed partial class PixelSurvivalGame
{
    private bool paused, previousAudioPause;
    private float previousTimeScale;

    private void ApplyPause(bool value)
    {
        if(paused==value)return;
        paused=value;
        if(value){
            previousTimeScale=Time.timeScale;
            previousAudioPause=AudioListener.pause;
            Time.timeScale=0;
            AudioListener.pause=true;
        }else{
            Time.timeScale=previousTimeScale;
            AudioListener.pause=previousAudioPause;
        }
    }

    private void TogglePause()
    {
        if(lanMenu){
            if(lan==null || !lan.Hosting || lan.Round==0)return;
            lan.SetPaused(!lan.Paused);
            ApplyPause(lan.Paused);
        }else if(screen!=Screen.Title)ApplyPause(!paused);
    }

    private void SyncPause()
    {
        if(lan.ReturningToTitle){
            CloseLan();
            lanMenu=false;
            screen=Screen.Title;
        }else ApplyPause(lan.Paused);
    }

    private void ExitPausedGame()
    {
        if(lan!=null){
            if(!lan.Hosting)return;
            lan.EndSession();
            if(lan.HasGuests){
                // Keep sending the end state until guests have left.
                backgroundHost=lan;
                lan=null;
            }
            CloseLan();
            lanMenu=false;
            cookieResult=storyChoice=0;lanCookieRound=-1;watched=-1;watching=false;
        }
        ApplyPause(false);
        isPractice=false;
        screen=Screen.Title;
    }

    private void DrawPauseMenu()
    {
        Fill(new Rect(0,0,960,540),new Color(.02f,.025f,.05f,.72f));
        Fill(new Rect(280,135,400,270),new Color(.05f,.07f,.11f,.98f));
        Label(new Rect(300,157,360,54),"PAUSA",titleStyle);
        if(lan!=null && !lan.Hosting){
            Label(new Rect(310,220,340,104),"El anfitrión ha pausado la partida.",bodyStyle);
            return;
        }
        if(GUI.Button(new Rect(328,226,304,50),"Continuar",buttonStyle))TogglePause();
        if(GUI.Button(new Rect(328,295,304,50),"Salir al menú principal",buttonStyle))ExitPausedGame();
        if(lan!=null)Label(new Rect(300,350,360,44),"Salir devuelve a toda la sala al menú.",smallStyle);
    }
}
