using Maskyr.Gameplay;
using Maskyr.Rules;
using UnityEngine;
using UnityEngine.Rendering;

namespace Maskyr.Art
{
    // Procedural rigid-part prototype, not a skinned character or final rig.
    [RequireComponent(typeof(PlayerMotor))]
    public sealed class AvatarPresentation : MonoBehaviour
    {
        [SerializeField,Range(0,3)] private int archetype;
        private Transform visual,head,leftLeg,rightLeg,leftArm,rightArm,leftKnee,rightKnee,leftElbow,rightElbow;
        private Renderer[] cachedRenderers=System.Array.Empty<Renderer>();
        [SerializeField] private AvatarMaterialPalette palette;
        private double animationTime;
        private int animationIdentity;
        public void SetAnimationIdentity(int identity)
        {
            if(identity<=0)throw new System.ArgumentOutOfRangeException(nameof(identity));
            animationIdentity=identity;
        }
        private Material ownedMaterial;
        [SerializeField] private Material sharedTemplate;
        public void ConfigureMaterial(Material template)=>sharedTemplate=template;
        public void ConfigurePalette(AvatarMaterialPalette value)=>palette=value;
        private PlayerMotor motor;
        private double phase;
        private bool replicated,replicatedVisible=true;
        private float replicatedSpeed;
        public float VisualSpeed {get;private set;}
        public void ResetVisualMotion()
        {
            VisualSpeed=replicated?(replicatedVisible?replicatedSpeed:0):(motor?motor.PlanarSpeed:0);
            phase=0;
        }
        private int builtIndex=-1;
        public string ArchetypeId=>AvatarCatalog.At(archetype).Id;

        private static readonly Color[] Coats =
        {
            new Color(.55f,.20f,.16f),new Color(.20f,.37f,.55f),
            new Color(.26f,.45f,.28f),new Color(.58f,.44f,.20f)
        };
        private static readonly Color Leather=new Color(.20f,.12f,.075f);
        private static readonly Color Linen=new Color(.76f,.69f,.54f);
        private static readonly Color Skin=new Color(.66f,.46f,.34f);
        private static readonly Color Metal=new Color(.46f,.47f,.44f);

        public void SetArchetype(int index)
        {
            AvatarCatalog.At(index);
            archetype=index;
            if(Application.isPlaying && visual && builtIndex!=index) Rebuild();
        }

        public void SetReplicatedState(float speed,bool visible)
        {
            if(float.IsNaN(speed)||float.IsInfinity(speed)||speed<0)throw new System.ArgumentOutOfRangeException(nameof(speed));
            bool changed=!replicated||replicatedVisible!=visible;
            replicated=true;replicatedSpeed=speed;replicatedVisible=visible;
            if(changed)
            {
                ResetVisualMotion();
                if(visual)foreach(var renderer in cachedRenderers) renderer.enabled=visible;
            }
        }

        private void Start()
        {
            motor=GetComponent<PlayerMotor>();
            if(animationIdentity==0)animationIdentity=GetInstanceID();
            if(!visual) Rebuild();
        }

