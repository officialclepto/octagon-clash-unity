using System.Collections.Generic;
using UnityEngine;

namespace TBC.Preview
{
    public sealed class PreviewStage
    {
        readonly Dictionary<Color,Material> mats = new Dictionary<Color,Material>();
        readonly Material template;
        readonly Transform root;
        public PreviewStage(Transform root) {
            this.root=root;
            template=Resources.Load<Material>("PreviewSurface");
        }
        public Material Paint(Color c) {
            if(mats.TryGetValue(c,out var m))return m;
            if(template!=null)m=new Material(template);
            else {var shader=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard");m=new Material(shader);}
            if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",c);
            if(m.HasProperty("_Color"))m.SetColor("_Color",c);
            if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",.22f);
            mats[c]=m;return m;
        }
        public GameObject Part(string name,PrimitiveType shape,Vector3 p,Vector3 size,Color color,bool collision=true,Transform parent=null) {
            var o=GameObject.CreatePrimitive(shape);o.name=name;o.transform.SetParent(parent?parent:root,false);
            o.transform.localPosition=p;o.transform.localScale=size;
            o.GetComponent<Renderer>().sharedMaterial=Paint(color);
            if(!collision){var c=o.GetComponent<Collider>();if(c)c.enabled=false;}
            return o;
        }
        public GameObject Box(string name,Vector3 p,Vector3 size,Color color,bool collision=true,Transform parent=null)=>Part(name,PrimitiveType.Cube,p,size,color,collision,parent);
        public Transform Group(string name,Vector3 p,Transform parent=null){
            var o=new GameObject(name).transform;o.SetParent(parent?parent:root,false);o.localPosition=p;return o;
        }
        public TextMesh Sign(string text,Vector3 p,Vector3 rotation,float size,Color color,Transform parent=null){
            var o=Group(text,p,parent);o.localEulerAngles=rotation;var t=o.gameObject.AddComponent<TextMesh>();
            t.text=text;t.anchor=TextAnchor.MiddleCenter;t.alignment=TextAlignment.Center;
            t.fontSize=64;t.characterSize=size/64;t.color=color;return t;
        }
        public void Dispose(){foreach(var m in mats.Values)if(m)Object.Destroy(m);mats.Clear();}
    }
}
