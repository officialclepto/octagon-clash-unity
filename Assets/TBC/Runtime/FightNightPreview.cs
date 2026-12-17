using UnityEngine;
using UnityEngine.InputSystem;

namespace TBC.Preview
{
    [DisallowMultipleComponent]
    public sealed class FightNightPreview : MonoBehaviour
    {
        // Ported baseline timing and energy figures from Octagon Clash's original ATK table.
        readonly struct Move {
            public readonly string Name;public readonly float Duration,Hit,Damage,Cost,Reach;
            public Move(string name,float duration,float hit,float damage,float cost,float reach){Name=name;Duration=duration;Hit=hit;Damage=damage;Cost=cost;Reach=reach;}
        }
        static readonly Move[] Moves={
            new Move("JAB",.34f,.42f,5,5,1.36f),new Move("CROSS",.40f,.45f,8,8,1.39f),
            new Move("HOOK",.50f,.50f,9,11,1.27f),new Move("UPPERCUT",.58f,.52f,12,15,1.14f),
            new Move("KICK",.66f,.55f,11,14,1.72f)};
        sealed class Fighter {
            public Transform root;public CharacterController motor;public PreviewAvatar avatar;
            public float hp=100,stamina=100,stun,attackAge,walk;
            public int attack=-1,queued=-1,hits;public bool hitDone,guard;
        }
        PreviewStage stage;PreviewControls input;Fighter a,b;Camera cam;
        float clock=90,think=.5f,fps,shake;int round=1;bool ended;
        string result="",call="FIGHT!";
        Color canvas=new Color(.72f,.74f,.77f),steel=new Color(.10f,.12f,.16f),red=new Color(.72f,.08f,.14f),blue=new Color(.13f,.29f,.68f);
        void Awake(){
            Application.targetFrameRate=60;Screen.orientation=ScreenOrientation.LandscapeLeft;
            stage=new PreviewStage(transform);
            input=new PreviewControls(new PreviewControls.ActionKey("JAB",Key.J),new PreviewControls.ActionKey("CROSS",Key.K),
                new PreviewControls.ActionKey("HOOK",Key.U),new PreviewControls.ActionKey("UPPER",Key.I),
                new PreviewControls.ActionKey("KICK",Key.O),new PreviewControls.ActionKey("BLOCK",Key.Space),
                new PreviewControls.ActionKey("RESET",Key.R));
            CreateArena();a=Spawn("Clepto",new Vector3(-1.05f,.13f,0),red,"Characters/Clepto");b=Spawn("Opponent",new Vector3(1.05f,.13f,0),blue,"Characters/TP");
            var o=new GameObject("Fight camera");o.transform.SetParent(transform);cam=o.AddComponent<Camera>();cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.025f,.035f,.05f);cam.fieldOfView=45;cam.nearClipPlane=.15f;cam.farClipPlane=80;cam.tag="MainCamera";o.AddComponent<AudioListener>();
        }
        void CreateArena(){
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.30f,.32f,.38f);
            stage.Box("Arena floor",new Vector3(0,-.4f,0),new Vector3(36,.6f,36),steel);
            stage.Part("Raised platform",PrimitiveType.Cylinder,new Vector3(0,-.13f,0),new Vector3(11,.14f,11),steel);
            stage.Part("Mat",PrimitiveType.Cylinder,new Vector3(0,.025f,0),new Vector3(10.55f,.055f,10.55f),canvas);
            const float radius=4.9f;
            for(int i=0;i<8;i++){
                float ang=i*Mathf.PI/4;float next=(i+1)*Mathf.PI/4;
                Vector3 p=new Vector3(Mathf.Sin(ang)*radius,0,Mathf.Cos(ang)*radius),q=new Vector3(Mathf.Sin(next)*radius,0,Mathf.Cos(next)*radius);
                stage.Part("Padded post",PrimitiveType.Cylinder,p+Vector3.up*1.45f,new Vector3(.22f,1.45f,.22f),i==2?red:i==6?blue:steel,true);
                var d=q-p;var mid=(p+q)*.5f;
                for(int h=0;h<2;h++){var rail=stage.Box("Cage rail",mid+Vector3.up*(h==0?.25f:2.72f),new Vector3(.13f,.13f,d.magnitude),steel,true);rail.transform.rotation=Quaternion.LookRotation(d);}
                // Lightweight wire representation; leave the camera-facing mesh unobstructed.
                if(mid.z<1f){
                    for(int j=1;j<15;j++){Vector3 pos=Vector3.Lerp(p,q,j/15f);
                        var mesh=stage.Box("Fence wire",pos+Vector3.up*1.45f,new Vector3(.025f,2.45f,.025f),steel,false);
                        mesh.transform.rotation=Quaternion.AngleAxis(14,d.normalized);}
                }
                stage.Box("Apron",mid+Vector3.down*.16f,new Vector3(d.magnitude,.36f,.18f),steel,false).transform.rotation=Quaternion.LookRotation(Vector3.Cross(Vector3.up,d));
                // Visual octagonal border painted onto the round prototype platform.
                var line=stage.Box("Mat seam",mid+Vector3.up*.09f,new Vector3(.085f,.01f,d.magnitude),new Color(.22f,.25f,.3f),false);line.transform.rotation=Quaternion.LookRotation(d);
            }
            stage.Sign("OCTAGON CLASH",new Vector3(0,.095f,0),new Vector3(90,0,0),1.55f,new Color(.20f,.22f,.26f));
            for(int i=0;i<4;i++){
                float x=i%2==0?-5:5,z=i<2?-5:5;
                var light=new GameObject("Overhead arena light").AddComponent<Light>();light.transform.SetParent(transform);
                light.transform.position=new Vector3(x,6.8f,z);light.transform.LookAt(new Vector3(0,.8f,0));light.type=LightType.Spot;light.spotAngle=74;light.range=16;light.intensity=i==0?4:2.2f;light.color=i%2==0?new Color(.88f,.92f,1):new Color(1,.88f,.76f);light.shadows=i==0?LightShadows.Soft:LightShadows.None;
                stage.Box("Lighting panel",new Vector3(x,7,z),new Vector3(2,.18f,.8f),Color.white,false);
            }
            for(int row=0;row<3;row++)for(int i=0;i<14;i++){
                float x=-11+i*1.6f;
                stage.Box("Grandstand",new Vector3(x,.2f+row*.65f,-7.5f-row*1.25f),new Vector3(1.5f,1+row*.5f,1.2f),new Color(.11f,.14f,.20f),false);
                stage.Part("Audience silhouette",PrimitiveType.Capsule,new Vector3(x,.95f+row*.9f,-7.5f-row*1.25f),new Vector3(.40f,.65f,.40f),new Color(.17f+.04f*(i%3),.18f,.25f),false);
            }
        }
        Fighter Spawn(string name,Vector3 pos,Color color,string resource){
            var root=stage.Group(name,pos);var motor=root.gameObject.AddComponent<CharacterController>();motor.center=Vector3.up*.90f;motor.height=1.8f;motor.radius=.33f;motor.skinWidth=.035f;
            var f=new Fighter{root=root,motor=motor,avatar=new PreviewAvatar(stage,root,color,resource,true)};return f;
        }
        static Vector3 Flat(Vector3 v)=>new Vector3(v.x,0,v.z);
        static float Distance(Fighter a,Fighter b)=>Flat(b.root.position-a.root.position).magnitude;
        bool StartMove(Fighter f,int i){
            if(i<0||i>=Moves.Length||f.hp<=0||f.stun>0)return false;
            if(f.attack>=0){f.queued=i;return false;}
            var m=Moves[i];if(f.stamina<m.Cost)return false;
            f.attack=i;f.attackAge=0;f.hitDone=false;f.guard=false;f.stamina-=m.Cost;return true;
        }
        void Update(){
            float dt=Mathf.Min(Time.deltaTime,.08f);input.Poll();fps=Mathf.Lerp(fps,1/Mathf.Max(Time.deltaTime,.001f),dt*2);
            if(input.Pressed(6)){ResetRound();return;}
            if(ended){Pose(a,dt);Pose(b,dt);return;}
            clock=Mathf.Max(0,clock-dt);if(clock<=0){Finish(a.hp>b.hp?"CLEPTO WINS":a.hp<b.hp?"CPU WINS":"DRAW","TIME EXPIRED");return;}
            Face(a,b,dt);Face(b,a,dt);
            for(int i=0;i<5;i++)if(input.Pressed(i))StartMove(a,i);
            a.guard=input.IsHeld(5)&&a.attack<0&&a.stun<=0;
            var toward=Flat(b.root.position-a.root.position).normalized;
            var side=Vector3.Cross(Vector3.up,toward);
            MoveFighter(a,toward*input.Move.y+side*input.Move.x,dt);
            AI(dt);
            // Both hit windows are evaluated before updates can start buffered moves.
            int hitA=Advance(a,dt),hitB=Advance(b,dt);
            bool canA=hitA>=0&&a.hp>0,canB=hitB>=0&&b.hp>0;
            if(canA)Impact(a,b,hitA);if(canB)Impact(b,a,hitB);
            if(a.hp<=0||b.hp<=0){Finish(a.hp<=0&&b.hp<=0?"DOUBLE KO":a.hp<=0?"CPU WINS":"CLEPTO WINS","KNOCKOUT");}
            Pose(a,dt);Pose(b,dt);
        }
        void Face(Fighter f,Fighter target,float dt){
            var d=Flat(target.root.position-f.root.position);if(d.sqrMagnitude>.03f&&f.hp>0)f.root.rotation=Quaternion.Slerp(f.root.rotation,Quaternion.LookRotation(d),dt*13);
        }
        void MoveFighter(Fighter f,Vector3 dir,float dt){
            var pos=f.root.position;float speed=f.stun>0?.35f:f.attack>=0?.45f:f.guard?1.1f:2.1f;
            Vector3 move=Vector3.ClampMagnitude(dir,1)*speed*dt;
            var next=Flat(pos+move);
            // Keep character centers inside the octagon, not merely inside a circular radius.
            for(int i=0;i<8;i++){
                float angle=(i+.5f)*Mathf.PI/4;Vector3 normal=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
                float over=Vector3.Dot(next,normal)-4.15f;if(over>0)next-=normal*over;
            }
            f.motor.Move(new Vector3(next.x-pos.x,-2*dt,next.z-pos.z));f.walk=Mathf.Clamp01(Flat(f.root.position-pos).magnitude/Mathf.Max(dt,.001f)/2.1f);
        }
        void AI(float dt){
            float d=Distance(a,b);var toward=Flat(a.root.position-b.root.position).normalized;var side=Vector3.Cross(Vector3.up,toward);
            if(b.attack<0&&b.stun<=0){think-=dt;if(think<=0){think=Random.Range(.18f,.55f);
                b.guard=b.stamina<18||(a.attack>=0&&Random.value<.50f);
                if(!b.guard&&d<1.62f)StartMove(b,d>1.38f?4:Random.Range(0,4));}}
            Vector3 dir=d>1.52f?toward:d<.95f?-toward:side*Mathf.Sin(clock*1.7f)*.65f;
            MoveFighter(b,dir,dt);
        }
        int Advance(Fighter f,float dt){
            f.stun=Mathf.Max(0,f.stun-dt);
            if(f.attack<0){f.stamina=Mathf.Min(100,f.stamina+dt*(f.guard?4:10));return -1;}
            var m=Moves[f.attack];f.attackAge+=dt;int hit=-1;
            if(!f.hitDone&&f.attackAge>=m.Duration*m.Hit){f.hitDone=true;hit=f.attack;}
            if(f.attackAge>=m.Duration){int q=f.queued;f.attack=-1;f.queued=-1;if(q>=0)StartMove(f,q);}
            return hit;
        }
        void Impact(Fighter src,Fighter target,int index){
            var m=Moves[index];var v=Flat(target.root.position-src.root.position);
            if(v.magnitude>m.Reach||Vector3.Dot(src.root.forward,v.normalized)<.55f){if(src==a)call="MISS";return;}
            bool blocked=target.guard&&Vector3.Dot(target.root.forward,-v.normalized)>.45f&&target.stamina>=3;
            float damage=blocked?m.Damage*.18f:m.Damage;
            target.hp=Mathf.Max(0,target.hp-damage);if(blocked)target.stamina=Mathf.Max(0,target.stamina-m.Cost*.5f);
            else{target.stun=.10f+damage*.008f;target.attack=-1;target.queued=-1;src.hits++;}
            shake=blocked?.018f:.06f;call=blocked?"BLOCKED":m.Name+"  •  "+damage.ToString("0")+" DAMAGE";
        }
        void Pose(Fighter f,float dt){
            float progress=f.attack>=0?Mathf.Clamp01(f.attackAge/Moves[f.attack].Duration):0;
            f.avatar.Pose(f.walk,dt,f.guard||f.attack>=0,f.attack,progress,f.hp<=0);
        }
        void Finish(string who,string why){ended=true;result=who+"  /  "+why;call=result;a.attack=b.attack=-1;a.queued=b.queued=-1;}
        void ResetRound(){
            foreach(var f in new[]{a,b}){f.motor.enabled=false;f.hp=f.stamina=100;f.attack=f.queued=-1;f.stun=0;f.walk=0;f.hits=0;f.guard=false;f.root.position=new Vector3(f==a?-1.05f:1.05f,.13f,0);f.motor.enabled=true;}
            clock=90;think=.5f;ended=false;call="FIGHT!";result="";
        }
        void LateUpdate(){
            if(cam==null||a==null)return;var mid=(a.root.position+b.root.position)*.5f+Vector3.up*1.05f;
            var axis=Flat(b.root.position-a.root.position).normalized;if(axis.sqrMagnitude<.01f)axis=Vector3.right;
            var side=Vector3.Cross(axis,Vector3.up).normalized;
            var ideal=mid+side*(4.7f+Distance(a,b)*.47f)+Vector3.up*1.35f;
            shake=Mathf.MoveTowards(shake,0,Time.deltaTime*.45f);
            cam.transform.position=Vector3.Lerp(cam.transform.position,ideal+Random.insideUnitSphere*shake,1-Mathf.Exp(-Time.deltaTime*7));
            cam.transform.LookAt(mid);
        }
        void Bar(Rect r,float value,Color c){
            Color old=GUI.color;GUI.color=new Color(.07f,.09f,.13f,.9f);GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=c;GUI.DrawTexture(new Rect(r.x,r.y,r.width*Mathf.Clamp01(value/100),r.height),Texture2D.whiteTexture);GUI.color=old;
        }
        void OnGUI(){
            if(a==null||input==null)return;var r=input.Safe;float w=r.width*.30f;float x=r.x+14,y=r.y+10;
            GUI.Box(new Rect(x,y,w+10,80),"");GUI.Box(new Rect(r.xMax-w-24,y,w+10,80),"");
            GUI.Label(new Rect(x+6,y+3,w,24),"CLEPTO  |  "+a.hp.ToString("0")+" HP");
            GUI.Label(new Rect(r.xMax-w-18,y+3,w,24),"CPU  |  "+b.hp.ToString("0")+" HP");
            Bar(new Rect(x+5,y+30,w,16),a.hp,red);Bar(new Rect(x+5,y+50,w,8),a.stamina,new Color(.23f,.81f,.46f));
            Bar(new Rect(r.xMax-w-19,y+30,w,16),b.hp,blue);Bar(new Rect(r.xMax-w-19,y+50,w,8),b.stamina,new Color(.23f,.81f,.46f));
            var center=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,fontSize=22};
            GUI.Label(new Rect(r.center.x-82,y,164,32),$"R{round}  {Mathf.CeilToInt(clock)/60:00}:{Mathf.CeilToInt(clock)%60:00}",center);
            GUI.Label(new Rect(r.center.x-70,y+31,140,24),$"{fps:0} FPS  |  001",new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter});
            GUI.Label(new Rect(r.center.x-180,y+84,360,32),call,center);
            if(ended){GUI.Box(new Rect(r.center.x-155,r.center.y-44,310,88),"");GUI.Label(new Rect(r.center.x-150,r.center.y-34,300,34),result,center);GUI.Label(new Rect(r.center.x-145,r.center.y+6,290,30),"Press R / RESET to fight again",new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter});}
            input.Draw();
        }
        void OnDestroy(){stage?.Dispose();}
    }
}
