using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TBC.Preview
{
    // Device-independent, multi-touch development HUD. All coordinates are safe-area relative.
    public sealed class PreviewControls
    {
        public struct ActionKey
        {
            public string Label; public Key Key;
            public ActionKey(string label, Key key) { Label = label; Key = key; }
        }
        readonly ActionKey[] actions;
        readonly bool[] held, pressed, previous, found;
        readonly int[] actionTouches;
        int moveId = -1, lookId = -1;
        Vector2 moveOrigin, lookPrevious;
        public Vector2 Move { get; private set; }
        public Vector2 Look { get; private set; }
        public bool IsHeld(int i) => held[i];
        public bool Pressed(int i) => pressed[i];
        public Rect Safe { get { var r = Screen.safeArea; return new Rect(r.x, Screen.height-r.yMax,r.width,r.height); } }
        float Scale => Mathf.Max(.55f, Mathf.Min(Safe.width/900f, Safe.height/500f));
        float StickRadius => 62*Scale;
        Vector2 StickCenter => new Vector2(Safe.x+98*Scale,Safe.yMax-98*Scale);
        public PreviewControls(params ActionKey[] a) {
            actions=a; held=new bool[a.Length]; pressed=new bool[a.Length]; previous=new bool[a.Length];
            found=new bool[a.Length]; actionTouches=new int[a.Length]; Array.Fill(actionTouches,-1);
        }
        Rect ButtonRect(int i) {
            float size=78*Scale,gap=9*Scale;
            int col=i%2,row=i/2;
            return new Rect(Safe.xMax-16*Scale-(col+1)*size-col*gap,Safe.yMax-16*Scale-(row+1)*size-row*gap,size,size);
        }
        static Vector2 Top(Vector2 p) => new Vector2(p.x,Screen.height-p.y);
        public void Poll() {
            Move=Vector2.zero; Look=Vector2.zero; Array.Clear(held,0,held.Length);
            var k=Keyboard.current;
            if(k!=null){
                Move=new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
                for(int i=0;i<actions.Length;i++) held[i]=k[actions[i].Key].isPressed;
            }
            var mouse=Mouse.current;
            if(mouse!=null && mouse.rightButton.isPressed) Look=new Vector2(mouse.delta.ReadValue().x,mouse.delta.ReadValue().y);
            var screen=Touchscreen.current;
            bool moveFound=false,lookFound=false;
            Array.Clear(found,0,found.Length);
            if(screen!=null) foreach(var t in screen.touches){
                if(!t.press.isPressed) continue;
                int id=t.touchId.ReadValue(); Vector2 p=Top(t.position.ReadValue());
                if(t.press.wasPressedThisFrame) {
                    bool button=false;
                    for(int i=0;i<actions.Length;i++) if(ButtonRect(i).Contains(p)&&actionTouches[i]<0){actionTouches[i]=id;button=true;break;}
                    if(!button && moveId<0 && p.x<Safe.x+Safe.width*.38f && p.y>Safe.y+Safe.height*.32f){
                        moveId=id;moveOrigin=p;
                    }else if(!button && lookId<0){lookId=id;lookPrevious=p;}
                }
                if(id==moveId){moveFound=true;var d=p-moveOrigin;Move=Vector2.ClampMagnitude(new Vector2(d.x,-d.y)/StickRadius,1);}
                if(id==lookId){lookFound=true;var d=p-lookPrevious;Look+=new Vector2(d.x,-d.y);lookPrevious=p;}
                for(int i=0;i<actions.Length;i++) if(id==actionTouches[i]){held[i]=true;found[i]=true;}
            }
            if(!moveFound)moveId=-1;if(!lookFound)lookId=-1;
            for(int i=0;i<actions.Length;i++){if(!found[i])actionTouches[i]=-1;pressed[i]=held[i]&&!previous[i];previous[i]=held[i];}
            Move=Vector2.ClampMagnitude(Move,1);
        }
        public void Draw(){
            var old=GUI.color;float s=Scale; var center=moveId>=0?moveOrigin:StickCenter;
            GUI.color=new Color(.06f,.09f,.13f,.82f);GUI.Box(new Rect(center.x-StickRadius,center.y-StickRadius,StickRadius*2,StickRadius*2),GUIContent.none);
            var stick=center+new Vector2(Move.x,-Move.y)*StickRadius*.63f;
            GUI.color=new Color(.62f,.75f,.83f,.88f);GUI.Box(new Rect(stick.x-22*s,stick.y-22*s,44*s,44*s),"");
            var style=new GUIStyle(GUI.skin.box){alignment=TextAnchor.MiddleCenter,fontSize=Mathf.RoundToInt(13*s),fontStyle=FontStyle.Bold};
            for(int i=0;i<actions.Length;i++){
                GUI.color=held[i]?new Color(.95f,.64f,.30f,1):new Color(.16f,.22f,.30f,.92f);
                GUI.Box(ButtonRect(i),actions[i].Label,style);
            }
            GUI.color=old;
        }
    }
}
