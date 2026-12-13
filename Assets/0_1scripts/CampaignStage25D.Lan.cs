using UnityEngine;

public sealed partial class CampaignStage25D
{
    private readonly bool[] previouslyAlive=new bool[LanArena.Count];
    private float shotUntil;private Vector3 impact;
    internal bool ShowNetworkStory(LanArena game){
        int view;
        switch(game.Story){
            case LanArena.Beat.Kidnap:view=Kidnap;break;
            case LanArena.Beat.Dorm:view=Welcome;break;
            case LanArena.Beat.Vote: case LanArena.Beat.Act: case LanArena.Beat.Exit:view=Vote;break;
            case LanArena.Beat.Insider:view=Insider;break;
            case LanArena.Beat.Betrayal:view=Betrayal;break;
            case LanArena.Beat.Alliance:view=Welcome;break;
            default:return false;
        }
        if(lastScreen!=view){rosterSlots=LanArena.Count;BuildStage(view,0);}
        if(view==Kidnap){
            UpdateActors(view,0,1,game.StoryTime,0,0,true,-1,0,0,false,false,Vector2.zero,Vector2.zero,null,null,null,null,null,null,null);
        }else{
            for(int i=0;i<actors.Count;i++){
                bool dorm=view==Vote || view==Welcome;
                Vector3 pos=dorm?new Vector3(-6.5f+(i%11)*1.3f,.05f,-6f+(i/11)*1.55f):new Vector3(-2f+i*2,.05f,0);
                PlaceActor(actors[i],pos,!dorm && i>0,false,0,!dorm || game.Life[i]>0);
            }
            FrameArena(view,0,game.StoryTime,1,0,0,Vector2.zero,Vector2.zero);
        }
        return true;
    }
    internal void ShowLanWinner(LanArena game){
        int slot=game.Stage-1;
        if(lastScreen!=Victory){BuildStage(Victory,Final);poses[actors[0]]=new ArenaCharacterPose(CastSkin.Green_Unarmed,slot+1,game.Human(slot)?slot+1:0);}
        ShowWinners(game.TimeLeft,slot,1);
    }
    internal void DrawLanDoors(LanArena game,GUIStyle style){
        if(lastTrial!=Carousel || game.Elapsed<4)return;
        for(int d=0;d<game.Doors.Length;d++){
            var p=PixelSurvivalGame.CarouselDoors[d];var tip=CarouselLabel(new Vector3(p.x,3.3f,p.y));
            RoleTag(tip,$"{d+1} · {game.Occupants(d)}/{game.Doors[d]}",PlayerGold,76,style);
        }
    }

