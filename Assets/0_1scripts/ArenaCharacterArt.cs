using UnityEngine;
using System.Collections.Generic;

internal enum CastSkin { Green_Unarmed, Green_Flashlight, Red_Unarmed, Red_Pistol, Red_Rifle, Black_Unarmed, Black_Knife }
internal enum CastMotion { Idle, Walk, Jump, Death, Pull, Run, Push, Attack, Hurt, Interact }

internal sealed class ArenaCharacterArt
{
    private const int Width=40, Height=44;
    private static readonly int[] Lengths={5,8,6,7,6};
    private static readonly Color32[] HairColors = {
        new Color32(28,14,6,255), new Color32(119,71,43,255), new Color32(237,202,120,255),
        new Color32(164,74,47,255), new Color32(154,156,164,255), new Color32(83,55,75,255),
        new Color32(72,75,86,255)
    };
    private readonly Dictionary<(CastSkin,int),Sprite[][]> strips = new Dictionary<(CastSkin,int),Sprite[][]>();
    private readonly Dictionary<CastSkin,Texture2D> baseAtlases=new Dictionary<CastSkin,Texture2D>();
    private readonly List<Texture2D> coloredAtlases = new List<Texture2D>();
    private readonly Dictionary<Texture2D,Texture2D> enemyAtlases=new Dictionary<Texture2D,Texture2D>();
    private readonly Dictionary<Sprite,Sprite> enemyFrames=new Dictionary<Sprite,Sprite>();
    private Texture2D badgeAtlas;
    private readonly Dictionary<int,Sprite> badges = new Dictionary<int,Sprite>();
    private readonly Texture2D shadowTexture;
    public Sprite Shadow { get; }
    private readonly Sprite[] pools=new Sprite[4];
    private readonly Sprite[] spray=new Sprite[9];
    public Sprite Splash(int frame)
    {
        if(spray[frame]!=null)return spray[frame];
        const int size=40;
        float t=frame/8f;
        var pixels=new Color32[size*size];
        for(int i=0;i<12;i++){
            float vx=(i%2==0?1:-1)*(6+i*1.1f);
            float vy=9+(i*7)%20;
            int x=20+Mathf.RoundToInt(vx*t);
            int y=Mathf.RoundToInt(17+vy*t-40*t*t);
            if(y<1)continue;
            int at=y*size+x;
            pixels[at]=new Color32(159,12,31,255);
            if(frame<5 && i%3!=0)pixels[at+size]=new Color32(226,42,48,255);
        }
        var tex=new Texture2D(size,size,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
        tex.SetPixels32(pixels);tex.Apply(false,true);
        return spray[frame]=Sprite.Create(tex,new Rect(0,0,size,size),new Vector2(.5f,0),12,0,SpriteMeshType.FullRect);
    }
    public Sprite Pool(int id)
    {
        int variant=id%pools.Length;
        if(pools[variant]!=null)return pools[variant];
        const int size=48;
        var pixels=new Color32[size*size];
        var random=new System.Random(721+variant);
        for(int y=0;y<size;y++)
        for(int x=0;x<size;x++){
            float u=x-23.5f,v=y-23.5f,a=Mathf.Atan2(v,u);
            float radius=15+2*Mathf.Sin(3*a+variant)+1.4f*Mathf.Cos(5*a-variant)+Mathf.Sin(9*a);
            float edge=radius-Mathf.Sqrt(u*u+v*v);
            if(edge>0)pixels[y*size+x]=edge<1.3f?new Color32(84,10,24,235):
                edge<3 && v>3 && u<4?new Color32(221,52,55,245):
                edge>6?new Color32(116,8,26,248):new Color32(166,17,34,246);
        }
        for(int i=0;i<17;i++){
            float a=(float)random.NextDouble()*6.283f;
            int r=random.Next(17,23);
            int at=24+(int)(r*Mathf.Cos(a))+size*(24+(int)(r*Mathf.Sin(a)));
            pixels[at]=new Color32(142,12,28,245);
            if(i%3==0)pixels[at+1]=pixels[at+size]=pixels[at];
        }
        var tex=new Texture2D(size,size,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        tex.SetPixels32(pixels);tex.Apply(false,true);
        return pools[variant]=Sprite.Create(tex,new Rect(0,0,size,size),Vector2.one*.5f,16,0,SpriteMeshType.FullRect);
    }

    public ArenaCharacterArt()
    {
        shadowTexture=new Texture2D(22,16,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
        var pixels=new Color32[22*16];
        for(int y=0;y<16;y++)
            for(int x=0;x<22;x++)
                if(Mathf.Pow((x-10.5f)/10f,2)+Mathf.Pow((y-7.5f)/7f,2)<1)
                    pixels[y*22+x]=new Color32(14,19,29,(byte)(125*Mathf.Clamp01(1-Mathf.Pow((x-10.5f)/10f,2)-Mathf.Pow((y-7.5f)/7f,2))));
        shadowTexture.SetPixels32(pixels); shadowTexture.Apply(false,true);
        Shadow=Sprite.Create(shadowTexture,new Rect(0,0,22,16),new Vector2(.5f,.5f),22);
    }

    public Sprite Frame(CastSkin skin,CastMotion motion,int view,int frame,int participant=0,int human=0,bool hostile=false)
    {
        var sprite=CostumeFrame(skin,motion,view,frame,participant,human);
        bool guard=skin==CastSkin.Red_Unarmed || skin==CastSkin.Red_Pistol || skin==CastSkin.Red_Rifle;
        bool player=human>0 && !guard;
        if(!player && !guard && !hostile) return sprite;
        if(enemyFrames.TryGetValue(sprite,out var outlined)) return outlined;
        var original=sprite.texture;
        if(!enemyAtlases.TryGetValue(original,out var atlas)){
            var input=original.GetPixels32();
            var output=(Color32[])input.Clone();
            int w=original.width;
            for(int y=0;y<original.height;y++)
            for(int x=0;x<w;x++){
                int i=y*w+x;
                if(input[i].a!=0) continue;
                bool edge=(x%Width>0 && input[i-1].a>127) || (x%Width<Width-1 && input[i+1].a>127)
                    || (y%Height>0 && input[i-w].a>127) || (y%Height<Height-1 && input[i+w].a>127);
                if(edge) output[i]=player?new Color32(67,255,128,255):new Color32(255,48,61,255);
            }
            atlas=new Texture2D(w,original.height,TextureFormat.RGBA32,false){
                name=original.name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp
            };
            atlas.SetPixels32(output);atlas.Apply(false,true);
            enemyAtlases.Add(original,atlas);
        }
        var rect=sprite.rect;
        outlined=Sprite.Create(atlas,rect,new Vector2(sprite.pivot.x/rect.width,sprite.pivot.y/rect.height),sprite.pixelsPerUnit,0,SpriteMeshType.FullRect);
        outlined.name=sprite.name;
        enemyFrames.Add(sprite,outlined);
        return outlined;
    }

    private Sprite CostumeFrame(CastSkin skin,CastMotion motion,int view,int frame,int participant,int human)
    {
        int hair = participant > 0 && (skin == CastSkin.Green_Unarmed || skin == CastSkin.Green_Flashlight)
            ? human>0 && human%2==1 ? 2 : human>0 ? 3 : NpcHairIndex(participant) : 0;
        if(motion>=CastMotion.Run && skin==CastSkin.Green_Unarmed)
            return ActionFrame(motion,view,Mathf.Clamp(frame,0,5),hair);
        if(!strips.TryGetValue((skin,hair),out var rows))
        {
            var texture=ArticulatedAtlas(skin);
            if (hair != 0) texture = RecolorHair(texture, skin, HairColors[hair],human==1);
            rows=new Sprite[texture.height/Height][];
            strips.Add((skin,hair),rows);
            for(int r=0;r<rows.Length;r++)
            {
                rows[r]=new Sprite[Lengths[r/4]];
                for(int i=0;i<rows[r].Length;i++)
                {
                    var rect=new Rect(i*Width,texture.height-(r+1)*Height,Width,Height);
                    var sprite=Sprite.Create(texture,rect,new Vector2(.5f,9f/Height),12f,0,SpriteMeshType.FullRect);
                    sprite.name=$"{skin}_{(CastMotion)(r/4)}_{r%4}_{i}";
                    rows[r][i]=sprite;
                }
            }
        }
        var strip=rows[motion==CastMotion.Pull?16:(int)motion*4+view];
        return strip[Mathf.Clamp(frame,0,strip.Length-1)];
    }

    private Texture2D ArticulatedAtlas(CastSkin skin)
    {
        if(baseAtlases.TryGetValue(skin,out var atlas))return atlas;
        var source=Resources.Load<Texture2D>("Characters/Cast/"+skin);
        var original=source.GetPixels32();
        FinishCostumeFrames(original,source.width,source.height,skin);
        var posed=(Color32[])original.Clone();
        // Work in frame-local pixels, keeping the planted foot and the outline of each weapon.
        for(int row=0;row<16;row++)
        for(int frame=0;frame<Lengths[row/4];frame++){
            int left=frame*Width, bottom=source.height-(row+1)*Height;
            float t=frame/(float)(Lengths[row/4]-1);
            float wave=Mathf.Sin(t*Mathf.PI*2);
            for(int y=5;y<38;y++)
            for(int x=0;x<Width;x++){
                int sx=x,sy=y;
                bool leftLeg=x<20;
                if(row<4 && y>=20) sy-=frame==2?1:0;
                else if(row>=4 && row<8 && y<=16){
                    float stride=wave*(leftLeg?1:-1)*Mathf.Clamp01((17-y)/7f);
                    sx-=Mathf.RoundToInt(2.2f*stride);
                    sy-=Mathf.RoundToInt(Mathf.Max(0,stride)*2);
                }else if(row>=8 && row<12 && y<17){
                    float tuck=Mathf.Sin(t*Mathf.PI)*Mathf.Clamp01((18-y)/6f);
                    sx+=Mathf.RoundToInt((leftLeg?-1:1)*1.6f*tuck);
                    sy-=Mathf.RoundToInt(tuck*2.3f);
                }else if(row>=12 && frame>0 && frame<4){
                    float fold=Mathf.Sin(t*Mathf.PI);
                    if(y<17)sx-=Mathf.RoundToInt((leftLeg?-1:1)*fold*2);
                    else {sy+=Mathf.RoundToInt(2*fold);sx+=Mathf.RoundToInt((y-16)*.10f*fold);}
                }
                posed[(bottom+y)*source.width+left+x]=sx<0 || sx>=Width || sy<0 || sy>=Height?
                    default:original[(bottom+sy)*source.width+left+sx];
            }
        }
        atlas=new Texture2D(source.width,source.height,TextureFormat.RGBA32,false){
            name=source.name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp
        };
        ShadeCostumes(posed,source.width,source.height);
        atlas.SetPixels32(posed);atlas.Apply(false,false);baseAtlases.Add(skin,atlas);
        return atlas;
    }

    private static bool HairPixel(Color32 p) => p.a>0 && p.r>0 && p.r<=65 && p.r>p.g && p.g>=p.b && p.b<=21;

    private static void FinishCostumeFrames(Color32[] pixels,int stride,int height,CastSkin skin)
    {
        bool contestant=skin==CastSkin.Green_Unarmed || skin==CastSkin.Green_Flashlight;
        bool vip=skin==CastSkin.Black_Unarmed || skin==CastSkin.Black_Knife;
        var exterior=new bool[Width*Height];
        var queue=new int[Width*Height];
        for(int row=0;row<height/Height;row++)
        for(int frame=0;frame<Lengths[row/4];frame++){
            int origin=(height-(row+1)*Height)*stride+frame*Width;
            if(contestant){
                if(row>=16 || row%4<2) continue;
                // The rear views contain front-facing pupils in the middle of the hair.
                // Follow the painted hair on each scanline as the head moves.
                for(int y=0;y<Height;y++){
                    int line=origin+y*stride,first=Width,last=-1;
                    for(int x=0;x<Width;x++) if(HairPixel(pixels[line+x])){
                        first=Mathf.Min(first,x);last=x;
                    }
                    for(int x=first;x<=last;x++){
                        var p=pixels[line+x];
                        if(!HairPixel(p) && !(x>first && x<last && p.a!=0 && p.r+p.g+p.b==0)) continue;
                        float across=(x-first)/(float)Mathf.Max(1,last-first);
                        pixels[line+x]=across>.77f ? new Color32(17,6,0,255) :
                            across>.14f && across<.42f ? new Color32(43,25,10,255) : new Color32(28,14,6,255);
                    }
                }
                continue;
            }
            // The supplied masks and black coats contain transparent interior islands.
            // Flood from the frame border to preserve the outer silhouette and open space.
            System.Array.Clear(exterior,0,exterior.Length);
            int read=0,end=0;
            void Visit(int x,int y){
                int j=y*Width+x;
                if(exterior[j] || pixels[origin+y*stride+x].a!=0) return;
                exterior[j]=true;
                queue[end++]=j;
            }
            for(int x=0;x<Width;x++){Visit(x,0);Visit(x,Height-1);}
            for(int y=1;y<Height-1;y++){Visit(0,y);Visit(Width-1,y);}
            while(read<end){
                int j=queue[read++],x=j%Width,y=j/Width;
                if(x>0)Visit(x-1,y); if(x+1<Width)Visit(x+1,y);
                if(y>0)Visit(x,y-1); if(y+1<Height)Visit(x,y+1);
            }
            for(int y=0;y<Height;y++)
            for(int x=0;x<Width;x++){
                int i=origin+y*stride+x;
                var p=pixels[i];
                if(p.a==0 && !exterior[y*Width+x])
                    pixels[i]=vip?new Color32(28,33,43,255):new Color32(25,26,36,255);
                else if(vip && p.a>0 && p.r==p.g && p.g==p.b && p.r>0 && p.r<64)
                    pixels[i]=new Color32((byte)(16+p.r),(byte)(20+p.r),(byte)(28+p.r),p.a);
            }
            if(row%4>=2 && (row<12 || frame<2))
                ShadeRearHood(pixels,origin,stride,vip);
        }
    }

    private static void ShadeRearHood(Color32[] pixels,int origin,int stride,bool vip)
    {
        // Locate the crown for this pose. The custom rear frames reuse a front mask.
        int top=Height-1;
        while(top>10 && pixels[origin+top*stride+Width/2].a==0) top--;
        for(int depth=1;depth<=9 && top-depth>=0;depth++){
            int line=origin+(top-depth)*stride, left=Width/2, right=left;
            while(left>0 && pixels[line+left-1].a!=0) left--;
            while(right+1<Width && pixels[line+right+1].a!=0) right++;
            if(right-left<4 || right-left>16) continue;
            for(int x=left+1;x<right;x++){
                int edge=x-left;
                bool light=edge<=2 && depth<7;
                bool fold=x==right-2 || depth>=8 && edge<4;
                pixels[line+x]=vip
                    ? (light?new Color32(52,61,75,255):fold?new Color32(24,29,39,255):new Color32(37,44,56,255))
                    : (light?new Color32(215,52,70,255):fold?new Color32(119,30,51,255):new Color32(178,46,65,255));
            }
        }
    }

    private static void ShadeCostumes(Color32[] pixels,int width,int height)
    {
        // Read the original neighbours so a highlight cannot propagate along a sleeve.
        var stencil=(Color32[])pixels.Clone();
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++){
            int i=y*width+x;
            Color32 p=stencil[i];
            if(p.a==0) continue;
            Color32 left=x%Width==0 ? default : stencil[i-1];
            Color32 above=y%Height==Height-1 || y+1==height ? default : stencil[i+width];
            bool litEdge=above.a==0 || left.a==0;
            if(p.r==0 && p.g==0 && p.b==0){
                pixels[i]=litEdge ? new Color32(46,52,60,p.a) : new Color32(15,20,29,p.a);
                continue;
            }
            // Pick fabric by pigment so folds follow the moving limbs in every pose.
            bool tracksuit=p.r<30 && p.g>45 && p.g>p.b && p.b>p.r*2;
            bool redFabric=p.r>85 && p.g<p.r/4 && p.b<p.r/3;
            if(!tracksuit && !redFabric) continue;
            bool ridge=litEdge || above.r+above.g+above.b<35 || left.r+left.g+left.b<35;
            if(tracksuit)
                pixels[i]=ridge ? new Color32(49,(byte)Mathf.Min(255,p.g+45),(byte)Mathf.Min(255,p.b+41),p.a)
                                : new Color32(13,(byte)(p.g+9),(byte)(p.b+13),p.a);
            else
                pixels[i]=new Color32((byte)Mathf.Min(235,p.r+(ridge?18:0)),(byte)(ridge?57:28),(byte)(ridge?72:47),p.a);
        }
    }

    private readonly Dictionary<(CastMotion,int,int),Sprite[]> actions=new Dictionary<(CastMotion,int,int),Sprite[]>();
    private Sprite ActionFrame(CastMotion motion,int view,int frame,int hair)
    {
        var key=(motion,view,hair);
        if(actions.TryGetValue(key,out var result)) return result[frame];
        var source=ArticulatedAtlas(CastSkin.Green_Unarmed);
        var sheet=new Texture2D(Width*6,Height,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
        for(int k=0;k<6;k++){
            int row=motion==CastMotion.Run?4+view:view;
            int column=motion==CastMotion.Run?k*8/6:0;
            var pose=source.GetPixels(column*Width,source.height-(row+1)*Height,Width,Height);
            var output=new Color[Width*Height];
            float beat=Mathf.Sin((k+.5f)/6f*Mathf.PI);
            for(int pass=0;pass<2;pass++)
            for(int y=0;y<Height;y++)
            for(int x=0;x<Width;x++){
                Color p=pose[y*Width+x];
                if(p.a<.01f)continue;
                bool arm=y>=14 && y<=21 && (x<=16 || x>=25);
                if(arm!=(pass==1))continue;
                int dx=0,dy=0;
                if(arm){
                    float reach=Mathf.Clamp01((22-y)/7f)*beat;
                    dx=Mathf.RoundToInt(reach*(motion==CastMotion.Attack?8:motion==CastMotion.Push?6:motion==CastMotion.Hurt?-3:3));
                    dy=Mathf.RoundToInt(reach*(motion==CastMotion.Interact?-4:motion==CastMotion.Run?(x<20?-3:3):4));
                }else if(y>14){
                    dx=Mathf.RoundToInt(beat*(motion==CastMotion.Hurt?-3:1));
                    dy=motion==CastMotion.Interact?-Mathf.RoundToInt(beat*2):0;
                }
                int xx=x+dx,yy=y+dy;
                if(xx>=0 && xx<Width && yy>=0 && yy<Height)output[yy*Width+xx]=p;
            }
            sheet.SetPixels(k*Width,0,Width,Height,output);
        }
        sheet.Apply(false,false);
        Texture2D atlas=sheet;
        if(hair!=0){atlas=RecolorHair(sheet,CastSkin.Green_Unarmed,HairColors[hair]);Object.Destroy(sheet);}
        else coloredAtlases.Add(sheet);
        result=new Sprite[6];
        for(int k=0;k<6;k++){
            result[k]=Sprite.Create(atlas,new Rect(k*Width,0,Width,Height),new Vector2(.5f,9f/Height),12,0,SpriteMeshType.FullRect);
            result[k].name=$"Green_{motion}_{view}_{k}";
        }
        actions.Add(key,result);return result[frame];
    }

    private static readonly int[] NpcHair = {0,4,1,6,5};
    private static int NpcHairIndex(int number) => NpcHair[number % NpcHair.Length];

    private Texture2D RecolorHair(Texture2D source, CastSkin skin, Color32 tone,bool playerOne=false)
    {
        var pixels = source.GetPixels32();
        var dark = Color32.Lerp(tone, new Color32(32,22,23,255), .44f);
        var light = Color32.Lerp(tone, new Color32(255,225,184,255), .33f);
        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 p = pixels[i];
            if (p.a == 0) continue;
            if(playerOne && skin==CastSkin.Green_Flashlight){
                // Match J1's face, ears and hands to his unarmed sheet, including the shaded frames.
                switch(p.r<<16 | p.g<<8 | p.b){
                    case 0xc68642: case 0xc78641: case 0xc98843: case 0xcc8a44: case 0xcf8943:
                        pixels[i]=new Color32(255,205,148,p.a);continue;
                    case 0xa67037: case 0xae753a: case 0xad7237: case 0xb67a3d:
                    case 0xa68758: case 0xa58758:
                        pixels[i]=new Color32(229,185,132,p.a);continue;
                }
            }
            // Exact paints from the two supplied sheets. Keep the black outlines and pupils.
            switch (p.r << 16 | p.g << 8 | p.b)
            {
                case 0x130801: case 0x1c0e06: pixels[i] = tone; break;
                case 0x180a01: if (skin == CastSkin.Green_Flashlight) pixels[i] = tone; break;
                case 0x0a0000: case 0x0c0100: case 0x0e0300: case 0x110600:
                case 0x150800: case 0x170901: pixels[i] = dark; break;
                case 0x2b190a: pixels[i] = Color32.Lerp(tone,light,.5f); break;
                case 0x3f2714: pixels[i] = light; break;
            }
        }
        var texture = new Texture2D(source.width,source.height,TextureFormat.RGBA32,false) {
            name = source.name + "_Hair_" + tone.r, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false,false);
        coloredAtlases.Add(texture);
        return texture;
    }

    // One shared pixel-art atlas keeps the three-digit badges crisp, including when an actor turns.
    public Sprite NumberBadge(int number,int human)
    {
        const int w = 15, h = 9, columns = 10;
        int tile=human>0?100+human:number;
        if (badges.TryGetValue(tile,out var badge)) return badge;
        if (badgeAtlas == null)
        {
            int[] digits = { 0b111101101101111,0b010110010010111,0b111001111100111,0b111001111001111,
                0b101101111001001,0b111100111001111,0b111100111101111,0b111001010010010,0b111101111101111,0b111101111001111 };
            badgeAtlas = new Texture2D(w*columns,h*11,TextureFormat.RGBA32,false) {
                name="Dorsales", filterMode=FilterMode.Point, wrapMode=TextureWrapMode.Clamp
            };
            var ink = new Color32[badgeAtlas.width*badgeAtlas.height];
            for (int n=0; n<105; n++)
            for (int y=0; y<h; y++)
            for (int x=0; x<w; x++)
            {
                if ((x==0 || x==w-1) && (y==0 || y==h-1)) continue;
                Color32 color = new Color32(19,43,43,248);
                if(n>100 && (y==0 || y==h-1 || x==0 || x==w-1))
                    color=n==101?new Color32(250,203,83,255):new Color32(249,109,65,255);
                int display=n>100?n-100:n;
                int col=x-2, row=y-2;
                if (col>=0 && col<11 && col%4<3 && row>=0 && row<5)
                {
                    int digit = col<3 ? display/100 : col<7 ? display/10%10 : display%10;
                    if ((digits[digit] & (1 << (14-row*3-col%4))) != 0) color = new Color32(255,247,219,255);
                }
                ink[(n/columns*h+h-1-y)*badgeAtlas.width+n%columns*w+x]=color;
            }
            badgeAtlas.SetPixels32(ink);
            badgeAtlas.Apply(false,true);
        }
        badge = Sprite.Create(badgeAtlas,new Rect(tile%columns*w,tile/columns*h,w,h),new Vector2(.5f,.5f),15f,0,SpriteMeshType.FullRect);
        badge.name = number.ToString("000");
        badges.Add(tile,badge);
        return badge;
    }

    public void Dispose()
    {
        foreach(var pool in pools)if(pool!=null){Object.Destroy(pool.texture);Object.Destroy(pool);}
        foreach(var drop in spray)if(drop!=null){Object.Destroy(drop.texture);Object.Destroy(drop);}
        foreach(var sprite in enemyFrames.Values) Object.Destroy(sprite);
        foreach(var texture in enemyAtlases.Values) Object.Destroy(texture);
        foreach(var rows in strips.Values)
            foreach(var strip in rows)
                foreach(var sprite in strip) Object.Destroy(sprite);
        foreach(var sequence in actions.Values)foreach(var sprite in sequence)Object.Destroy(sprite);
        foreach(var texture in baseAtlases.Values)Object.Destroy(texture);
        foreach (var texture in coloredAtlases) Object.Destroy(texture);
        foreach (var badge in badges.Values) Object.Destroy(badge);
        if (badgeAtlas != null) Object.Destroy(badgeAtlas);
        Object.Destroy(Shadow); Object.Destroy(shadowTexture);
    }
}

internal sealed class ArenaCharacterPose
{
    private const float BadgeHeight=2.62f;
    internal static readonly Vector3 RoleAnchor=Vector3.up*(BadgeHeight+.38f);
    private SpriteRenderer image;
    private Transform shadow;
    private ContestantAnimator clock;
    private Vector3 previous;
    private Vector2 facing=new Vector2(.7f,-.7f);
    private float stride, idleOffset, deathStarted=float.NegativeInfinity;
    public readonly CastSkin Skin;
    public readonly int Participant, Human;
    private SpriteRenderer badge;
    public ArenaCharacterPose(CastSkin skin=CastSkin.Green_Unarmed,int participant=0,int human=0){Skin=skin; Participant=participant; Human=human;}

    public void Draw(Transform actor,Vector3 feet,float floor,bool alive,bool moving,float yaw,
        ArenaCharacterArt art,float jump=-1,bool hostile=false,bool track=false)
    {
        if(image==null)
        {
            image=actor.GetComponent<SpriteRenderer>();
            if(Participant>0)clock=actor.gameObject.AddComponent<ContestantAnimator>();
            previous=feet;
            idleOffset=Mathf.Repeat(feet.x*1.3f+feet.z*2.7f,5f);
            shadow=new GameObject("Sombra de contacto").transform;
            shadow.SetParent(actor,false);
            shadow.gameObject.AddComponent<SpriteRenderer>().sprite=art.Shadow;
            if (Participant > 0)
            {
                badge = new GameObject("Dorsal").AddComponent<SpriteRenderer>();
                badge.transform.SetParent(actor,false);
                badge.transform.localPosition = new Vector3(0,BadgeHeight,-.025f);
                badge.transform.localScale = Vector3.one;
                badge.sprite = art.NumberBadge(Participant,Human);
            }
        }
        Vector2 delta=new Vector2(feet.x-previous.x,feet.z-previous.z);
        previous=feet;
        float distance=delta.magnitude;
        bool stepping=alive && moving && distance>.0001f && distance<2.5f;
        if(stepping)
        {
            Vector2 travel=delta/distance;
            facing=new Vector2(Vector2.Dot(travel,ArenaView.Right),Vector2.Dot(travel,ArenaView.Forward));
            stride+=distance*4.5f;
        }
        int view=facing.y>.70f?3:facing.y>.12f?2:Mathf.Abs(facing.x)>.45f?1:0;
        var motion=CastMotion.Idle;
        int frame=Mathf.FloorToInt(Time.time*6+idleOffset)%5;
        if(!alive)
        {
            if(float.IsNegativeInfinity(deathStarted)) deathStarted=Time.time;
            motion=CastMotion.Death; frame=Mathf.FloorToInt((Time.time-deathStarted)*11);
        }
        else
        {
            deathStarted=float.NegativeInfinity;
            if(jump>=0){motion=CastMotion.Jump;frame=Mathf.FloorToInt(jump*6);}
            else if(stepping){motion=CastMotion.Walk;frame=Mathf.FloorToInt(stride)%8;}
        }
        if(clock!=null){
            float cycle=clock.Sample(motion,stepping?Mathf.Clamp(distance/Mathf.Max(.001f,Time.deltaTime)*.4f,.7f,2.5f):1);
            if(motion==CastMotion.Idle)frame=Mathf.FloorToInt(cycle*5+idleOffset)%5;
            if(motion==CastMotion.Walk)frame=Mathf.FloorToInt(cycle*8)%8;
        }
        image.sprite=art.Frame(Skin,motion,view,frame,Participant,Human,hostile);
        if (badge != null) badge.enabled = alive;
        image.flipX=facing.x<-.08f;
        image.spriteSortPoint=SpriteSortPoint.Pivot;
        image.sortingOrder=0;
        image.color=Color.white;
        actor.SetPositionAndRotation(feet,Quaternion.AngleAxis(yaw,Vector3.up)*ArenaView.Rotation);
        float flight=Mathf.Clamp01(feet.y-floor);
        shadow.SetPositionAndRotation(new Vector3(feet.x,floor+.014f,feet.z),Quaternion.Euler(90,ArenaView.Yaw,0));
        shadow.localScale=new Vector3(1.1f,.68f,1f)*(1-.25f*flight);
        if(track && !alive)DrawTrackFall(actor,feet,art);
        else if(pool!=null){
            pool.gameObject.SetActive(false);
            if(splash!=null)splash.enabled=false;
            shadow.gameObject.SetActive(true);
        }
    }

    private Transform pool;
    private SpriteRenderer splash;
    public bool FallenOnTrack=>pool!=null && pool.gameObject.activeSelf;
    private void DrawTrackFall(Transform actor,Vector3 feet,ArenaCharacterArt art)
    {
        float age=Time.time-deathStarted;
        if(pool==null){
            var stain=new GameObject("Charco",typeof(SpriteRenderer));
            pool=stain.transform;
            pool.SetParent(actor,false);
            var renderer=stain.GetComponent<SpriteRenderer>();
            renderer.sprite=art.Pool(Participant);
            renderer.sortingOrder=-2;
        }
        pool.gameObject.SetActive(true);
        int frame=Mathf.FloorToInt(age*22);
        if(frame>=0 && frame<9){
            if(splash==null){
                splash=new GameObject("Salpicadura").AddComponent<SpriteRenderer>();
                splash.transform.SetParent(actor,false);
                splash.sortingOrder=1;
                splash.flipX=Participant%2==0;
            }
            splash.enabled=true;
            splash.sprite=art.Splash(frame);
        }else if(splash!=null)splash.enabled=false;
        // Move toward the camera along its sight line so the floor cannot clip the fallen sprite.
        float fall=Mathf.SmoothStep(0,1,age/.52f);
        actor.position=feet-ArenaView.Rotation*Vector3.forward*(1.25f*fall);
        image.color=Color.Lerp(Color.white,new Color(1,.28f,.29f),Mathf.Clamp01(1-age/.16f));
        shadow.gameObject.SetActive(false);
        pool.SetPositionAndRotation(feet+Vector3.up*.012f,Quaternion.Euler(90,ArenaView.Yaw+(Participant%7-3)*9,0));
        float spread=Mathf.Clamp01((age-.13f)/1.15f);
        float scale=.08f+.98f*(1-Mathf.Pow(1-spread,3));
        pool.localScale=new Vector3(1.18f,.84f,1)*scale;
    }
}
