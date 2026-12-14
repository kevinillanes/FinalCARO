using UnityEngine;

public sealed partial class PixelSurvivalGame
{
    private GUIStyle keyStyle, controlAction, fittedKey, fittedAction, fittedNote;
    private readonly (string action,string one,string two)[] controlRows=new (string,string,string)[10];

    private int ListControls(Trial trial,bool duo,bool network)
    {
        int count=0;
        void Row(string action,string one,string two)=>controlRows[count++]=(action,one,two);
        if(trial==Trial.RedLight || trial==Trial.Carousel || trial==Trial.Night || trial==Trial.Final){
            Row(trial==Trial.RedLight?"Avanzar hacia la meta":"Moverse hacia arriba","W","↑ Arriba");
            Row("Moverse a la izquierda","A","← Izquierda");
            Row(trial==Trial.RedLight?"Retroceder":"Moverse abajo","S","↓ Abajo");
            Row("Moverse a la derecha","D","→ Derecha");
        }
        switch(trial){
            case Trial.RedLight:
                Row("Empujar a un rival cercano","G",",  Coma");
                Row("Detenerse en rojo","Soltar las teclas","Soltar las flechas");
                break;
            case Trial.Cookie:
                Row("Elegir una puerta (1 a 4)","Clic izquierdo","Clic izquierdo");
                Row("Empezar en la marca blanca","Clic izquierdo","Clic izquierdo");
                Row("Seguir el contorno","Mantener y arrastrar","Mantener y arrastrar");
                Row("Pausar el trazo","Soltar el botón","Soltar el botón");
                Row("Retomar desde la marca","Clic y arrastrar","Clic y arrastrar");
                break;
            case Trial.Carousel:
                Row("Entrar junto a la puerta","Espacio","Enter");
                Row("Salir si el grupo está incompleto","Espacio de nuevo","Enter de nuevo");
                break;
            case Trial.Night:
                Row("Atacar a un rival rojo cercano","F",".  Punto");
                Row("Bloquear un golpe","Espacio","Enter");
                break;
            case Trial.Tug:
                Row("Tirar al tocar el arco blanco","Espacio o A","Enter o →");
                Row("Preparar el siguiente tirón","Soltar la tecla","Soltar la tecla");
                break;
            case Trial.Bridge:
                bool arrows=!duo && !network;
                Row("Saltar al cristal izquierdo",arrows?"A o ←":"A","← Izquierda");
                Row("Saltar al cristal derecho",arrows?"D o →":"D","→ Derecha");
                Row("Empujar en el mismo panel","G",",  Coma");
                break;
            case Trial.Rope:
                Row("Saltar al acercarse la cuerda","Espacio o W","Enter o ↑");
                Row("Preparar el siguiente salto","Soltar la tecla","Soltar la tecla");
                break;
            case Trial.Final:
                Row("Atacar al rival más cercano","E",".  Punto");
                Row("Empujar al rival más cercano","Q",",  Coma");
                Row("Correr mientras te mueves","Mantener Shift izq.","Mantener Shift der.");
                Row("Esquivar en la dirección elegida","Ctrl izquierdo","Ctrl derecho");
                Row("Saltar","Espacio","Enter");
                break;
        }
        return count;
    }

