using UnityEngine;

public sealed partial class CampaignStage25D
{
    private Material bankGlass;
    private LineRenderer swingRope;
    internal bool Towers;
    private readonly Transform[] roofs=new Transform[3], prizes=new Transform[PixelSurvivalGame.FinalStock.Length];
    private int ropeParticipants;
    private float swingSpan=9.7f;
    private Transform exitLeft, exitRight;

    private void BuildWinnerExit()
    {
        sceneCamera.backgroundColor=new Color(.055f,.09f,.14f);
        Box("Galería de salida",new Vector3(0,-.22f,0),new Vector3(11,.44f,17),floorMat);
        Box("Alfombra",new Vector3(0,.02f,0),new Vector3(3.6f,.04f,15),terracotta);
        for(int side=-1;side<=1;side+=2)
        {
            Box("Borde de la alfombra",new Vector3(side*1.82f,.04f,0),new Vector3(.09f,.04f,15),goldMat);
            Box("Jamba de salida",new Vector3(side*2.12f,2.15f,3),new Vector3(.42f,4.3f,.55f),goldMat);
            for(int i=0;i<4;i++)
            {
                float z=-5+i*3;
                Cylinder("Pedestal",new Vector3(side*3.5f,.82f,z),.30f,1.64f,wallMat);
                Sphere("Luz de la galería",new Vector3(side*3.5f,1.75f,z),.45f,goldMat);
            }
        }
        Box("Dintel",new Vector3(0,4.28f,3),new Vector3(4.66f,.32f,.56f),goldMat);
        exitLeft=Box("Hoja izquierda",new Vector3(-1,2,3),new Vector3(2,4,.25f),blueMat).transform;
        exitRight=Box("Hoja derecha",new Vector3(1,2,3),new Vector3(2,4,.25f),blueMat).transform;
        actors.Add(Actor(false));
        actors.Add(Actor(true));
        Box("Calzada de salida",new Vector3(4,-.21f,-6.8f),new Vector3(28,.38f,4.6f),wallMat);
        van=Vehicle("LimoBlack");
    }

