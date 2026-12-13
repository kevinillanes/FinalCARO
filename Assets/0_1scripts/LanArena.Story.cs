using System;
using UnityEngine;

internal sealed partial class LanArena
{
    internal enum Beat : byte { Play,Kidnap,Dorm,Vote,Act,Results,Alliance,Insider,Betrayal,Brief,Exit }
    internal Beat Story;
    internal float StoryTime;
    internal byte VotesYes,VotesNo,Voted,Route;
    internal bool Trusted;
    private bool sharedFood;private int ally=-1;private readonly float[] block=new float[4],blockWait=new float[4];
    private void SetStory(Beat next){
        Story=next;StoryTime=0;Array.Clear(choices,0,4);Array.Clear(pending,0,4);
    }
    private void StartStory(int round){
        switch(round){
            case 1:SetStory(Beat.Kidnap);break;
            case 2:SetStory(Beat.Vote);break;
            case 3:SetStory(Beat.Alliance);break;
            case 6:SetStory(Beat.Insider);break;
            case 7:SetStory(Beat.Betrayal);break;
            case End:SetStory(Beat.Play);break;
            default:SetStory(Beat.Results);break;
        }
    }
    private void AdvanceStory(float dt){
        StoryTime+=dt;
        bool skip=(pending[0]&1)!=0 && StoryTime>.5f;
        switch(Story){
            case Beat.Kidnap: if(skip || StoryTime>=12)SetStory(Beat.Dorm);break;
            case Beat.Dorm: if(skip || StoryTime>=16)SetStory(Beat.Play);break;
            case Beat.Results: case Beat.Betrayal: if(skip || StoryTime>=6)SetStory(Beat.Brief);break;
            case Beat.Brief: if(skip || StoryTime>=6)SetStory(Beat.Play);break;
            case Beat.Vote: case Beat.Insider: case Beat.Alliance:
                int needed=0;
                for(int p=0;p<4;p++){
                    if(!Human(p) || Life[p]==0)continue;
                    needed|=1<<p;
                    if((Voted&(1<<p))!=0 || choices[p]==0)continue;
                    Voted|=(byte)(1<<p);if(choices[p]==1)VotesYes++;else VotesNo++;
                }
                if((Voted&needed)!=needed && StoryTime<25)return;
                if(Story==Beat.Vote){
                    for(int i=0;i<Count;i++)if(!Human(i) && Life[i]>0){
                        if(UnityEngine.Random.value<.65f)VotesYes++;else VotesNo++;
                    }
                    SetStory(Beat.Act);break;
                }
                if(Story==Beat.Insider){
                    Trusted=VotesYes>VotesNo;Route=0;
                    for(int i=0;i<8;i++)if(right[i])Route|=(byte)(1<<i);
                }else {sharedFood=VotesYes>VotesNo;for(int i=4;i<Count;i++)if(Life[i]>0){ally=i;break;}}
                VotesYes=VotesNo=Voted=0;SetStory(Beat.Brief);break;
            case Beat.Act:
                if(skip || StoryTime>=5){
                    bool stay=VotesYes>VotesNo;SetStory(stay?Beat.Brief:Beat.Exit);
                    if(stay)VotesYes=VotesNo=Voted=0;
                }break;
        }
    }
    internal int NextLiving(int current){
        for(int offset=1;offset<=Count;offset++){
            int n=(Math.Max(-1,current)+offset)%Count;if(Life[n]>0)return n;
        }
        return -1;
    }
}
