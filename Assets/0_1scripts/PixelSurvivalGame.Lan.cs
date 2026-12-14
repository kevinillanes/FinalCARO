using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class PixelSurvivalGame
{
    private LanArena lan,backgroundHost;
    private void LeaveNetwork(){
        if(lan!=null && lan.Hosting && lan.Playing && LanDead && lan.HasGuests && lan.Story!=LanArena.Beat.Exit){
            backgroundHost=lan;lan=null;watched=-1;watching=false;storyChoice=cookieResult=0;lanCookieRound=-1;
        }else CloseLan();
        lanMenu=false;screen=Screen.Title;lanMessage="";
    }
    private void TickBackgroundHost(){
        if(backgroundHost==null)return;
        try{backgroundHost.Tick(Vector2.zero,false,false,false,Time.unscaledDeltaTime);}
        catch(Exception e) when(e is SocketException || e is IOException){backgroundHost.Dispose();backgroundHost=null;Application.runInBackground=oldBackground;return;}
        if(backgroundHost.HasGuests)return;
        backgroundHost.Dispose();backgroundHost=null;Application.runInBackground=oldBackground;
    }
    private bool lanMenu,oldBackground;
    private string joinCode="",joinAddress="",lanMessage="";
    private byte cookieResult,storyChoice;
    private int lanCookieRound=-1, watched=-1;
    private bool watching,previousLight;private int audibleRound=-1,ropeCue=-1;private byte previousLife;
    private LanArena.Beat lastBeat;
    private bool LanCookie=>lan!=null && lan.Round==2 && lan.Story==LanArena.Beat.Play;
    private bool LanDead=>lan.Playing && lan.Life[lan.Local]==0;
    private void PresentNetwork(){
        if(lan==null)return;
        if(lan.Playing){
            if(lan.Story!=LanArena.Beat.Brief && lan.Story!=LanArena.Beat.Play && stage25D.ShowNetworkStory(lan))return;
            stage25D.PresentLan(lan,watched);
            if(LanCookie && lan.Life[lan.Local]>0 && lanCookieRound==2)
                stage25D.ShowSugarDoors(lan.Local,chosenDoor,doorReveal);
        }else if(lan.Round==LanArena.End && lan.Stage>0)stage25D.ShowLanWinner(lan);
    }

    private void CloseLan(){
        ApplyPause(false);
        if(lan==null)return;
        lan.Dispose();lan=null;cookieResult=storyChoice=0;watched=-1;watching=false;lanCookieRound=-1;Application.runInBackground=oldBackground;
    }
    private void OpenLan(bool host){
        if(backgroundHost!=null){lanMessage="La partida anterior sigue abierta para los supervivientes.";return;}
        ushort code=0;
        if(!host && (joinCode.Length!=4 || !ushort.TryParse(joinCode,out code) || code<1000)){
            lanMessage="Escribe los cuatro números de la sala.";return;
        }
        IPAddress address=null;
        string ip=joinAddress.Trim();
        if(!host && ip.Length>0 && (!IPAddress.TryParse(ip,out address) || address.AddressFamily!=AddressFamily.InterNetwork ||
            address.ToString()!=ip || address.Equals(IPAddress.Any) || address.GetAddressBytes()[0]>=224)){
            lanMessage="Escribe la IPv4 que aparece en la pantalla del anfitrión.";return;
        }
        try{
            lan=new LanArena(host,code,address);
            oldBackground=Application.runInBackground;Application.runInBackground=true;lanMessage="";
        }catch(SocketException e){lanMessage=host && e.SocketErrorCode==SocketError.AddressAlreadyInUse
            ?"El puerto de la sala ya está en uso. Cierra la otra partida que está alojada en este equipo."
            :"No se pudo abrir la sala: "+e.Message;}
    }
    private void UpdateLan(){
        if(lan==null)return;
        if(lan.Paused){
            try{lan.Tick(Vector2.zero,false,false,false,Time.unscaledDeltaTime);SyncPause();}
            catch(Exception e) when(e is SocketException || e is IOException){CloseLan();lanMessage=e.Message;}
            return;
        }
        bool active=lan.Playing && lan.Story==LanArena.Beat.Play;
        bool outside=active && (lan.Round==1 || lan.Round==7 || lan.Round==8 && lan.Towers);
        if(outside && !arenaAir.isPlaying)arenaAir.Play();
        arenaAir.volume=Mathf.MoveTowards(arenaAir.volume,outside?.38f:0,Time.unscaledDeltaTime);
        if(!outside && arenaAir.volume<=0 && arenaAir.isPlaying)arenaAir.Stop();
        if(active){
            byte life=lan.Life[lan.Local];
            if(audibleRound==lan.Round){
                if(life<previousLife)cueSpeaker.PlayOneShot(impactTone);
                if(lan.Round==1 && previousLight!=lan.Green)Chime(lan.Green?1.5f:.62f);
                if(lan.Round==7 && ropeCue!=(int)(lan.Meter+.45f)){ropeCue=(int)(lan.Meter+.45f);Chime(1.4f);}
            }else {cueSpeaker.PlayOneShot(victoryTone);ropeCue=0;}
            audibleRound=lan.Round;previousLight=lan.Green;previousLife=life;
        }
        var k=Keyboard.current;
        var mouse=Mouse.current;
        Vector2 cursor=mouse?.position.ReadValue()??Vector2.zero;
        cursor.y=UnityEngine.Screen.height-cursor.y;
        Vector2 origin=UiOrigin(out float scale);
        if(lan.Story!=lastBeat){lastBeat=lan.Story;storyChoice=0;}
        if(LanCookie && lan.Life[lan.Local]>0){
            if(lanCookieRound!=2){lanCookieRound=2;cracks=new int[2];BeginCookieTurn(0);cookieResult=0;}
            if(cookieResult==0)StepCookieTurn((cursor-origin)/scale,mouse?.leftButton.wasPressedThisFrame==true,mouse?.leftButton.isPressed==true,Time.unscaledDeltaTime);
        }
        if(lan.Playing && LanDead && (watched<0 || lan.Life[watched]==0))watched=lan.NextLiving(-1);
        bool live=lan.Local>=0 && lan.Playing && !LanDead;
        bool canSkip=lan.Story is LanArena.Beat.Kidnap or LanArena.Beat.Dorm or LanArena.Beat.Results or LanArena.Beat.Betrayal or LanArena.Beat.Brief or LanArena.Beat.Act or LanArena.Beat.Controls;
        if(live && canSkip && k!=null && Pressed(k,Key.Space))storyChoice=LanArena.ReadyChoice;
        Key action=lan.Round==1 || lan.Round==6?Key.G:lan.Round==4?Key.F:lan.Round==8?controls[0].FinalAttack:Key.Space;
        try{
            lan.Tick(!live || k==null?Vector2.zero:controls[0].Direction(k),active && live && k!=null && (Pressed(k,action) || lan.Round==7 && Pressed(k,Key.W) || lan.Round==5 && Pressed(k,Key.A)),
                live && k!=null && Pressed(k,lan.Round==8 || lan.Round==4?Key.Space:Key.A),live && k!=null && Pressed(k,lan.Round==8?controls[0].FinalDodge:Key.D),
                Time.unscaledDeltaTime,(cursor-origin)/scale,mouse?.leftButton.isPressed==true,LanCookie?cookieResult:storyChoice,live && k!=null && Pressed(k,lan.Round==8?controls[0].FinalPush:Key.G),live && k!=null && k[controls[0].Run].isPressed);
            if(lan.Story!=lastBeat){lastBeat=lan.Story;storyChoice=0;}
            SyncPause();
        }catch(Exception e) when(e is SocketException || e is IOException){CloseLan();lanMessage=e.Message;}
    }
    private void DrawLan(){
        if(lan!=null && lan.Playing){
            if(lan.Story!=LanArena.Beat.Play)DrawNetworkStory();else DrawLanTrial();
            if(LanDead && lan.Story!=LanArena.Beat.Exit && lan.Story!=LanArena.Beat.Controls){
                if(!watching){if(GUI.Button(new Rect(265,86,430,42),"Eliminado · Quedarme como espectador",buttonStyle))watching=true;}
                else if(watched>=0 && GUI.Button(new Rect(240,76,480,35),$"Viendo al participante {watched+1:000} · Cambiar",smallStyle))watched=lan.NextLiving(watched);
            }
        }
        else if(lan!=null && lan.Round==LanArena.End && lan.Stage>0){
            int slot=lan.Stage-1;TimingCaption(new Rect(150,435,660,46),lan.Human(slot)?$"Gana J{slot+1}":$"Gana el participante {slot+1:000}");
        }else{
            Fill(new Rect(116,65,728,406),new Color(.04f,.06f,.09f,.97f));
            Label(new Rect(130,80,700,55),"SALA EN RED LOCAL",titleStyle);
            if(lan==null){
                Label(new Rect(150,140,660,38),$"1 a 4 jugadores · {LanArena.Count} concursantes",bodyStyle);
                Label(new Rect(150,176,660,32),"Ocho pruebas · Final al azar",smallStyle);
                if(GUI.Button(new Rect(295,214,370,44),"Crear partida",buttonStyle))OpenLan(true);
                GUI.Label(new Rect(146,271,176,32),"Código de sala",smallStyle);
                joinCode=GUI.TextField(new Rect(158,306,152,32),joinCode,4);
                GUI.Label(new Rect(318,271,324,32),"IP del anfitrión (opcional)",smallStyle);
                joinAddress=GUI.TextField(new Rect(330,306,300,32),joinAddress,15);
                if(GUI.Button(new Rect(646,302,154,40),"Unirse",buttonStyle))OpenLan(false);
                Label(new Rect(136,351,688,94),lanMessage.Length>0?lanMessage:"Usa el código para buscar la sala. Si no aparece, añade la IPv4 del anfitrión.",smallStyle);
            }else if(lan.Round==0){
                int count=0;for(int i=0;i<4;i++)if(lan.Human(i))count++;
                Label(new Rect(130,164,700,52),$"Código de sala   {lan.Code:D4}",titleStyle);
                Label(new Rect(130,216,700,46),lan.Local<0?(joinAddress.Trim().Length>0?"Conectando con "+joinAddress.Trim()+"…":"Buscando sala en la red…"):$"{count}/4 conectados",smallStyle);
                if(lan.Hosting){
                    Label(new Rect(136,260,688,86),string.IsNullOrEmpty(lan.HostAddresses)
                        ?"Comparte el código y la IPv4 de tu conexión Wi-Fi o Ethernet."
                        :"Comparte el código y la IP de la red que usan los jugadores:\n"+lan.HostAddresses,smallStyle);
                    if(GUI.Button(new Rect(305,362,350,52),"Comenzar partida",buttonStyle))lan.Start();
                }
                if(!lan.Hosting && lan.Local>=0)Label(new Rect(130,304,700,50),"Esperando al anfitrión",smallStyle);
            }else{
                string winner="Ningún jugador sobrevivió.";
                for(int i=0;i<4;i++)if(lan.Human(i) && lan.Life[i]>0)winner=$"J{i+1} gana la partida";
                Label(new Rect(150,203,660,90),winner,bodyStyle);
            }
        }
        if((lan==null || !lan.Playing || LanDead || lan.Story==LanArena.Beat.Exit) && GUI.Button(new Rect(12,lan!=null && lan.Playing && lan.Story==LanArena.Beat.Play?64:12,116,32),"Salir de LAN")){
            LeaveNetwork();
        }
    }
    private void DrawNetworkStory(){
        phaseTime=lan.StoryTime;trialIndex=lan.Round-1;towers=lan.Towers;
        switch(lan.Story){
            case LanArena.Beat.Kidnap:DrawKidnap();return;
            case LanArena.Beat.Dorm:DrawWelcome();return;
            case LanArena.Beat.Brief:DrawInterlude();return;
            case LanArena.Beat.Controls:DrawControls();return;
            case LanArena.Beat.Betrayal:insiderBetrayed=lan.NereaChosen && lan.Trusted;DrawBetrayal();return;
        }
        Fill(new Rect(130,110,700,300),new Color(.04f,.06f,.10f,.94f));
        string title="PRUEBA SUPERADA",line="Los supervivientes pasan a la siguiente prueba.",yes="",no="";
        switch(lan.Story){
            case LanArena.Beat.Vote:title="LA ASAMBLEA";line="Se necesita mayoría para continuar. Un empate abre las puertas.";yes="SEGUIR";no="SALIR";break;
            case LanArena.Beat.Act:title="EL ACTA";line=$"Seguir: {lan.VotesYes} · Salir: {lan.VotesNo}";break;
            case LanArena.Beat.Exit:title="LA PUERTA ABIERTA";line="Los cerrojos ceden. Esta vez el grupo vuelve a casa.";break;
            case LanArena.Beat.Alliance:line="Un participante te ofrece protegerte esta noche si compartes tu ración.";yes="COMPARTIR";no="GUARDAR RACIÓN";break;
            case LanArena.Beat.Insider:
                if(!lan.NereaChosen){
                    line=$"Preparando el puente de cristal…  {Mathf.Max(0,Mathf.CeilToInt(25-lan.StoryTime))} s";
                    break;
                }
                title="EL GUARDIA ENMASCARADO";
                line="Soy Nerea. Solo tú puedes ver este mensaje. Puedo revelarte qué paneles son seguros. ¿Confías en mí?";
                yes="CONFIAR";no="NO CONFIAR";break;
        }
        Label(new Rect(150,126,660,55),title,titleStyle);Label(new Rect(160,190,640,92),line,bodyStyle);
        if(yes.Length>0 && !LanDead && (lan.Voted&(1<<lan.Local))==0){
            if(GUI.Button(new Rect(238,305,225,50),yes,buttonStyle))storyChoice=1;
            if(GUI.Button(new Rect(495,305,225,50),no,buttonStyle))storyChoice=2;
        }else if(yes.Length>0)Label(new Rect(200,300,560,40),"Esperando la decisión del grupo",smallStyle);
    }
    private void DrawLanTrial(){
        int p=lan.Local;
        string title=TrialNames[lan.Round-1],hint="";
        switch(lan.Round){
            case 1: title=lan.Green?"VERDE · AVANZA":"ROJO · DETENTE";break;
            case 2:
                if(!LanDead && lanCookieRound==2 && cookieResult!=0)hint="Figura terminada · Esperando al resto";
                break;
            case 3:
                title=$"CARRUSEL · VUELTA {lan.Stage}/3 · GRUPOS DE {lan.GroupSize}";
                if(!lan.DoorsOpen)hint="Las puertas están cerradas";
                if(!LanDead && lan.Progress[p]>0){
                    int door=lan.Progress[p]-1,inside=lan.Occupants(door);
                    hint=inside==lan.Doors[door]
                        ? $"Puerta {door+1} · Grupo confirmado · {inside}/{lan.Doors[door]}"
                        : $"Puerta {door+1} · {inside}/{lan.Doors[door]}";
                }
                stage25D.DrawLanDoors(lan,smallStyle);break;
            case 4:
                DrawHealth(480,377,p,lan.Life[p],"Resiste");
                break;
            case 5: DrawTugDial(lan.TugNeedle,lan.TugTarget,lan.Meter,true);break;
            case 6: if(lan.NereaChosen && lan.Trusted && !LanDead){string path="";for(int n=0;n<8;n++)path+=((lan.Route&(1<<n))==0?" I":" D");TimingCaption(new Rect(210,80,540,30),"Pista de Nerea ·"+path);}break;
            case 7: hint=$"Vuelta {Mathf.Min(18,1+Mathf.FloorToInt(lan.Meter))}/18";break;
            case 8:
                DrawHealth(480,430,p,lan.Life[p],ItemName(lan.Progress[p]>>5),FinalHealth);
                title=lan.Towers?"FINAL · AZOTEAS":"FINAL · CENA";break;
        }
        var heading=new Rect(190,12,580,44);
        Fill(heading,new Color(.035f,.055f,.085f,.9f));
        Label(heading,title,titleStyle);
        if(lan.Round==8)return;
        if(lan.Round==2 && !LanDead && lanCookieRound==2 && cookieResult==0){DrawCookie();return;}
        if(hint.Length>0)TimingCaption(new Rect(70,448,820,32),hint);
        if(lan.Round==1){
            string status=LanDead?"Eliminado":lan.Pos[p].y>31?"Zona verde":$"Faltas {RedStrikeLimit-lan.Life[p]}/{RedStrikeLimit}";
            TimingCaption(new Rect(60,505,840,28),$"Prueba 1/8 · J{p+1} · {status}");
            return;
        }
        if(lan.Round==4){
            TimingCaption(new Rect(60,505,840,28),"Prueba 4/8 · Red local");
            return;
        }
        TimingCaption(new Rect(60,505,840,28),$"Prueba {lan.Round}/8 · J{p+1} · {(lan.Life[p]==0?"Eliminado":lan.Life[p]+" vidas")}");
    }
}