    public void ShowWinners(float seconds,int winner,int humans)
    {
        float open=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,3.1f,seconds));
        float walk=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.4f,7.6f,seconds));
        float leave=Mathf.SmoothStep(0,1,Mathf.InverseLerp(8.2f,12f,seconds));
        van.transform.position=new Vector3(1+13*leave,.06f,-5.9f);
        exitLeft.localPosition=new Vector3(-1-2*open,2,3);
        exitRight.localPosition=new Vector3(1+2*open,2,3);
        float z=Mathf.Lerp(4.6f,-5.6f,walk);
        var passenger=actors[0];
        if(!poses.ContainsKey(passenger) && winner>=0){
            int number=winner<2?winner+1:winner+humans-1;
            passenger.name=$"Participante {number:000}";
            poses.Add(passenger,new ArenaCharacterPose(CastSkin.Green_Unarmed,number,winner<2?winner+1:0));
        }
        PlaceActor(passenger,new Vector3(0,.055f,z),false,walk>0,0,winner>=0 && walk<1);
        PlaceActor(actors[1],new Vector3(1.25f,.055f,Mathf.Max(-4.2f,z+.45f)),true,walk>0 && z> -4.65f,0);
        float zoom=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.8f,7.5f,seconds));
        AimCamera(new Vector3(.7f*zoom+leave*6,1.45f,Mathf.Lerp(1.5f,z,zoom)),false,
            Mathf.Lerp(7.8f,Mathf.Max(4.6f,6f/sceneCamera.aspect),zoom));
    }

    private void BuildWelcome()
    {
        var bank=new GameObject("Alcancía suspendida").transform;
        bank.SetParent(stageRoot,false);
        bank.localPosition=new Vector3(0,4.5f,4.8f);
        bank.localRotation=Quaternion.Euler(0,92,0);
        if(bankGlass==null) bankGlass=MakeGlassMaterial(new Color(.81f,.95f,1f,.23f));
        var body=Sphere("Vientre de cristal",Vector3.zero,1,bankGlass,bank);
        body.transform.localScale=new Vector3(4.2f,2.55f,2.5f);
        for(int side=-1;side<=1;side+=2)
        {
            Cylinder("Cable de suspensión",new Vector3(side*1.15f,2.65f,0),.035f,3.5f,goldMat,bank);
            var ear=Sphere("Oreja",new Vector3(1.13f,1f,side*.55f),.58f,goldMat,bank);
            ear.transform.localScale=new Vector3(.42f,.82f,.3f);
            Sphere("Ojo",new Vector3(1.58f,.40f,side*.76f),.17f,darkMat,bank);
            for(int leg=-1;leg<=1;leg+=2)
                Cylinder("Pata",new Vector3(leg*1.08f,-.96f,side*.56f),.20f,.5f,goldMat,bank);
        }
        var nose=Sphere("Hocico",new Vector3(1.97f,.04f,0),1,goldMat,bank);
        nose.transform.localScale=new Vector3(.58f,.69f,1.07f);
        for(int side=-1;side<=1;side+=2)
            Sphere("Orificio",new Vector3(2.23f,.08f,side*.21f),.12f,darkMat,bank);
        Box("Ranura",new Vector3(0,1.27f,0),new Vector3(.84f,.06f,.16f),darkMat,bank);
        for(int i=0;i<18;i++)
        {
            var bundle=new GameObject("Fajo de billetes").transform;
            bundle.SetParent(bank,false);
            bundle.localPosition=new Vector3((i%3-1)*.69f,-.67f+(i/6)*.23f,(i/3%2-.5f)*.63f);
            bundle.localRotation=Quaternion.Euler(0,(i*37)%25-12,0);
            Box("Billetes",Vector3.zero,new Vector3(.7f,.2f,.53f),grassMat,bundle);
            Box("Faja",Vector3.zero,new Vector3(.16f,.22f,.55f),goldMat,bundle);
        }
        for(int i=-1;i<=1;i++)
            SpriteActor(i==0?CastSkin.Red_Unarmed:CastSkin.Red_Pistol,new Vector3(i*3,.04f,7.2f),1.9f).transform.rotation=ArenaView.Rotation;
    }

    private void BuildSwingDeck()
    {
        ropeParticipants=0;
        sceneCamera.backgroundColor=new Color(.20f,.32f,.41f);
        Box("Pasarela continua",new Vector3(0,.48f,0),new Vector3(2*swingSpan+1,.84f,5.2f),greenMat);
        for(int side=-1;side<=1;side+=2)
        {
            Box("Viga dorada",new Vector3(0,.46f,side*2.56f),new Vector3(2*swingSpan+1,.22f,.12f),goldMat);
            for(int p=-1;p<=1;p++)
                Box("Pilar inferior",new Vector3(p*(swingSpan-.8f),-3.4f,side*1.8f),new Vector3(.42f,7,.42f),wallMat);
            var figure=new GameObject("Muñeca de la cuerda").AddComponent<SpriteRenderer>();
            figure.transform.SetParent(stageRoot,false);
            figure.transform.SetLocalPositionAndRotation(new Vector3(side*swingSpan,.91f,0),Quaternion.Euler(0,ArenaView.Yaw,0));
            if(dollFrames.Length>0) figure.sprite=dollFrames[0];
            figure.transform.localScale=Vector3.one*2.0f;
            figure.flipX=side>0;
        }
        for(int beam=-2;beam<=2;beam++){
            float x=beam*swingSpan*.43f;
            Box("Travesaño",new Vector3(x,-1,0),new Vector3(.3f,.33f,5.4f),woodMat);
            for(int side=-1;side<=1;side+=2){
                Box("Riostra",new Vector3(x,-2.05f,side*2),new Vector3(.21f,4.4f,.24f),blueMat).transform.rotation=Quaternion.Euler(0,0,side*34);
                Box("Marca de borde",new Vector3(x,.922f,side*2.28f),new Vector3(.95f,.024f,.15f),goldMat);
            }
        }
        swingRope=CreateRopeLine("Cuerda giratoria",.13f,new Color(.92f,.58f,.24f),goldMat);
        for(int i=0;i<rosterSlots;i++) actors.Add(Actor(false));
    }

    internal void ShowRopeRound(float phase,PixelSurvivalGame.RopeRider[] slots,int humans,bool[] players,bool[] bots,float[] outAt)
    {
        if(swingRope==null || slots==null) return;
        float angle=(phase-.83f)*2*Mathf.PI;
        // The central span sweeps the deck together, while the tips stay in the dolls' hands.
        for(int i=0;i<swingRope.positionCount;i++)
        {
            float u=i/(float)(swingRope.positionCount-1);
            float bow=Mathf.SmoothStep(0,1,Mathf.Min(u,1-u)*8f);
            swingRope.SetPosition(i,new Vector3(Mathf.Lerp(-swingSpan,swingSpan,u),2.64f-1.65f*Mathf.Cos(angle)*bow,1.65f*Mathf.Sin(angle)*bow));
        }
        if(phase==0 || ropeParticipants==0)
        {
            ropeParticipants=1;
            foreach(var rider in slots) ropeParticipants=Mathf.Max(ropeParticipants,1+rider.place);
        }

        for(int i=0;i<slots.Length;i++)
        {
            int place=slots[i].place;
            float x=(place%2==0?-1f:1f)*(place/2+.5f)*Mathf.Min(1.6f,(swingSpan-1.2f)/Mathf.Ceil(ropeParticipants*.5f));
            var feet=new Vector3(x,.94f+slots[i].height,0);
            PlaceActor(actors[i],feet,false,false,0,i<2?i<humans && players[i]:bots[i-2],showDead:Time.time-outAt[i]<.7f,jump:slots[i].jumped?Mathf.Clamp01(slots[i].jumpAge/PixelSurvivalGame.JumpDuration):-1);
            if(i<humans) actors[i].GetComponent<SpriteRenderer>().color=Color.white;
        }
    }

    private readonly Sprite[,] itemIcons=new Sprite[6,2];
    private Sprite ItemIcon(int item,bool outlined)
    {
        int variant=outlined?1:0;
        if(itemIcons[item,variant]!=null)return itemIcons[item,variant];
        string[] rows=((PixelSurvivalGame.FinalItem)item switch {
            PixelSurvivalGame.FinalItem.Fork=>"W..W..W/W..W..W/W..W..W/W..W..W/SW.W.WS/.SWWWS./..SWS../..SWS../..SWS../..SWS../..SWS../..SWS../..SSS..",
            PixelSurvivalGame.FinalItem.Knife=>"....W/...WW/..SWW/.SSWW/.SSWW/.SSWW/.SSWW/.SSWW/..GGG/..BNB/..BGB/..BNB/..BBB",
            PixelSurvivalGame.FinalItem.Glass=>"WWWWWWWWW/WCCCCCCCS/WS.....CS/.W....CS./.WCCCCCS./.WBBBBBS./..WBBBS../..WCCCS../...SWS.../...SWS.../.SSWWWSS./",
            PixelSurvivalGame.FinalItem.Shield=>"....G..../..GGWGG../GGWWWWWGG/GCBBCBBBG/GCBBCBBBG/GCCCCCCCG/GCBBCBBBG/GCBBCBBBG/.GBBCBBG./..GBCBG../...GGG.../....G....",
            _=>".GGG./GWWGG/GWGGG/.WGG./.WGG./.WGG./.WGG./.WGG./.GGG./.BNB./.BNB./.BNB./.GGG."
        }).TrimEnd('/').Split('/');
        const int w=14,h=18;
        var pixels=new Color32[w*h];
        for(int y=0;y<rows.Length;y++)for(int x=0;x<rows[y].Length;x++){
            int index=(h-3-y)*w+(w-rows[y].Length)/2+x;
            pixels[index]=rows[y][x] switch {
                'W'=>new Color32(255,255,240,255),'S'=>new Color32(157,182,211,255),
                'C'=>new Color32(98,235,248,255),'G'=>new Color32(255,189,63,255),
                'B'=>new Color32(50,104,180,255),'N'=>new Color32(31,37,63,255),_=>default
            };
        }
        // Expand just the opaque silhouette, leaving the corners transparent.
        for(int pass=0;pass<(outlined?2:1);pass++){
            var source=(Color32[])pixels.Clone();
            for(int y=1-pass;y<h-1+pass;y++)for(int x=1-pass;x<w-1+pass;x++){
                int i=y*w+x;
                if(source[i].a!=0)continue;
                if((x>0 && source[i-1].a!=0)||(x<w-1 && source[i+1].a!=0)||
                   (y>0 && source[i-w].a!=0)||(y<h-1 && source[i+w].a!=0))
                    pixels[i]=!outlined?new Color32(26,24,44,255):pass==0?new Color32(255,99,99,255):new Color32(167,22,54,255);
            }
        }
        var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        tex.SetPixels32(pixels);tex.Apply(false,true);
        return itemIcons[item,variant]=Sprite.Create(tex,new Rect(0,0,w,h),Vector2.one*.5f,15f,0,SpriteMeshType.FullRect);
    }

    private void ShowSupplies(float now,bool[] stock,byte mask)
    {
        if(Towers)for(int n=0;n<roofs.Length;n++){
            Vector2 c=PixelSurvivalGame.TowerCenter(n,now);
            roofs[n].position=new Vector3(c.x,0,c.y);
        }
        for(int n=0;n<prizes.Length;n++){
            bool available=stock!=null?stock[n]:(mask&(1<<n))!=0;
            prizes[n].gameObject.SetActive(available);
            if(!available)continue;
            Vector2 p=PixelSurvivalGame.SupplyPosition(n,Towers,now);
            float y=(Towers?PixelSurvivalGame.RoofHeight(n%3):0)+.68f+.065f*Mathf.Sin(now*3+n);
            prizes[n].SetPositionAndRotation(new Vector3(p.x,y,p.y),ArenaView.Rotation*Quaternion.Euler(0,0,12));
        }
    }

    private void ShowEquipment(GameObject actor,int item,float angle)
    {
        Transform hand=actor.transform.Find("Equipo");
        if(item==0){if(hand!=null)hand.gameObject.SetActive(false);return;}
        if(hand==null){
            hand=new GameObject("Equipo").transform;
            hand.SetParent(actor.transform,false);
            hand.localScale=Vector3.one*.86f;
            hand.gameObject.AddComponent<SpriteRenderer>().sortingOrder=1;
        }
        hand.gameObject.SetActive(true);
        hand.GetComponent<SpriteRenderer>().sprite=ItemIcon(item,false);
        float side=actor.GetComponent<SpriteRenderer>().flipX?-1:1;
        hand.localPosition=new Vector3(side*.66f,.85f,-.1f);
        hand.localRotation=Quaternion.Euler(0,0,-side*angle);
    }

    private void BuildFinal()
    {
        sceneCamera.backgroundColor=new Color(.09f,.09f,.17f);
        if(Towers){
            for(int t=0;t<3;t++){
                float y=PixelSurvivalGame.RoofHeight(t);
                var root=new GameObject("Torre "+(t+1)).transform;
                root.SetParent(stageRoot,false); roofs[t]=root;
                float depth=t==1?4.7f:6.4f;
                Box("Fachada",new Vector3(0,y-6.12f,0),new Vector3(4.45f,12,depth-.15f),wallMat,root);
                Box("Cornisa",new Vector3(0,y-.12f,0),new Vector3(4.6f,.24f,depth),t==1?goldMat:blueMat,root);
                Box("Cubierta de pizarra",new Vector3(0,y+.005f,0),new Vector3(4.31f,.01f,depth-.29f),floorMat,root);
                Box("Sombra de cornisa",new Vector3(0,y-.29f,0),new Vector3(4.51f,.10f,depth-.08f),darkMat,root);
                for(int level=1;level<=5;level++)
                for(int bay=-1;bay<=1;bay++){
                    Box("Marco de ventana",new Vector3(bay*1.2f,y-level*1.8f,-depth*.5f+.06f),new Vector3(.91f,1.10f,.13f),darkMat,root);
                    Box("Ventana",new Vector3(bay*1.2f,y-level*1.8f,-depth*.5f+.03f),new Vector3(.78f,.96f,.15f),level%2==0?goldMat:glassMat,root);
                }
                Box("Viga de enlace",new Vector3((t-1)*3,-4,0),new Vector3(6,.4f,.5f),woodMat);
            }
        }else{
            Box("Salón de mármol",new Vector3(0,-.2f,0),new Vector3(16,.4f,10),roomFloorMat);
            Box("Alfombra del salón",new Vector3(0,.008f,-.45f),new Vector3(12,.015f,4.6f),terracotta);
            for(int side=-1;side<=1;side+=2){
                Box("Orla de alfombra",new Vector3(0,.025f,-.45f+side*2.18f),new Vector3(11.8f,.014f,.08f),goldMat);
                Box("Orla transversal",new Vector3(side*5.85f,.025f,-.45f),new Vector3(.08f,.014f,4.4f),goldMat);
                for(int mark=-2;mark<=2;mark++)
                    Box("Rombo bordado",new Vector3(mark*2.25f,.03f,-.45f+side*1.9f),new Vector3(.22f,.015f,.22f),goldMat).transform.rotation=Quaternion.Euler(0,45,0);
            }
            Box("Pared del salón",new Vector3(0,2.35f,8.35f),new Vector3(18,4.7f,.38f),wallMat);
            Box("Moldura alta",new Vector3(0,4.6f,8.07f),new Vector3(18,.16f,.18f),goldMat);
            for(int col=-2;col<=2;col++){
                float x=col*4.25f;
                Cylinder("Columna estriada",new Vector3(x,2.18f,7.9f),.23f,4.36f,sandstone);
                Box("Capitel",new Vector3(x,4.38f,7.9f),new Vector3(.7f,.28f,.7f),goldMat);
            }
            Box("Mesa del banquete",new Vector3(0,1,3.4f),new Vector3(9,.3f,1.8f),woodMat);
            Box("Camino de terciopelo",new Vector3(0,1.161f,3.55f),new Vector3(8.95f,.02f,.68f),redMat);
            for(int x=-4;x<=4;x+=2){
                Box("Pie de mesa",new Vector3(x,.46f,3.45f),new Vector3(.28f,.92f,.8f),goldMat);
                Box("Silla",new Vector3(x,.38f,4.4f),new Vector3(.75f,.76f,.68f),woodMat);
                Box("Respaldo",new Vector3(x,.95f,4.65f),new Vector3(.75f,.85f,.15f),redMat);
                Cylinder("Plato",new Vector3(x,1.17f,3.4f),.3f,.06f,whiteMat);
                Box("Servilleta",new Vector3(x+.50f,1.18f,2.88f),new Vector3(.35f,.035f,.32f),whiteMat).transform.rotation=Quaternion.Euler(0,27,0);
                Cylinder("Candelero",new Vector3(x+.45f,1.22f,3.55f),.12f,.12f,goldMat);
                Cylinder("Vela",new Vector3(x+.45f,1.33f,3.55f),.055f,.17f,whiteMat);
                Sphere("Luz de vela",new Vector3(x+.45f,1.42f,3.55f),.15f,goldMat);
            }
        }
        if(Towers){
            Box("Pasarela de mantenimiento",new Vector3(-2.96f,-.04f,2.55f),new Vector3(1.12f,.24f,.8f),woodMat);
            Box("Canto de la pasarela",new Vector3(-2.96f,.09f,2.88f),new Vector3(1.12f,.05f,.08f),goldMat);
            for(int i=-3;i<=3;i++){
                float h=6+(i*i%4)*2;
                Box("Edificio del distrito",new Vector3(i*4,-7+h*.5f,13+Mathf.Abs(i)%2*3),new Vector3(3,h,3),darkMat);
                for(int w=1;w<4;w++)
                    Box("Franjas de ventanas",new Vector3(i*4,-7+h*w/4,11.45f+Mathf.Abs(i)%2*3),new Vector3(2.55f,.17f,.13f),goldMat);
            }
        }
        for(int n=0;n<prizes.Length;n++){
            int item=(int)PixelSurvivalGame.FinalStock[n];
            var icon=new GameObject(PixelSurvivalGame.ItemName(item)).AddComponent<SpriteRenderer>();
            icon.transform.SetParent(stageRoot,false);
            icon.sprite=ItemIcon(item,true);
            prizes[n]=icon.transform;
        }
        Box("Palco de los VIP",new Vector3(0,1.62f,6.5f),new Vector3(10.3f,.54f,2.8f),woodMat);
        for(int support=-1;support<=1;support++)
            Box("Soporte del palco",new Vector3(support*4.5f,Towers?-3.2f:.64f,6.5f),new Vector3(.48f,Towers?9.12f:1.45f,1.5f),wallMat);
        Box("Terciopelo del palco",new Vector3(0,3.16f,7.87f),new Vector3(10.3f,3.2f,.28f),terracotta);
        Box("Balaustrada dorada",new Vector3(0,2.35f,5.18f),new Vector3(10.3f,.11f,.12f),goldMat);
        for(int i=0;i<4;i++)
        {
            float x=-3.6f+i*2.4f;
            Sphere("Lámpara de palco",new Vector3(x,4.22f,7.66f),.27f,goldMat);
            Box("Asiento",new Vector3(x,2.13f,6.65f),new Vector3(1.24f,.45f,1.1f),redMat);
            var vip=SpriteActor(i%2==0?CastSkin.Black_Unarmed:CastSkin.Black_Knife,new Vector3(x,2.32f,6.47f),2.35f);
            vip.name="VIP de traje negro";
            vip.transform.rotation=ArenaView.Rotation;
        }
        for(int i=0;i<rosterSlots;i++) actors.Add(Actor(false));
    }

    internal void ShowFinal(PixelSurvivalGame.Finalist[] cast,bool towers,bool[] stock,float now,int humans,bool[] players,bool[] bots,float[] outAt)
    {
        if(cast==null || prizes[0]==null)return;
        ShowSupplies(now,stock,0);
        if(lastScreen==Round && (players[0] || players[1])){
            Vector2 a=cast[players[0]?0:1].pos,b=cast[players[1]?1:0].pos;
            Vector2 mid=(a+b)*.5f;
            float span=(a-b).magnitude;
            AimCamera(new Vector3(mid.x*.55f,1.2f,mid.y*.45f),true,Mathf.Max(6.4f, (7.8f+span*.44f)/sceneCamera.aspect));
        }
        for(int i=0;i<cast.Length;i++){
            var f=cast[i];int t=PixelSurvivalGame.Roof(f.pos,now);
            float h=towers?PixelSurvivalGame.RoofHeight(t):.05f;
            float flight=f.airborne>0?1-f.airborne/.68f:-1;
            float baseline=flight>=0?Mathf.Lerp(f.takeoffHeight,t>=0?h:f.takeoffHeight,flight):h;
            Vector3 feet=new Vector3(f.pos.x,baseline+(flight>=0?1.8f*Mathf.Sin(Mathf.PI*flight):0),f.pos.y);
            bool alive=i<2?i<humans && players[i]:bots[i-2];
            float outAge=Time.time-outAt[i];
            if(!alive && towers && t<0 && outAge<.65f)feet.y-=outAge*outAge*13f;
            PlaceActor(actors[i],feet,false,true,0,alive,outAge<.65f,flight,h,alive && i>=2);
            if(alive && (f.hurt>0 || f.attack>0 || f.pickup>0 || f.running && flight<0)){
                var sr=actors[i].GetComponent<SpriteRenderer>();
                var motion=f.hurt>0?CastMotion.Hurt:f.attack>0?(f.pushing?CastMotion.Push:CastMotion.Attack):f.pickup>0?CastMotion.Interact:CastMotion.Run;
                float elapsed=f.hurt>0?.27f-f.hurt:f.attack>0?.32f-f.attack:f.pickup>0?.30f-f.pickup:Mathf.Repeat(now,.34f);
                int view=Vector2.Dot(f.facing,ArenaView.Forward)>.5f?3:1;
                sr.sprite=characterArt.Frame(CastSkin.Green_Unarmed,motion,view,(int)(elapsed*18),poses[actors[i]].Participant,poses[actors[i]].Human,i>=2);
                sr.flipX=Vector2.Dot(f.facing,ArenaView.Right)<0;
            }
            ShowEquipment(actors[i],alive?f.item:0,15+Mathf.Sin(f.attack/.32f*Mathf.PI)*85);
            if(alive && f.windup)actors[i].GetComponent<SpriteRenderer>().color=new Color(1,.65f,.42f);
            if(alive && f.hurt>0)actors[i].GetComponent<SpriteRenderer>().color=new Color(1,.56f,.5f);
        }
    }

    public void ShowGlassFalls(float[] falls,float now)
    {
        for(int b=0;b<falls.Length;b++)
        {
            float age=now-falls[b];
            if(age<0 || age>.85f) continue;
            int slot=b+2;
            Vector3 feet=Vector3.Lerp(jumpStart[slot],jumpEnd[slot],Mathf.Clamp01(age/.28f));
            feet.y+=Mathf.Sin(Mathf.PI*Mathf.Clamp01(age/.28f))*.75f-Mathf.Pow(Mathf.Max(0,age-.24f),2)*17f;
            PlaceActor(actors[slot],feet,false,false,0,false,true);
        }
    }
}