    internal void PresentLan(LanArena game,int watched){
        int trial=game.Round-1;
        if(lastScreen!=Round || lastTrial!=trial || rosterSlots!=LanArena.Count){
            rosterSlots=LanArena.Count;rosterHumans=0;
            Towers=game.Towers;
            if(trial==Rope || trial==Tug){
                float extent=6.3f;for(int i=0;i<LanArena.Count;i++)if(game.Life[i]>0)extent=Mathf.Max(extent,Mathf.Abs(game.Pos[i].x)+1.4f);
                if(trial==Rope)swingSpan=extent;else tugEnd=extent;
            }
            BuildStage(Round,trial);System.Array.Clear(previouslyAlive,0,previouslyAlive.Length);shotUntil=0;
            if(trial==Cookie && vestibule!=null)vestibule.gameObject.SetActive(false);
        }
        int follow=game.Local;
        if(game.Life[follow]==0)follow=watched>=0?watched:game.NextLiving(-1);
        Vector3 focus=Vector3.zero;
        for(int i=0;i<LanArena.Count;i++){
            if(game.Life[i]==0){
                if(trial==RedLight && previouslyAlive[i] && game.Effect[i]==3){
                    impact=new Vector3(game.Pos[i].x,.9f,game.Pos[i].y);shotUntil=Time.time+.36f;
                }
                previouslyAlive[i]=false;actors[i].SetActive(false);continue;
            }
            previouslyAlive[i]=true;
            Vector2 p=game.DisplayPosition(i);
            var feet=new Vector3(p.x,.05f,p.y);
            if(trial==Bridge){
                feet=new Vector3(p.x+(i%5-2)*.14f,2.57f,-8.05f+2.05f*p.y);
                if(jumpEnd[i]!=feet){
                    jumpStart[i]=jumpEnd[i]==Vector3.zero?feet:actors[i].transform.position;
                    jumpBlend[i]=jumpEnd[i]==Vector3.zero?1:0;jumpEnd[i]=feet;
                }
                jumpBlend[i]=Mathf.MoveTowards(jumpBlend[i],1,Time.deltaTime*3.7f);
                float t=jumpBlend[i];feet=Vector3.Lerp(jumpStart[i],feet,t)+Vector3.up*(3.8f*t*(1-t));
            }
            if(trial==Carousel && p.sqrMagnitude<16)feet.y=.41f;
            if(trial==Tug)feet.y=2.75f;
            if(trial==Rope){float jump=game.Progress[i]/(100f*PixelSurvivalGame.JumpDuration);feet.y=.94f+4*jump*(1-jump)*1.4f;}
            if(trial==Final){int roof=PixelSurvivalGame.Roof(p,game.Elapsed);float jump=Mathf.Clamp01(game.Effect[i]/68f);feet.y=(Towers?(roof<0?.6f:PixelSurvivalGame.RoofHeight(roof)):.05f)+1.8f*Mathf.Sin(Mathf.PI*jump);}
            if(i==follow)focus=feet;
            var actor=actors[i];
            if(!poses.ContainsKey(actor)){
                actor.name=$"Participante {i+1:000}";
                poses[actor]=new ArenaCharacterPose(CastSkin.Green_Unarmed,i+1,game.Human(i)?i+1:0);
            }
            var pose=poses[actor];
            bool danger=game.Hostile[i];
            pose.Draw(actor.transform,feet,feet.y,true,true,0,characterArt,-1,danger);
            actor.SetActive(game.Life[i]>0 && (trial!=Carousel || game.Progress[i]==0));
            if(!actor.activeSelf)continue;
            var image=actor.GetComponent<SpriteRenderer>();
            if(trial==Final){
                int bits=game.Progress[i],motion=bits&~3,item=bits&3;
                if(motion>0){
                    var animation=motion==4?CastMotion.Hurt:motion==8?CastMotion.Push:motion==12?CastMotion.Attack:motion==16?CastMotion.Interact:CastMotion.Run;
                    image.sprite=characterArt.Frame(CastSkin.Green_Unarmed,animation,1,(int)(Time.time*18)%6,i+1,pose.Human,!game.Human(i));
                }
                Transform gear=actor.transform.Find("Equipo");
                if(item>0 && gear==null)gear=Box("Equipo",new Vector3(.64f,.85f,-.1f),item==1?new Vector3(.14f,.74f,.13f):new Vector3(.52f,.60f,.12f),item==1?goldMat:blueMat,actor.transform).transform;
                if(gear!=null){gear.gameObject.SetActive(item>0);gear.localRotation=Quaternion.Euler(0,0,motion==12?65:15);}
            }
            if(trial==Tug)image.sprite=characterArt.Frame(CastSkin.Green_Unarmed,CastMotion.Pull,1,(int)(game.Elapsed*8+i)%6,i+1,pose.Human,danger);
            if(trial!=Final && game.Effect[i]!=0)image.sprite=characterArt.Frame(CastSkin.Green_Unarmed,game.Effect[i]==2?CastMotion.Hurt:trial==Night?CastMotion.Attack:CastMotion.Push,1,(int)(Time.time*14)%6,i+1,game.Human(i)?i+1:0,danger);
            image.color=i==game.Local?new Color(.55f,1,.66f):game.Human(i)?new Color(.62f,.94f,1):Color.white;
        }
        if(trial==RedLight){
            if(shotTrail!=null){
                shotTrail.enabled=Time.time<shotUntil;
                if(shotTrail.enabled){shotTrail.SetPosition(0,new Vector3(0,1.4f,29.5f));shotTrail.SetPosition(1,impact);}
            }
            if(signalLamp!=null)signalLamp.sharedMaterial=game.Green?greenMat:redMat;
            if(dollFrames!=null && dollFrames.Length>0 && dollRenderer!=null)dollRenderer.sprite=dollFrames[game.Green?dollFrames.Length/2:0];
            for(int i=LanArena.Count;i<actors.Count;i++)PlaceActor(actors[i],new Vector3(-5+(i-LanArena.Count)*5,.05f,29.5f),true,Time.time<shotUntil,0);
        }
        if(trial==Bridge)for(int i=0;i<8;i++){
            if(game.Glass[i]==0)continue;
            SetMaterial(bridgeLeft[i],game.Glass[i]==1?greenMat:redMat);
            SetMaterial(bridgeRight[i],game.Glass[i]==2?greenMat:redMat);
        }
        if(trial==Cookie)for(int i=LanArena.Count;i<actors.Count;i++)PlaceActor(actors[i],new Vector3((i-LanArena.Count)*14-7,0,2),true,false,0);
        if(trial==Carousel){
            bool open=game.Elapsed>=4;
            carouselPlatform.localRotation=Quaternion.Euler(0,Mathf.Min(4,game.Elapsed)*75f,0);
            for(int d=0;d<carouselShutters.Length;d++){
                var shutter=carouselShutters[d];var scale=shutter.localScale;scale.y=open?.10f:2.4f;shutter.localScale=scale;
                shutter.localPosition=new Vector3(0,2.45f-scale.y*.5f,.48f);
                doorLamps[d].sharedMaterial=open && game.Occupants(d)==game.Doors[d]?greenMat:goldMat;
            }
        }
        if(trial==Tug){
            UpdateRope(tugRope,.33f,game.Elapsed,0,0);UpdateRope(tugRopeFiberA,.33f,game.Elapsed,.085f,1.2f);
            UpdateRope(tugRopeFiberB,.33f,game.Elapsed,.085f,3.4f);
            ropeMarker.transform.localPosition=new Vector3((50-game.Meter)*.04f,3.8f,1.5f);
        }
        if(trial==Rope){
            float angle=(game.Meter-.83f)*2*Mathf.PI;
            for(int n=0;n<swingRope.positionCount;n++){
                float u=n/(float)(swingRope.positionCount-1),bow=Mathf.SmoothStep(0,1,Mathf.Min(u,1-u)*8);
                swingRope.SetPosition(n,new Vector3(Mathf.Lerp(-swingSpan,swingSpan,u),2.64f-1.65f*Mathf.Cos(angle)*bow,1.65f*Mathf.Sin(angle)*bow));
            }
        }
        if(trial==Final)for(int n=0;n<3;n++){
            Vector2 c=Towers?PixelSurvivalGame.TowerCenter(n,game.Elapsed):new Vector2((n-1)*4,-1.4f);
            if(Towers)roofs[n].position=new Vector3(c.x,0,c.y);
            prizes[n].position=new Vector3(c.x,(Towers?PixelSurvivalGame.RoofHeight(n):0)+.13f,c.y);
            prizes[n].gameObject.SetActive((game.Supplies&(1<<n))!=0);
        }
        if(trial==RedLight && game.Elapsed<3 && follow>=0){
            float progress=Mathf.InverseLerp(-12,31,game.Pos[follow].y)*760f;
            FrameArena(Round,RedLight,game.Elapsed,1,progress,progress,Vector2.zero,Vector2.zero);return;
        }
        AimCamera(focus+Vector3.up,true,Mathf.Max(6.8f,10/sceneCamera.aspect));
    }
}

