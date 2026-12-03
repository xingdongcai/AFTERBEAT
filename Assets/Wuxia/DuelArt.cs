using System.Collections.Generic;
using UnityEngine;

namespace MidnightMusicRoom
{
    // Elliptical rings describe cloth, stone and carved wood in metres (height, X radius, Z radius).
    internal sealed class DuelArt : MonoBehaviour
    {
        readonly List<Object> owned = new();
        internal Material ink, stone, slate, wood, red, leaves, white, skin, gold, steel, water, lamp;
        internal static Vector3 V(float x, float y, float z) => new(x,y,z);
        internal static Transform Node(string name, Transform parent, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }
        Material Mat(string name,string hex,float glow=0)
        {
            var m=PrimitiveFactory.Material(name,Palette.Hex(hex),glow);
            owned.Add(m);
            return m;
        }
        internal void Prepare()
        {
            ink=Mat("烟墨","25282D"); stone=Mat("青石","59636B"); slate=Mat("湿石","49545A");
            wood=Mat("老木","463934"); red=Mat("朱砂","982F31"); leaves=Mat("枫红","AC4336");
            white=Mat("月白","D9D5CB"); skin=Mat("肤色","C3967D"); gold=Mat("古铜","A78550");
            steel=Mat("剑锋","ABB9BE"); steel.SetFloat("_Metallic",.65f);
            water=Mat("池水","53686F"); water.SetFloat("_Smoothness",.86f);
            lamp=Mat("灯纸","FFBB68",1.8f);
        }
        internal static Transform Box(string name,Transform parent,Vector3 at,Vector3 scale,Material mat,bool solid=false)
            => PrimitiveFactory.Create(name,PrimitiveType.Cube,parent,at,scale,mat,solid).transform;
        internal Transform Form(string name,Transform parent,Vector3 at,Material mat,int sides,params Vector3[] rings)
        {
            var t=Node(name,parent,at);
            var vertices=new List<Vector3>(); var triangles=new List<int>();
            foreach(var r in rings)
                for(int j=0;j<sides;j++)
                {
                    float a=j*2*Mathf.PI/sides;
                    vertices.Add(V(r.y*Mathf.Sin(a),r.x,r.z*Mathf.Cos(a)));
                }
            for(int i=0;i<rings.Length-1;i++)
                for(int j=0;j<sides;j++)
                {
                    int a=i*sides+j,b=i*sides+(j+1)%sides;
                    triangles.AddRange(new[]{a,b,a+sides,b,b+sides,a+sides});
                }
            int top=(rings.Length-1)*sides;
            for(int j=1;j<sides-1;j++) triangles.AddRange(new[]{0,j+1,j,top,top+j,top+j+1});
            var mesh=new Mesh {name=name};
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles,0); mesh.RecalculateNormals();
            owned.Add(mesh);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mat;
            return t;
        }
        internal Material mist;
        void WaterSurface(Transform court)
        {
            const int size=64;
            var normal=new Texture2D(size,size,TextureFormat.RGBA32,true,true){name="流水法线",wrapMode=TextureWrapMode.Repeat};
            var colors=new Color[size*size];
            for(int y=0;y<size;y++) for(int x=0;x<size;x++)
            {
                float u=x*2*Mathf.PI/size,v=y*2*Mathf.PI/size;
                float nx=.5f+.045f*Mathf.Cos(u+3*v+.6f*Mathf.Sin(u));
                float ny=.5f+.055f*Mathf.Sin(v*4+Mathf.Cos(u));
                colors[y*size+x]=new Color(nx,ny,1,nx);
            }
            normal.SetPixels(colors);normal.Apply(true,true);owned.Add(normal);
            water.EnableKeyword("_NORMALMAP"); water.SetTexture("_BumpMap",normal);
            water.SetTextureScale("_BaseMap",new Vector2(5,5));
            Box("浅水庭",court,V(0,-.009f,-3.6f),V(13.9f,.025f,8.2f),water);
            mist=Mat("浮光","A4B1B1",.12f);
        }
        void Update(){if(water)water.SetTextureOffset("_BaseMap",new Vector2(Time.time*.022f,Time.time*.012f));}
        internal void Court()
        {
            var court=Node("临水台",transform,Vector3.zero);
            Box("台基",court,V(0,-.37f,0),V(14,.66f,18),slate,true);
            for(int x=0;x<7;x++) for(int z=0;z<9;z++)
                Box("石板",court,V(x*2-6,-.045f,z*2-8),V(1.985f,.09f,1.985f),(x*3+z)%5==1?slate:stone);
            Box("池水",court,V(0,-.52f,0),V(100,.12f,100),water);
            WaterSurface(court);
            var rng=new System.Random(415);
            for(int side=-1;side<=1;side+=2)
            {
                for(int i=0;i<3;i++)
                    Box("石阶",court,V(0,-.14f-i*.14f,side*(9.3f+i*.55f)),V(6,.28f,.56f),stone);
                for(int z=-7;z<9;z+=7) Lantern(court,V(side*7.3f,-.45f,z));
                Tree(court,V(side*9.4f,-.47f,side*4),side,rng);
                var flag=Node("战旗",court,V(side*7.8f,-.45f,7));
                Box("旗杆",flag,V(0,2,0),V(.09f,4,.09f),wood);
                Box("横梁",flag,V(.3f,3.86f,0),V(1.1f,.07f,.07f),gold);
                Box("旗面",flag,V(.38f,3.02f,0),V(.72f,1.55f,.035f),red);
                for(int i=0;i<17;i++)
                {
                    float z=i*2.5f-18,x=side*(11+(float)rng.NextDouble()*10);
                    var rock=Form("山石",court,V(x,-.6f,z),i%2==0?slate:stone,7,V(0,1.8f,1.5f),V(.7f,1.9f,1.4f),V(2.1f,.6f,.7f),V(2.35f,.23f,.37f));
                    rock.localScale*=.45f+(float)rng.NextDouble()*1.8f;
                    rock.Rotate(0,i*63,i%3*9);
                }
            }
            for(int i=0;i<9;i++)
            {
                var ridge=Form("远岸",court,V((i-4)*7.3f,-1,26+i%3*2),slate,7,
                    V(0,7,4),V(1.4f,6,3.6f),V(3.4f,3.2f,2.3f),V(4.7f,.7f,.5f));
                ridge.localScale=V(1,.7f+(float)rng.NextDouble()*1.1f,1);
                ridge.Rotate(0,i*27,i%2==0?12:-18);
            }
            RenderSettings.fog=true; RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogDensity=.038f; RenderSettings.fogColor=Palette.Hex("A7ADB0");
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=Palette.Hex("B2B9C2");
            var sun=Node("冷天光",court,Vector3.zero).gameObject.AddComponent<Light>();
            sun.type=LightType.Directional; sun.color=Palette.Hex("DEE9F6"); sun.intensity=1.45f;
            sun.transform.rotation=Quaternion.Euler(48,-35,0); sun.shadows=LightShadows.Soft;
        }
        void Lantern(Transform parent,Vector3 at)
        {
            var t=Node("宫灯",parent,at);
            Form("石座",t,Vector3.zero,slate,8,V(0,.52f,.52f),V(.25f,.46f,.46f),V(.32f,.22f,.22f),V(1,.19f,.19f),V(1.08f,.4f,.4f));
            Form("灯芯",t,V(0,1.09f,0),lamp,8,V(0,.28f,.28f),V(.63f,.3f,.3f));
            for(int j=0;j<4;j++) Box("窗棂",t,V(j%2==0?-.22f:.22f,1.4f,j<2?-.22f:.22f),V(.04f,.66f,.04f),wood);
            Form("灯檐",t,V(0,1.73f,0),ink,8,V(0,.48f,.48f),V(.09f,.37f,.37f),V(.28f,.13f,.13f),V(.36f,.04f,.04f));
            var light=Node("灯光",t,V(0,1.43f,0)).gameObject.AddComponent<Light>();
            light.type=LightType.Point; light.color=Palette.Hex("FFB45E"); light.range=5; light.intensity=4;
        }
        void Tree(Transform parent,Vector3 at,int side,System.Random rng)
        {
            var tree=Node("古枫",parent,at);
            var trunk=Form("树干",tree,Vector3.zero,wood,9,V(0,.9f,.7f),V(.6f,.52f,.48f),V(2.4f,.37f,.31f),V(3.9f,.17f,.2f));
            trunk.Rotate(0,0,side*15);
            for(int i=0;i<13;i++)
            {
                float a=i*2.4f, r=1.1f+(float)rng.NextDouble()*2.1f;
                var start=V(-side*.7f,2.8f,0);
                var end=V(-side+Mathf.Cos(a)*r,4.2f+(float)rng.NextDouble()*1.5f,Mathf.Sin(a)*r);
                var branch=Form("枝",tree,start,wood,7,V(0,.18f,.16f),V((end-start).magnitude,.05f,.05f));
                branch.localRotation=Quaternion.FromToRotation(Vector3.up,end-start);
                Canopy(tree,end,i%3==0?red:leaves,rng);
            }
        }
        void Canopy(Transform tree,Vector3 at,Material color,System.Random rng)
        {
            var points=new List<Vector3>(); var indices=new List<int>();
            float Rand()=>(float)rng.NextDouble();
            for(int i=0;i<440;i++)
            {
                float angle=Rand()*2*Mathf.PI, r=Mathf.Sqrt(Rand());
                Vector3 center=V(Mathf.Cos(angle)*r*1.7f,(1-r)*.48f+(Rand()-.5f)*.55f,Mathf.Sin(angle)*r*1.4f);
                float size=.08f+Rand()*.12f;
                Vector3 axis=V(Mathf.Cos(angle),Rand()-.3f,Mathf.Sin(angle))*size;
                Vector3 width=V(-Mathf.Sin(angle),.25f+Rand()*.6f,Mathf.Cos(angle))*size*.75f;
                int n=points.Count;
                points.AddRange(new[]{center-axis,center-width,center+axis,center+width,center+Vector3.up*size*.35f});
                for(int j=0;j<4;j++) indices.AddRange(new[]{n+j,n+4,n+(j+1)%4,n+(j+1)%4,n+4,n+j});
            }
            var mesh=new Mesh{name="枫叶簇"}; mesh.SetVertices(points);mesh.SetTriangles(indices,0);
            var normals=new Vector3[points.Count];
            for(int i=0;i<normals.Length;i++) normals[i]=(Vector3.up+points[i]*.24f).normalized;
            mesh.normals=normals;owned.Add(mesh);
            var crown=Node("枫叶簇",tree,at);
            crown.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            crown.gameObject.AddComponent<MeshRenderer>().sharedMaterial=color;
        }
        void OnDestroy(){foreach(var obj in owned) if(obj) Destroy(obj);}
    }
}
