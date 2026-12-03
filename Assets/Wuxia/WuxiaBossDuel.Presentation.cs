using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class WuxiaBossDuel
    {
        AudioSource effects;
        readonly AudioClip[] cues=new AudioClip[8];
        [SerializeField] Font hudFont;
        static readonly Color Paper=Palette.Hex("D9D5CB"), Ink=Palette.Hex("25282D"),
            Red=Palette.Hex("982F31"), Gold=Palette.Hex("D99A4B");
        void InitAudio()
        {
            var music=gameObject.AddComponent<AudioSource>();
            music.clip=Resources.Load<AudioClip>("Wuxia/WaterCourt"); music.loop=true; music.volume=.43f; music.Play();
            effects=gameObject.AddComponent<AudioSource>();
            var random=new System.Random(12);
            int[] pitches={180,660,360,160,830,1250,115,90};
            for(int c=0;c<cues.Length;c++)
            {
                var samples=new float[5500];
                for(int i=0;i<samples.Length;i++)
                {
                    float t=i/22050f;
                    float noise=(float)random.NextDouble()*2-1;
                    samples[i]=Mathf.Exp(-t*(c==5?15:23))*(.18f*noise+.25f*Mathf.Sin(2*Mathf.PI*pitches[c]*t*(1-t)));
                }
                cues[c]=AudioClip.Create("剑声 "+c,samples.Length,1,22050,false);
                cues[c].SetData(samples,0);
            }
        }
        void Sound(int cue){effects.PlayOneShot(cues[cue],.55f);}
        void OnDestroy(){foreach(var clip in cues) if(clip) Destroy(clip);}
        void Bar(Rect rect,float ratio,Color color)
        {
            GUI.color=Ink; GUI.DrawTexture(rect,Texture2D.whiteTexture);
            rect.x+=2; rect.y+=2; rect.height-=4; rect.width=(rect.width-4)*Mathf.Clamp01(ratio);
            GUI.color=color; GUI.DrawTexture(rect,Texture2D.whiteTexture); GUI.color=Color.white;
        }
        void Label(Rect rect,string value,int size,Color color,TextAnchor anchor)
        {
            var style=new GUIStyle(GUI.skin.label){font=hudFont,fontSize=size,alignment=anchor};
            style.normal.textColor=Ink;
            var shadow=rect; shadow.position+=Vector2.one*1.5f; GUI.Label(shadow,value,style);
            style.normal.textColor=color; GUI.Label(rect,value,style);
        }
        static void Backing(Rect panel)
        {
            GUI.color=new Color(.07f,.085f,.095f,.78f);
            GUI.DrawTexture(panel,Texture2D.whiteTexture); GUI.color=Color.white;
        }
        void OnGUI()
        {
            if(hero==null) return;
            var matrix=GUI.matrix;
            float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float w=Screen.width/scale,h=Screen.height/scale;
            Backing(new Rect(52,32,193,49)); Backing(new Rect(w/2-162,31,324,53));
            Backing(new Rect(w-409,h-94,360,58));
            Label(new Rect(60,31,180,33),"少 年",19,Paper,TextAnchor.MiddleLeft);
            Bar(new Rect(60,68,178,9),(float)rules.Health/rules.MaxHealth,Paper);
            Label(new Rect(w/2-155,28,310,37),"寒 江 客",25,Paper,TextAnchor.MiddleCenter);
            Bar(new Rect(w/2-155,69,310,10),(float)bossHP/MaxBossHP,Red);
            if(state==BossState.Windup&&!rules.Dead&&!rules.Won)
                Label(new Rect(w/2-150,88,300,40),(moveIndex==2?"危 · 闪避":"◇ · 可弹")+"   "+Names[moveIndex],22,moveIndex==2?Red:Gold,TextAnchor.MiddleCenter);
            if(feedbackTime>0) Label(new Rect(w/2-75,h*.38f,150,65),feedback,32,Gold,TextAnchor.MiddleCenter);
            Label(new Rect(w-520,h-96,460,58),"WASD  移动      空格  闪避\nJ / 左键  轻斩      K  重斩      L  格挡 / 弹反",17,Paper,TextAnchor.MiddleRight);
            if(rules.Won||rules.Dead)
                Label(new Rect(w/2-180,h/2-60,360,120),(rules.Won?"胜  ·  剑定寒江":"败  ·  再试锋芒")+"\nR   再战",32,Paper,TextAnchor.MiddleCenter);
            GUI.matrix=matrix;
        }
    }
}