        private void Rebuild()
        {
            if(visual) { visual.gameObject.SetActive(false); Destroy(visual.gameObject); }
            var legacy=transform.Find("Placeholder character");
            if(legacy)
            {
                legacy.gameObject.SetActive(false);
                Destroy(legacy.gameObject);
            }
            if(!sharedTemplate&&!ownedMaterial)
            {
                var pipeline=GraphicsSettings.currentRenderPipeline;
                var shader=Shader.Find(pipeline && pipeline.GetType().Name.Contains("HDRenderPipeline") ?
                    "HDRP/Lit" : "Standard");
                if(shader) ownedMaterial=new Material(shader) {name="Maskyr prototype avatar material"};
            }
            builtIndex=archetype;
            visual=Pivot(transform,"Articulated avatar",Vector3.zero);
            var coat=Coats[archetype];
            Part(visual,"Torso",PrimitiveType.Capsule,new Vector3(0,.17f,0),new Vector3(.43f,.30f,.29f),coat);
            Part(visual,"Coat hem",PrimitiveType.Cylinder,new Vector3(0,-.17f,0),new Vector3(.46f,.14f,.34f),coat);
            Part(visual,"Belt",PrimitiveType.Cylinder,new Vector3(0,-.055f,0),new Vector3(.45f,.035f,.33f),Leather);
            Part(visual,"Buckle",PrimitiveType.Cube,new Vector3(0,-.055f,.17f),new Vector3(.09f,.07f,.035f),Metal);
            Part(visual,"Neck",PrimitiveType.Cylinder,new Vector3(0,.48f,0),new Vector3(.13f,.08f,.13f),Skin);
            head=Pivot(visual,"Head pivot",new Vector3(0,.48f,0));
            Part(head,"Head",PrimitiveType.Sphere,new Vector3(0,.20f,0),new Vector3(.26f,.34f,.27f),Skin);
            leftLeg=Limb(visual,"Left hip",-.12f,-.21f,false,coat,out leftKnee);
            rightLeg=Limb(visual,"Right hip",.12f,-.21f,false,coat,out rightKnee);
            leftArm=Limb(visual,"Left shoulder",-.265f,.39f,true,coat,out leftElbow);
            rightArm=Limb(visual,"Right shoulder",.265f,.39f,true,coat,out rightElbow);

            // Accessories vary by archetype, never by actor role.
            switch(archetype)
            {
                case 0:
                    Part(head,"Noble cap brim",PrimitiveType.Cylinder,new Vector3(0,.33f,0),new Vector3(.38f,.025f,.37f),Leather);
                    Part(head,"Noble cap crown",PrimitiveType.Sphere,new Vector3(0,.37f,0),new Vector3(.29f,.19f,.29f),coat);
                    Part(visual,"Linen collar",PrimitiveType.Cylinder,new Vector3(0,.43f,0),new Vector3(.28f,.035f,.27f),Linen);
                    break;
                case 1:
                    Part(head,"Alchemist cap",PrimitiveType.Sphere,new Vector3(0,.31f,-.015f),new Vector3(.30f,.23f,.30f),coat);
                    Part(visual,"Satchel",PrimitiveType.Cube,new Vector3(.23f,-.19f,.05f),new Vector3(.19f,.24f,.16f),Leather);
                    for(int i=0;i<3;i++)
                        Part(visual,"Vial "+i,PrimitiveType.Cylinder,new Vector3(-.14f+i*.075f,-.14f,.185f),new Vector3(.05f,.08f,.05f),Linen);
                    break;
                case 2:
                    Part(visual,"Leather shoulder guard L",PrimitiveType.Sphere,new Vector3(-.25f,.40f,0),new Vector3(.23f,.19f,.32f),Leather);
                    Part(visual,"Leather shoulder guard R",PrimitiveType.Sphere,new Vector3(.25f,.40f,0),new Vector3(.23f,.19f,.32f),Leather);
                    Part(visual,"Chest panel",PrimitiveType.Cube,new Vector3(0,.20f,.15f),new Vector3(.28f,.35f,.06f),Leather);
                    break;
                case 3:
                    Part(head,"Hood",PrimitiveType.Sphere,new Vector3(0,.25f,-.055f),new Vector3(.32f,.39f,.29f),coat);
                    Part(visual,"Short mantle",PrimitiveType.Cube,new Vector3(0,.08f,-.18f),new Vector3(.47f,.66f,.09f),coat);
                    break;
            }
            cachedRenderers=visual.GetComponentsInChildren<Renderer>();
            var lod=visual.gameObject.AddComponent<LODGroup>();
            var reduced=System.Array.FindAll(cachedRenderers,r=>r.name!="Buckle"&&!r.name.StartsWith("Vial ",System.StringComparison.Ordinal)&&r.name!="Cuff");
            lod.SetLODs(new[]{new LOD(.075f,cachedRenderers),new LOD(.002f,reduced)});
            lod.RecalculateBounds();
            var life=GetComponent<PracticeActor>();
            if((life && !life.Visible)||(replicated&&!replicatedVisible))
                foreach(var renderer in cachedRenderers) renderer.enabled=false;
        }

