using UnityEngine;

namespace TBC.Preview
{
    // Temporary articulated mannequin. Drop a validated prefab in Resources to replace it.
    // Authored AnimationClips can drive imported models; the mannequin is not final mocap.
    public sealed class PreviewAvatar
    {
        public readonly Transform Root;
        readonly Transform visual, leftArm,rightArm,leftLeg,rightLeg;
        readonly Animator animator;
        readonly Transform torso;
        float phase;
        public bool HasImportedModel => animator!=null;
        public PreviewAvatar(PreviewStage stage,Transform parent,Color shirt,string resource,bool mma=false){
            Root=parent;visual=stage.Group("Visual",Vector3.zero,parent);
            var prefab=Resources.Load<GameObject>(resource);
            if(prefab!=null){
                var model=Object.Instantiate(prefab,visual);model.transform.localPosition=Vector3.zero;model.transform.localRotation=Quaternion.identity;
                foreach(var c in model.GetComponentsInChildren<Collider>())c.enabled=false;
                animator=model.GetComponentInChildren<Animator>();
                if(animator){animator.applyRootMotion=false; animator.updateMode=AnimatorUpdateMode.Normal;}
                return;
            }
            Color skin=new Color(.67f,.46f,.35f), pants=mma?new Color(.11f,.15f,.19f):new Color(.05f,.07f,.10f);
            torso=stage.Group("Chest",new Vector3(0,1.14f,0),visual);
            stage.Part("Torso",PrimitiveType.Capsule,new Vector3(0,.13f,0),new Vector3(.49f,.40f,.27f),mma?skin:shirt,false,torso);
            stage.Part("Head",PrimitiveType.Sphere,new Vector3(0,.57f,0),new Vector3(.23f,.27f,.23f),skin,false,torso);
            stage.Part("Hair",PrimitiveType.Sphere,new Vector3(0,.67f,-.015f),new Vector3(.235f,.14f,.23f),new Color(.08f,.06f,.05f),false,torso);
            leftArm=Limb(stage,torso,-.28f,.30f,skin,mma,shirt);
            rightArm=Limb(stage,torso,.28f,.30f,skin,mma,shirt);
            leftLeg=Leg(stage,visual,-.13f,pants);rightLeg=Leg(stage,visual,.13f,pants);
        }
        static Transform Limb(PreviewStage s,Transform parent,float x,float y,Color skin,bool mma,Color c){
            var a=s.Group("Shoulder",new Vector3(x,y,0),parent);
            s.Part("Upper arm",PrimitiveType.Capsule,new Vector3(0,-.14f,0),new Vector3(.14f,.16f,.14f),mma?skin:c,false,a);
            s.Part("Forearm",PrimitiveType.Capsule,new Vector3(0,-.30f,.09f),new Vector3(.12f,.16f,.12f),skin,false,a);
            s.Part("Glove",PrimitiveType.Sphere,new Vector3(0,-.42f,.14f),new Vector3(.15f,.15f,.16f),mma?c:skin,false,a);
            return a;
        }
        static Transform Leg(PreviewStage s,Transform parent,float x,Color c){
            var l=s.Group("Hip",new Vector3(x,.91f,0),parent);
            s.Part("Leg",PrimitiveType.Capsule,new Vector3(0,-.39f,0),new Vector3(.20f,.43f,.20f),c,false,l);
            s.Box("Shoe",new Vector3(0,-.83f,.065f),new Vector3(.20f,.13f,.33f),new Color(.8f,.81f,.83f),false,l);return l;
        }
        public void Pose(float speed,float delta,bool guard=false,int move=-1,float progress=0,bool knocked=false){
            if(animator){
                SetFloat("Speed",speed);SetBool("Guard",guard);SetFloat("Attack",move);SetFloat("AttackPhase",progress);SetBool("Down",knocked);
                return;
            }
            if(!torso)return;
            phase+=delta*Mathf.Lerp(2,10,Mathf.Clamp01(speed));
            float swing=Mathf.Sin(phase)*Mathf.Clamp01(speed)*28;
            leftLeg.localRotation=Quaternion.Euler(swing,0,0);rightLeg.localRotation=Quaternion.Euler(-swing,0,0);
            float guardAngle=guard?-65:-8;
            float snap=move>=0?Mathf.Sin(Mathf.Clamp01(progress)*Mathf.PI):0;
            bool left=move==0||move==2;
            leftArm.localRotation=Quaternion.Euler(guardAngle-swing*.4f-(left?65*snap:0),0,-12);
            rightArm.localRotation=Quaternion.Euler(guardAngle+swing*.4f-(!left?65*snap:0),0,12);
            torso.localRotation=Quaternion.Euler(0,(left?-1:1)*snap*19,0);
            visual.localRotation=Quaternion.Slerp(visual.localRotation,knocked?Quaternion.Euler(0,0,84):Quaternion.identity,delta*7);
        }
        void SetFloat(string name,float value){foreach(var p in animator.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Float){animator.SetFloat(name,value);break;}}
        void SetBool(string name,bool value){foreach(var p in animator.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Bool){animator.SetBool(name,value);break;}}
    }
}
