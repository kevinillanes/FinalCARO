using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using UnityEngine;

// One authoritative simulation. Peers send input only; each snapshot fits in one datagram.
internal sealed partial class LanArena : IDisposable
{
    internal const int Port=38428, Count=100;
    // This revision uses the expanded final-item encoding and new carousel timings.
    private const int Protocol=0x3841524c;
    private const int SnapshotBytes=764+2*sizeof(float);
    internal readonly Vector2[] Pos=new Vector2[Count];
    internal readonly byte[] Life=new byte[Count], Effect=new byte[Count];
    internal readonly bool[] Hostile=new bool[Count];
    internal readonly byte[] Glass=new byte[8]; // 0 unknown, 1 left, 2 right
    private readonly bool[] right=new bool[8], movedRed=new bool[Count];
    private readonly float[] ready=new float[Count], effectEnd=new float[Count], think=new float[Count];
    private readonly Vector2[] intent=new Vector2[4];
    private readonly IPEndPoint[] peers=new IPEndPoint[4];
    private readonly int[] tokens=new int[4], received=new int[4];
    private readonly float[] heard=new float[4];
    private readonly byte[,] actions=new byte[4,4];
    private readonly byte[] localClicks=new byte[4], pending=new byte[4];
    private readonly UdpClient socket;
    private IPEndPoint server;
    private readonly int token=Guid.NewGuid().GetHashCode();
    internal Vector2 DisplayPosition(int i){
        Vector2 p=Pos[i];
        if(Hosting || Life[i]==0 || Story!=Beat.Play)return p;
        if(Local!=i && (Round==1 || Round==3 || Round==4 || Round==8))
            return Vector2.Lerp(fromSnapshot[i],p,(Time.realtimeSinceStartup-lastSnapshot)/snapshotGap);
        if(Local!=i)return p;
        float ahead=Mathf.Clamp(Time.realtimeSinceStartup-lastSnapshot+.013f,0,.06f);
        if(Round==1 && (Green || p.y>31))return new Vector2(Mathf.Clamp(p.x+lastSentMove.x*ahead*5.5f,-8,8),Mathf.Clamp(p.y+lastSentMove.y*ahead*5.5f,-20,43.45f));
        var next=p+ArenaView.GroundInput(lastSentMove)*ahead*(Round==3?CarouselPlayerSpeed:4.6f);
        if(Round==4)return ArenaView.MoveBetweenBunks(p,next);
        if(DoorsOpen && Progress[i]==0)return PixelSurvivalGame.CarouselBounds(next);
        return p;
    }
    private readonly Vector2[] fromSnapshot=new Vector2[Count];private float snapshotGap=.025f;
    private readonly bool[] running=new bool[4];private bool lastRun;
    private Vector2 lastSentMove;private byte lastSentChoice;private int lastSentRound;private Beat lastSentStory;
    private int seq;
    private float sendAt,lastSnapshot;
    internal int Local {get;private set;}
    internal int Seats {get;private set;}
    internal int Round {get;private set;}
    internal float TimeLeft {get;private set;}
    internal bool Green {get;private set;}
    internal bool Hosting {get;}
    internal readonly ushort Code;
    private float discoveryAt;
    private readonly List<IPEndPoint> discoveryTargets=new List<IPEndPoint>();
    private readonly IPEndPoint directHost;
    internal string HostAddresses {get;}
    internal const int End=9;
    internal bool Playing=>Round>0 && Round<End;
    internal readonly byte[] Progress=new byte[Count], Doors=new byte[9], Shapes=new byte[4];
    internal byte Stage, Supplies;
    internal float Meter;
    internal bool Towers;
    private readonly Vector2[] pointer=new Vector2[4];
    private readonly bool[] drawing=new bool[4];
    private readonly byte[] choices=new byte[4];
    internal bool Human(int i)=>i<4 && (Seats&(1<<i))!=0;
    internal LanArena(bool host,ushort code,IPAddress hostAddress=null){
        Hosting=host; Code=host?(ushort)UnityEngine.Random.Range(1000,10000):code;
        if(!host && hostAddress!=null){
            directHost=new IPEndPoint(hostAddress,Port);
            discoveryTargets.Add(directHost);
        }else{
            HostAddresses=FindLocalNetworks();
            if(!host){
                AddDiscoveryTarget(IPAddress.Broadcast);
                AddDiscoveryTarget(IPAddress.Loopback);
            }
        }
        socket=new UdpClient(new IPEndPoint(IPAddress.Any,host?Port:0));
        try{
            socket.EnableBroadcast=!host && directHost==null;
            socket.Client.Blocking=false;
        }catch{socket.Close();throw;}
        Local=host?0:-1;Seats=host?1:0;lastSnapshot=Time.realtimeSinceStartup;
    }
    private void AddDiscoveryTarget(IPAddress address){
        var endpoint=new IPEndPoint(address,Port);
        if(!discoveryTargets.Contains(endpoint))discoveryTargets.Add(endpoint);
    }
    private string FindLocalNetworks(){
        var addresses=new List<string>();
        try{
            foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces()){
                if(adapter.OperationalStatus!=OperationalStatus.Up || adapter.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
                try{
                    foreach(var entry in adapter.GetIPProperties().UnicastAddresses){
                        var address=entry.Address;
                        if(address.AddressFamily!=AddressFamily.InterNetwork || IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any))continue;
                        if(Hosting){addresses.Add(adapter.Name+" "+address);continue;}
                        var mask=entry.IPv4Mask;
                        if(mask==null)continue;
                        byte[] bytes=address.GetAddressBytes(), subnet=mask.GetAddressBytes();
                        if(subnet[3]>=254)continue; // /31 and /32 have no broadcast address.
                        for(int i=0;i<bytes.Length;i++)bytes[i]|=(byte)~subnet[i];
                        AddDiscoveryTarget(new IPAddress(bytes));
                    }
                }catch(Exception e) when(e is NetworkInformationException || e is NotSupportedException || e is NotImplementedException || e is SocketException){}
            }
        }catch(Exception e) when(e is NetworkInformationException || e is NotSupportedException || e is NotImplementedException || e is SocketException){}
        return string.Join("   ·   ",addresses);
    }
    private void Discover(byte kind,int id,IPEndPoint destination){
        using var ms=new MemoryStream();using var w=new BinaryWriter(ms);
        w.Write(Protocol);w.Write(kind);w.Write(id);w.Write(0);w.Write(Code);
        byte[] bytes=ms.ToArray();socket.Send(bytes,bytes.Length,destination);
    }
    internal bool HasGuests=>Array.Exists(peers,ep=>ep!=null);
    public void Dispose(){
        try{if(!Hosting && server!=null)Discover(5,token,server);}catch(SocketException){}finally{socket.Close();}
    }
    internal void Start(){
        if(!Hosting || Round!=0)return;
        for(int i=0;i<Count;i++)Life[i]=PixelSurvivalGame.RedStrikeLimit;
        Towers=UnityEngine.Random.value<.5f;Begin(1);
    }
    private FinishArea arrival;
    private void Begin(int round){
        if (round==1) arrival = new FinishArea();
        if(round==End){Stage=0;if(Round==8)for(int i=0;i<Count;i++)if(Life[i]>0){if(Stage!=0){Stage=0;break;}Stage=(byte)(i+1);}TimeLeft=0;}
        Round=round;StartStory(round);
        if(round==End)return;
        TimeLeft=Durations[round];Stage=0;Meter=0;Supplies=7;Array.Clear(Progress,0,Count);Array.Clear(Shapes,0,4);Array.Clear(choices,0,4);Green=true;
        Array.Clear(Glass,0,8);Array.Clear(pending,0,4);
        for(int k=0;k<8;k++)right[k]=UnityEngine.Random.value<.5f;
        for(int i=0;i<Count;i++){
            if(Life[i]>0)Life[i]=round==1?PixelSurvivalGame.RedStrikeLimit:(byte)3;
            Pos[i]=round==1?new Vector2((i%11-5)*1.35f,-12-i/11*.7f):
                round==4?new Vector2((i%11-5)*1.3f,-6+i/11*1.55f):new Vector2(i%2==0?-1:1,0);
            movedRed[i]=false;ready[i]=effectEnd[i]=0;Effect[i]=0;
            think[i]=UnityEngine.Random.Range(.5f,2.5f);
            Hostile[i]=!Human(i) && i%3==0;
        }
        SetupTrial();
    }
    internal bool Paused {get;private set;}
    internal bool ReturningToTitle {get;private set;}
    private ushort pauseRevision;
    internal void SetPaused(bool value){
        if(!Hosting || Round==0 || ReturningToTitle || Paused==value)return;
        Paused=value;pauseRevision++;sendAt=0;
        Array.Clear(intent,0,4);Array.Clear(pending,0,4);Array.Clear(choices,0,4);
    }
    internal void EndSession(){
        if(!Hosting)return;
        SetPaused(true);ReturningToTitle=true;sendAt=0;
    }
    internal void Tick(Vector2 move,bool action,bool left,bool east,float dt,Vector2 cursor=default,bool held=false,byte choice=0,bool push=false,bool run=false){
        float now=Time.realtimeSinceStartup;
        if(push)localClicks[3]++;if(action)localClicks[0]++;if(left)localClicks[1]++;if(east)localClicks[2]++;
        for(int n=0;n<64;n++){
            IPEndPoint from=null;
            byte[] data;
            try{
                if(socket.Available==0)break;
                data=socket.Receive(ref from);
            }catch(SocketException e) when(e.SocketErrorCode==SocketError.ConnectionReset || e.SocketErrorCode==SocketError.ConnectionRefused){
                // A previous UDP probe or snapshot reached a closed port.
                continue;
            }
            if(data.Length<15 || BitConverter.ToInt32(data,0)!=Protocol)continue;
            using var r=new BinaryReader(new MemoryStream(data,4,data.Length-4));
            byte kind=r.ReadByte();int id=r.ReadInt32(),serial=r.ReadInt32();
            if(r.ReadUInt16()!=Code)continue;
            if(Hosting && kind==5){int gone=Array.FindIndex(peers,ep=>from.Equals(ep));if(gone>0 && tokens[gone]==id){heard[gone]=now-26;}continue;}
            if(Hosting && kind==3 && Round==0){Discover(4,id,from);continue;}
            if(!Hosting && kind==4 && id==token && server==null && (directHost==null || directHost.Equals(from))){server=from;continue;}
            if(Hosting && kind==1 && data.Length==32){
                int p=Array.FindIndex(peers,ep=>from.Equals(ep));
                if(p<0 && Round==0){
                    p=Array.FindIndex(peers,1,ep=>ep==null);
                    if(p>0){peers[p]=from;tokens[p]=id;received[p]=-1;Seats|=1<<p;}
                }
                if(p<1 || tokens[p]!=id || serial<=received[p])continue;
                received[p]=serial;heard[p]=now;
                byte inputRound=r.ReadByte(),inputBeat=r.ReadByte();ushort revision=r.ReadUInt16();bool same=!Paused && revision==pauseRevision && inputRound==Round && inputBeat==(byte)Story;
                var direction=new Vector2(r.ReadSByte(),r.ReadSByte());if(same)intent[p]=Vector2.ClampMagnitude(direction,1);
                for(int k=0;k<4;k++){
                    byte counter=r.ReadByte();if(same && counter!=actions[p,k])pending[p]|=(byte)(1<<k);
                    actions[p,k]=counter;
                }
                pointer[p]=new Vector2(r.ReadInt16(),r.ReadInt16());drawing[p]=r.ReadBoolean() && same;
                running[p]=r.ReadBoolean();byte pick=r.ReadByte();if(same && pick>0 && pick<=6)choices[p]=pick;
            }else if(!Hosting && kind==2 && from.Equals(server) && id==token && serial>received[0] && data.Length==SnapshotBytes){
                int oldRound=Round;var oldBeat=Story;
                float gap=now-lastSnapshot;
                for(int j=0;j<Count;j++)fromSnapshot[j]=DisplayPosition(j);
                received[0]=serial;lastSnapshot=now;
                snapshotGap=Mathf.Clamp(gap,.012f,.05f);
                remoteNeedle=r.ReadSingle();remoteTarget=r.ReadSingle();
                Local=r.ReadByte();Seats=r.ReadByte();Round=r.ReadByte();TimeLeft=r.ReadSingle();Green=r.ReadBoolean();Story=(Beat)r.ReadByte();StoryTime=r.ReadSingle();VotesYes=r.ReadByte();VotesNo=r.ReadByte();Voted=r.ReadByte();Route=r.ReadByte();Trusted=r.ReadBoolean();byte control=r.ReadByte();Paused=(control&1)!=0;ReturningToTitle=(control&2)!=0;pauseRevision=r.ReadUInt16();
                recipient=(control&4)!=0?Local:-1;
                if(Round!=oldRound || Story!=oldBeat)choice=0;
                for(int k=0;k<8;k++)Glass[k]=r.ReadByte();
                Towers=r.ReadBoolean();Stage=r.ReadByte();Supplies=r.ReadByte();Meter=r.ReadSingle();
                r.Read(Shapes,0,4);r.Read(Doors,0,9);r.Read(Progress,0,Count);
                for(int i=0;i<Count;i++){
                    Pos[i]=new Vector2(r.ReadInt16()*.01f,r.ReadInt16()*.01f);
                    if(Round!=oldRound || Story!=oldBeat || (fromSnapshot[i]-Pos[i]).sqrMagnitude>4)fromSnapshot[i]=Pos[i];
                    Life[i]=r.ReadByte();byte flags=r.ReadByte();Effect[i]=(byte)(flags&127);Hostile[i]=(flags&128)!=0;
                }
            }
        }
        if(Hosting){
            for(int p=1;p<4;p++)if(peers[p]!=null && now-heard[p]>25){
                if(Round==3 && Progress[p]>0){
                    int door=Progress[p]-1;
                    if(Occupants(door)<Doors[door])Progress[p]=0;
                }
                peers[p]=null;intent[p]=Vector2.zero;Life[p]=0;pending[p]=0;
                if(Round==0){Seats&=~(1<<p);for(int k=0;k<4;k++)actions[p,k]=0;}
            }
            running[0]=run;intent[0]=move;pointer[0]=cursor;drawing[0]=held;if(choice>0)choices[0]=choice;
            pending[0]=(byte)((action?1:0)|(left?2:0)|(east?4:0)|(push?8:0));
            if(!Paused && Round==End)TimeLeft=Mathf.Min(15,TimeLeft+dt);
            if(!Paused && Playing && Story!=Beat.Play)AdvanceStory(dt);
            else if(!Paused && Playing){float step=Mathf.Min(dt,.1f);if(Round==1 || Round==4 || Round==6)Simulate(step);else SimulateTrial(step);}
            Array.Clear(pending,0,4);
        }else if(now-lastSnapshot>(Local<0?8:30)){
            if(Local>=0)throw new IOException("Se perdió la conexión con el anfitrión.");
            if(directHost==null)throw new IOException("Sala no encontrada. Comprueba el código o introduce también la IP del anfitrión.");
            throw new IOException("Sin respuesta. Revisa la IP, el código y que la sala siga abierta. La red debe permitir UDP "+Port+" entre equipos.");
        }
        bool changed=push || run!=lastRun || move!=lastSentMove || choice!=lastSentChoice || Round!=lastSentRound || Story!=lastSentStory;
        if(now<sendAt && !changed && !action && !left && !east)return;
        lastRun=run;lastSentMove=move;lastSentChoice=choice;lastSentRound=Round;lastSentStory=Story;
        sendAt=now+1f/40f;seq++;
        if(Hosting){
            for(int p=1;p<4;p++)if(peers[p]!=null)Send(p,move);
        }else if(server!=null){pointer[0]=cursor;drawing[0]=held;choices[0]=choice;Send(0,move);}
        else if(now>=discoveryAt){
            discoveryAt=now+.45f;
            foreach(var target in discoveryTargets){
                try{Discover(3,token,target);}
                catch(SocketException e) when(directHost==null && (e.SocketErrorCode==SocketError.NetworkUnreachable || e.SocketErrorCode==SocketError.HostUnreachable || e.SocketErrorCode==SocketError.AddressNotAvailable || e.SocketErrorCode==SocketError.AccessDenied)){
                    // Other adapters may still reach the room.
                }
            }
        }
    }
    private void Send(int p,Vector2 move){
        using var buffer=new MemoryStream();
        using var w=new BinaryWriter(buffer);
        w.Write(Protocol);w.Write((byte)(Hosting?2:1));w.Write(Hosting?tokens[p]:token);w.Write(seq);w.Write(Code);
        if(Hosting){
            w.Write(TugNeedle);w.Write(TugTarget);
            w.Write((byte)p);w.Write((byte)Seats);w.Write((byte)Round);w.Write(TimeLeft);w.Write(Green);w.Write((byte)Story);w.Write(StoryTime);w.Write(VotesYes);w.Write(VotesNo);w.Write(Voted);
            w.Write(p==recipient && Trusted && Round==6?Route:(byte)0);
            w.Write(p==recipient && Trusted);
            w.Write((byte)((Paused?1:0)|(ReturningToTitle?2:0)|(p==recipient?4:0)));
            w.Write(pauseRevision);w.Write(Glass);w.Write(Towers);w.Write(Stage);w.Write(Supplies);w.Write(Meter);w.Write(Shapes);w.Write(Doors);w.Write(Progress);
            for(int i=0;i<Count;i++){
                w.Write((short)Mathf.RoundToInt(Pos[i].x*100));w.Write((short)Mathf.RoundToInt(Pos[i].y*100));
                w.Write(Life[i]);w.Write((byte)(Effect[i]|(Hostile[i]?128:0)));
            }
        }else{
            w.Write((byte)Round);w.Write((byte)Story);w.Write(pauseRevision);w.Write((sbyte)Math.Sign(move.x));w.Write((sbyte)Math.Sign(move.y));w.Write(localClicks);w.Write((short)Mathf.Clamp(pointer[0].x,-1000,2000));w.Write((short)Mathf.Clamp(pointer[0].y,-1000,2000));w.Write(drawing[0]);w.Write(lastRun);w.Write(choices[0]);
        }
        var packet=buffer.ToArray();
        socket.Send(packet,packet.Length,Hosting?peers[p]:server);
    }
    private void Simulate(float dt){
        if(Round==1)dt=Mathf.Min(dt,TimeLeft);
        TimeLeft-=dt;
        Green=Mathf.Repeat(Durations[1]-TimeLeft,5.6f)<3.2f;
        bool waiting=false,any=false;
        for(int i=0;i<Count;i++){
            if(Life[i]==0)continue;
            bool human=Human(i);
            ready[i]-=dt;effectEnd[i]-=dt;think[i]-=dt;
            if(effectEnd[i]<=0)Effect[i]=0;
            bool finished=Round==1?!human && Pos[i].y>=31:Round==6 && Pos[i].y>=8;
            if(Round==1 && finished){
                arrival.Walk(i,Pos[i].x,dt);
                Pos[i]=arrival.Positions[i];
            }
            if(finished)continue;
            var move=human?intent[i]:Vector2.up;
            bool attack=human?(pending[i]&1)!=0:Hostile[i] && ready[i]<=0;
            if(Round==4 && human){
                blockWait[i]-=dt;block[i]-=dt;
                if((pending[i]&2)!=0 && blockWait[i]<=0){block[i]=.85f;blockWait[i]=2.4f;}
            }
            if(Round==1){
                if(!human){
                    float light=Mathf.Repeat(Elapsed,5.6f);
                    move=Green && light>.12f+i%6*.07f && light<2.35f+i%8*.1f?Vector2.up:Vector2.zero;
                    if(!specialists[i] && !Green && UnityEngine.Random.value<dt*(.24f-.12f*Skill(i)))Life[i]--;
                }
                if(Green || (human && Pos[i].y>31)){
                    Pos[i]+=move*dt*(human?5.5f:4.2f+i%7*.19f);
                    Pos[i]=new Vector2(Mathf.Clamp(Pos[i].x,-8,8),Mathf.Clamp(Pos[i].y,-20,human?43.45f:31f));
                    if(human ? Pos[i].y>31 : Pos[i].y>=31){
                        movedRed[i]=false;
                        continue;
                    }
                }
                if(Green || move==Vector2.zero)movedRed[i]=false;
                else if(!movedRed[i] && Mathf.Repeat(Durations[1]-TimeLeft,5.6f)>3.42f){Life[i]--;movedRed[i]=true;}
                if(Life[i]==0){Effect[i]=3;}
            }else if(Round==4){
                if(human)move=ArenaView.GroundInput(move);
                else if(Hostile[i]){
                    int target=Nearest(i,30,true);
                    move=target<0?Vector2.zero:(ArenaView.BunkWaypoint(Pos[i],Pos[target])-Pos[i]).normalized;
                }else if(sharedFood && i==ally){
                    int friend=Array.FindIndex(Life,0,4,h=>h>0);
                    move=friend<0?Vector2.zero:(Pos[friend]+Vector2.right-Pos[i]).normalized;
                }else move=new Vector2(Mathf.Sin(TimeLeft*.55f+i),Mathf.Cos(i*2+TimeLeft*.45f));
                Pos[i]=ArenaView.MoveBetweenBunks(Pos[i],Pos[i]+move*dt*(human?4.6f:1.65f));
            }
            if(Life[i]>0 && attack && ready[i]<=0){
                int j=Nearest(i,Round==6?.15f:1.7f,false);
                if(j>=0){
                    Effect[i]=1;Effect[j]=2;effectEnd[i]=effectEnd[j]=.36f;
                    if(Round==1)Pos[j].y=Mathf.Max(-20,Pos[j].y-1.4f);
                    else if(Round==4){if(Human(j) && (block[j]>0 || sharedFood && ally>=0 && Life[ally]>0 && Vector2.Distance(Pos[j],Pos[ally])<1.8f && !Hostile[ally])){Life[i]--;continue;}Life[j]--;Pos[j]=ArenaView.MoveBetweenBunks(Pos[j],Pos[j]+(Pos[j]-Pos[i]).normalized);}
                    else Step(j,UnityEngine.Random.value<.5f);
                }
                ready[i]=human?.8f:2.5f+i%3;
            }
            if(Round==6){
                if(human){if((pending[i]&6)!=0)Step(i,(pending[i]&4)!=0);}
                else if(think[i]<=0){
                    Step(i,false);
                    think[i]=1.2f+UnityEngine.Random.value*2;
                }
            }
        }
        for(int i=0;i<4;i++)if(Human(i) && Life[i]>0){
            any=true;waiting|=Round==4 || (Round==1?Pos[i].y<31:Pos[i].y<8);
        }
        if(!any && !Array.Exists(Life,h=>h>0)){Begin(End);return;}
        if(Round==1){
            if(TimeLeft>0)return;
            for(int i=0;i<Count;i++)
                if(Human(i) ? Pos[i].y<=31 : Pos[i].y<31)Life[i]=0;
            Begin(Array.Exists(Life,h=>h>0)?2:End);
            return;
        }
        if(Round==4)waiting=true;
        if(!waiting && Round!=4)for(int i=0;i<Count;i++)if(Life[i]>0 && Pos[i].y<(Round==1?31:8)){waiting=true;break;}
        if(!waiting || TimeLeft<=0){
            if(Round!=4)for(int i=0;i<Count;i++)if(Pos[i].y<(Round==1?31:8))Life[i]=0;
            bool survived=Array.Exists(Life,h=>h>0);
            Begin(survived?Round+1:End);
        }
    }
    private int Nearest(int i,float range,bool pursue){
        int best=-1;float score=float.PositiveInfinity;
        for(int j=0;j<Count;j++){
            if(i==j || Life[j]==0 || Round==1 && Pos[j].y>=31 || Round==6 && (Pos[j].y>=8 || Pos[i].y==0))continue;
            if(Round==4 && (Human(i)?!Hostile[j]:Hostile[j]))continue;
            if(Round==4 && specialists[j] && Life[j]==1)continue;
            float d=Vector2.Distance(Pos[i],Pos[j]);
            if(d>range || pursue && Human(j) && d>4 && i!=nightLeader)continue;
            if(pursue && Human(j) && i==nightLeader && d<=4)nightLeader=-1;
            float cost=pursue && Human(j)?d-30:d;
            if(cost<score){score=cost;best=j;}
        }
        return best;
    }
    private void Step(int i,bool east){
        int row=(int)Pos[i].y;if(row>=8 || Life[i]==0)return;
        if(!Human(i))east=right[row] ^ (mistakeAt[i]==row);
        Glass[row]=(byte)(right[row]?2:1);
        if(east==right[row])Pos[i]=new Vector2(east?1:-1,row+1);
        else if(Human(i))Life[i]--;else Life[i]=0;
    }
}