        private Transform Limb(Transform parent,string name,float x,float y,bool arm,Color coat,out Transform joint)
        {
            var pivot=Pivot(parent,name,new Vector3(x,y,0));
            if(arm)
            {
                Part(pivot,"Upper sleeve",PrimitiveType.Capsule,new Vector3(0,-.10f,0),new Vector3(.15f,.13f,.15f),coat);
                joint=Pivot(pivot,"Elbow",new Vector3(0,-.23f,0));
                Part(joint,"Lower sleeve",PrimitiveType.Capsule,new Vector3(0,-.09f,0),new Vector3(.13f,.12f,.135f),coat);
                Part(joint,"Cuff",PrimitiveType.Cylinder,new Vector3(0,-.16f,0),new Vector3(.14f,.03f,.14f),Linen);
                Part(joint,"Hand",PrimitiveType.Sphere,new Vector3(0,-.24f,0),new Vector3(.105f,.15f,.105f),Skin);
            }
            else
            {
                Part(pivot,"Thigh",PrimitiveType.Capsule,new Vector3(0,-.16f,0),new Vector3(.19f,.20f,.19f),Leather);
                joint=Pivot(pivot,"Knee",new Vector3(0,-.33f,0));
                Part(joint,"Shin",PrimitiveType.Capsule,new Vector3(0,-.13f,0),new Vector3(.155f,.18f,.16f),Leather);
                Part(joint,"Boot",PrimitiveType.Cube,new Vector3(0,-.30f,.045f),new Vector3(.17f,.19f,.28f),Leather);
            }
            return pivot;
        }

        private static Transform Pivot(Transform parent,string name,Vector3 position)
        {
            var item=new GameObject(name).transform;
            item.SetParent(parent,false);item.localPosition=position;return item;
        }

        private void Part(Transform parent,string name,PrimitiveType type,Vector3 position,Vector3 scale,Color color)
        {
            var item=GameObject.CreatePrimitive(type);
            item.name=name;item.transform.SetParent(parent,false);
            item.transform.localPosition=position;item.transform.localScale=scale;
            var collider=item.GetComponent<Collider>();
            collider.enabled=false;Destroy(collider);
            var renderer=item.GetComponent<Renderer>();
            Material partMaterial=null;
            if(palette)
                partMaterial=color==Leather?palette.leather:color==Linen?palette.linen:
                    color==Skin?palette.skin:color==Metal?palette.metal:palette.cloth;
            if(partMaterial)renderer.sharedMaterial=partMaterial;
            else if(sharedTemplate)renderer.sharedMaterial=sharedTemplate;
            else if(ownedMaterial)renderer.sharedMaterial=ownedMaterial;
            var block=new MaterialPropertyBlock();
            block.SetColor("_Color",color);block.SetColor("_BaseColor",color);
            renderer.SetPropertyBlock(block);
        }

        private void LateUpdate()
        {
            if(!visual || !motor || (replicated&&!replicatedVisible)) return;
            float targetSpeed=replicated?replicatedSpeed:motor.PlanarSpeed;
            VisualSpeed=VisualSpeedRules.Approach(VisualSpeed,targetSpeed,Time.deltaTime);
            float speed=VisualSpeed;
            phase=GaitRules.Advance(phase,speed,Time.deltaTime);
            var pose=GaitRules.Sample(speed,phase);
            animationTime+=Time.deltaTime;
            var secondary=ArticulatedGait.Sample(speed,phase,animationTime);
            var idle=IdleGestureRules.Sample(animationIdentity,animationTime,speed);
            visual.localPosition=Vector3.up*(pose.Bob+secondary.Breath);
            visual.localRotation=Quaternion.Euler(0,secondary.BodyYaw,idle.BodyRoll);
            head.localRotation=Quaternion.Euler(0,idle.HeadYaw,0);
            leftKnee.localRotation=Quaternion.Euler(-secondary.LeftKnee,0,0);
            rightKnee.localRotation=Quaternion.Euler(-secondary.RightKnee,0,0);
            leftElbow.localRotation=Quaternion.Euler(-secondary.LeftElbow,0,0);
            rightElbow.localRotation=Quaternion.Euler(-secondary.RightElbow,0,0);
            leftLeg.localRotation=Quaternion.Euler(pose.LegDegrees,0,0);
            rightLeg.localRotation=Quaternion.Euler(-pose.LegDegrees,0,0);
            leftArm.localRotation=Quaternion.Euler(pose.ArmDegrees+idle.ShoulderPitch,0,0);
            rightArm.localRotation=Quaternion.Euler(-pose.ArmDegrees-idle.ShoulderPitch,0,0);
        }

        private void OnDestroy()
        { if(ownedMaterial) Destroy(ownedMaterial); }
    }
}