    private void DrawControls()
    {
        bool duo=!lanMenu && humanCount==2;
        var trial=(Trial)trialIndex;
        int count=ListControls(trial,duo,lanMenu);
        var mint=SurvivorMint;
        var gold=new Color(1,.81f,.38f);
        if(keyStyle==null){
            keyStyle=new GUIStyle(smallStyle){fontStyle=FontStyle.Bold,normal={textColor=new Color(.035f,.09f,.13f)}};
            controlAction=new GUIStyle(bodyStyle){alignment=TextAnchor.MiddleLeft,fontSize=17};
        }
        Vector2 margin=UiOrigin(out float scale)/scale;
        Fill(new Rect(-margin.x,-margin.y,960+2*margin.x,540+2*margin.y),new Color(.01f,.02f,.05f,.76f));
        Fill(new Rect(80,22,800,508),new Color(.01f,.02f,.04f,.65f));
        Fill(new Rect(80,14,800,508),new Color(.045f,.072f,.115f));
        Fill(new Rect(80,14,800,5),mint);
        Label(new Rect(108,23,744,22),$"CONTROLES    /    PRUEBA {trialIndex+1:00} DE {TrialNames.Length:00}",survivorLabel);
        Label(new Rect(108,45,744,42),TrialNames[trialIndex],titleStyle);
        string goal=trial switch {
            Trial.RedLight=>$"Avanza en verde. Dos faltas en rojo te eliminan. Puedes volver a la pista, pero debes estar más allá de la línea al terminar los {RedLightDuration} segundos.",
            Trial.Cookie=>(duo?"Usen el ratón por turnos. ":"Usa el botón izquierdo del ratón. ")+"Sigue la figura desde la marca blanca. Tres grietas rompen la galleta.",
            Trial.Carousel=>$"Al parar la música tienes {DoorSeconds} segundos para formar el grupo exacto. Evita las puertas con X roja. El grupo completo queda cerrado.",
            Trial.Night=>$"Resiste {NightDuration} segundos con tres vidas. Pulsa para bloquear y espera a que el bloqueo vuelva a estar listo.",
            Trial.Tug=>"Pulsa una vez por tirón. Cada acierto mueve el arco y acelera la aguja. Alcanza el 100 % o termina con al menos el 60 %.",
            Trial.Bridge=>$"Cruza las ocho filas en {BridgeDuration} segundos. Elige un lado por salto. Tres errores te eliminan.",
            Trial.Rope=>$"Supera {RopeTurns} vueltas a distintas velocidades. Pulsa una vez por salto y espera a aterrizar antes de volver a saltar.",
            _=>(towers?"Salta entre azoteas y evita caer. ":"Tienes cuatro vidas. ")+"Pasa sobre un objeto con borde rojo para equiparlo automáticamente. Gana quien quede en pie."
        };
        Label(new Rect(110,87,740,49),goal,smallStyle);
        Fill(new Rect(108,139,744,1),new Color(.21f,.28f,.36f));
        float first=duo?442:532;
        Label(new Rect(115,142,322,23),"ACCIÓN",controlAction);
        Label(new Rect(first,142,200,23),duo?"J1":lanMenu?$"J{lan.Local+1}":"CONTROL",survivorLabel);
        if(duo)Label(new Rect(652,142,200,23),"J2",survivorLabel);

        float stride=Mathf.Min(42f,259f/count);
        float y=168+(259-stride*count)*.5f;
        float height=Mathf.Min(32f,stride-4);
        void Keycap(float x,string value,Color color){
            var rect=new Rect(x,y,200,height);
            Fill(new Rect(x,y+2,200,height),new Color(.015f,.03f,.06f));
            Fill(rect,color);
            Label(rect,value,FitLine(rect,value,keyStyle,ref fittedKey));
        }
        for(int i=0;i<count;i++){
            var row=controlRows[i];
            var rect=new Rect(115,y,324,height);
            Label(rect,row.action,FitLine(rect,row.action,controlAction,ref fittedAction));
            Keycap(first,row.one,mint);
            if(duo)Keycap(652,row.two,gold);
            y+=stride;
        }
        string note=lanMenu
            ? (lan.Hosting?"Esc para pausar o reanudar":"Solo el anfitrión puede pausar")+"   ·   Tras perder, haz clic en Espectador, Cambiar o Salir de LAN."
            : "Esc para pausar o reanudar"+(isPractice?"   ·   Haz clic en Volver al menú para salir de la práctica.":"   ·   En pausa, haz clic en Continuar o Salir al menú principal.");
        var footer=new Rect(100,428,760,27);
        Label(footer,note,FitLine(footer,note,smallStyle,ref fittedNote));
        if(lanMenu && (LanDead || storyChoice==LanArena.ReadyChoice)){
            Label(new Rect(140,461,680,45),LanDead?"Esperando a los supervivientes…":"Iniciando la prueba…",bodyStyle);
        }else if(GUI.Button(new Rect(340,460,280,46),"CONTINUAR",buttonStyle)){
            if(lanMenu)storyChoice=LanArena.ReadyChoice;
            else screen=Screen.Round;
        }
    }
}
