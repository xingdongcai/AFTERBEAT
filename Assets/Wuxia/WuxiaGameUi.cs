using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MidnightMusicRoom
{
    public enum WuxiaUiScreen { Title, Playing, Paused, Controls, Settings, ConfirmTitle, ConfirmQuit, Story, Victory, Defeat }

    [Serializable]
    public struct WuxiaUiSnapshot
    {
        public int health, maxHealth, bossHealth, bossMaxHealth;
        public bool won, dead, bossTelegraph, bossUnblockable;
        public string bossMoveName, transientFeedback;
        public float feedbackRemaining;
    }

    [Serializable]
    public struct WuxiaUiVolumes
    {
        public float master, effects, music, ambience, ui;
        public static WuxiaUiVolumes Default => new WuxiaUiVolumes { master = 1f, effects = 1f, music = 1f, ambience = 1f, ui = 1f };
    }

    /// <summary>Presentation only. The host owns combat, time scale, input bindings and audio.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class WuxiaGameUi : MonoBehaviour
    {
        const string Root = "Wuxia/UI/Zhaoye/";
        static readonly Color Paper = Hex("D9D5CB"), Ink = Hex("25282D"), Red = Hex("982F31"), Gold = Hex("D99A4B"), Muted = Hex("A7ADB0");
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        readonly Dictionary<int, GUIStyle> typeStyles = new Dictionary<int, GUIStyle>();
        GUIStyle volumeTrack, volumeThumb;
        Font brush, sans;
        Material imageMaterial;
        bool imageMaterialChecked;
        Action start, returnTitle, restart;
        Action<bool> pause;
        Action<string> cue;
        Func<WuxiaUiSnapshot> snapshot;
        Func<string, string> binding;
        Func<WuxiaUiVolumes> readVolumes;
        Action<WuxiaUiVolumes> writeVolumes;
        WuxiaUiVolumes volumes = WuxiaUiVolumes.Default;
        WuxiaUiScreen origin = WuxiaUiScreen.Paused, confirmOrigin = WuxiaUiScreen.Paused;
        int selected, transitionFrame = -1;
        bool initialized, mouseMoved;
        public WuxiaUiScreen ScreenState { get; private set; } = WuxiaUiScreen.Title;
        public bool BlocksGameplay => ScreenState != WuxiaUiScreen.Playing;
        public bool AcceptsGameplayInput => initialized && !BlocksGameplay && Time.frameCount > transitionFrame;

        public void Initialize(Action startDuel, Action<bool> setPaused, Action returnToTitle, Action restartDuel,
            Func<WuxiaUiSnapshot> readSnapshot, Action<string> playUiCue = null, Func<string, string> readBinding = null,
            Func<WuxiaUiVolumes> getVolumes = null, Action<WuxiaUiVolumes> setVolumes = null)
        {
            start = startDuel; pause = setPaused; returnTitle = returnToTitle; restart = restartDuel;
            snapshot = readSnapshot; cue = playUiCue; binding = readBinding; readVolumes = getVolumes; writeVolumes = setVolumes;
            brush = Resources.Load<Font>(Root + "MaShanZheng-Regular");
            sans = Resources.Load<Font>(Root + "NotoSansSC-Regular");
            initialized = true;
            ShowTitle();
        }

        public void ShowTitle() => SetScreen(WuxiaUiScreen.Title);
        public void ShowPlaying() => SetScreen(WuxiaUiScreen.Playing);
        public void ShowPause() { if (ScreenState == WuxiaUiScreen.Playing) { Sound("pause"); SetScreen(WuxiaUiScreen.Paused); } }
        public void ShowControls() { origin = ScreenState; SetScreen(WuxiaUiScreen.Controls); }
        public void ShowSettings() { origin = ScreenState; volumes = readVolumes != null ? readVolumes() : volumes; SetScreen(WuxiaUiScreen.Settings); }
        void SetScreen(WuxiaUiScreen next)
        {
            ScreenState = next; selected = 0; transitionFrame = Time.frameCount;
            pause?.Invoke(next != WuxiaUiScreen.Playing);
            Cursor.visible = true; Cursor.lockState = CursorLockMode.None;
        }
        void Sound(string name) => cue?.Invoke(name);
        string Binding(string id)
        {
            string value = binding?.Invoke(id);
            if (!string.IsNullOrEmpty(value)) return value;
            switch (id) { case "move": return "WASD"; case "light": return "J / 左键"; case "heavy": return "K / 右键"; case "guard": return "L / 左 Shift"; case "dodge": return "Space"; case "pause": return "Esc"; case "restart": return "R"; default: return id; }
        }
        WuxiaUiSnapshot Read() => snapshot != null ? snapshot() : new WuxiaUiSnapshot { health = 10, maxHealth = 10, bossHealth = 21, bossMaxHealth = 21 };
        int OptionCount()
        {
            switch (ScreenState) { case WuxiaUiScreen.Title: case WuxiaUiScreen.Paused: return 4;
                case WuxiaUiScreen.Victory: case WuxiaUiScreen.Defeat: case WuxiaUiScreen.ConfirmTitle: case WuxiaUiScreen.ConfirmQuit: return 2;
                case WuxiaUiScreen.Settings: return 6; case WuxiaUiScreen.Playing: return 0; default: return 1; }
        }
        void Update()
        {
            if (!initialized) return;
            var k = Keyboard.current; var pad = Gamepad.current;
            mouseMoved = Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > .1f;
            if (ScreenState == WuxiaUiScreen.Playing)
            {
                var data = Read();
                if (data.won || data.dead) { SetScreen(data.won ? WuxiaUiScreen.Victory : WuxiaUiScreen.Defeat); return; }
            }
            bool escape = (k != null && k.escapeKey.wasPressedThisFrame) || (pad != null && (pad.startButton.wasPressedThisFrame || (BlocksGameplay && pad.buttonEast.wasPressedThisFrame)));
            if (escape) { Back(); return; }
            if (!BlocksGameplay) return;
            bool up = (k != null && k.upArrowKey.wasPressedThisFrame) || (pad != null && pad.dpad.up.wasPressedThisFrame);
            bool down = (k != null && k.downArrowKey.wasPressedThisFrame) || (pad != null && pad.dpad.down.wasPressedThisFrame);
            bool left = (k != null && k.leftArrowKey.wasPressedThisFrame) || (pad != null && pad.dpad.left.wasPressedThisFrame);
            bool right = (k != null && k.rightArrowKey.wasPressedThisFrame) || (pad != null && pad.dpad.right.wasPressedThisFrame);
            if (up || down) { selected = (selected + (up ? -1 : 1) + OptionCount()) % OptionCount(); Sound("navigate"); }
            if (ScreenState == WuxiaUiScreen.Settings && selected < 5 && (left || right)) { AdjustVolume(selected, right ? .05f : -.05f); Sound("navigate"); }
            else if ((ScreenState == WuxiaUiScreen.ConfirmTitle || ScreenState == WuxiaUiScreen.ConfirmQuit) && (left || right)) { selected = 1 - selected; Sound("navigate"); }
            if ((k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)) || (pad != null && pad.buttonSouth.wasPressedThisFrame)) Activate(selected);
        }
        void Back()
        {
            switch (ScreenState)
            {
                case WuxiaUiScreen.Playing: ShowPause(); break;
                case WuxiaUiScreen.Paused: Sound("resume"); ShowPlaying(); break;
                case WuxiaUiScreen.Controls: case WuxiaUiScreen.Settings: Sound("back"); SetScreen(origin); break;
                case WuxiaUiScreen.Story: Sound("back"); ShowTitle(); break;
                case WuxiaUiScreen.ConfirmTitle: case WuxiaUiScreen.ConfirmQuit: Sound("back"); SetScreen(confirmOrigin); break;
                case WuxiaUiScreen.Victory: case WuxiaUiScreen.Defeat: ConfirmTitle(); break;
            }
        }
        void ConfirmTitle() { confirmOrigin = ScreenState; SetScreen(WuxiaUiScreen.ConfirmTitle); }
        void Activate(int index)
        {
            if (Time.frameCount == transitionFrame) return;
            Sound("confirm");
            switch (ScreenState)
            {
                case WuxiaUiScreen.Title:
                    if (index == 0) { start?.Invoke(); ShowPlaying(); }
                    else if (index == 1) ShowControls();
                    else if (index == 2) SetScreen(WuxiaUiScreen.Story);
                    else { confirmOrigin = ScreenState; SetScreen(WuxiaUiScreen.ConfirmQuit); }
                    break;
                case WuxiaUiScreen.Paused:
                    if (index == 0) { Sound("resume"); ShowPlaying(); }
                    else if (index == 1) ShowControls(); else if (index == 2) ShowSettings(); else ConfirmTitle();
                    break;
                case WuxiaUiScreen.Controls: case WuxiaUiScreen.Story: Back(); break;
                case WuxiaUiScreen.Settings: if (index == 5) Back(); break;
                case WuxiaUiScreen.ConfirmTitle:
                    if (index == 0) Back(); else { returnTitle?.Invoke(); ShowTitle(); }
                    break;
                case WuxiaUiScreen.ConfirmQuit:
                    if (index == 0) Back(); else Quit();
                    break;
                case WuxiaUiScreen.Victory: case WuxiaUiScreen.Defeat:
                    if (index == 0) { restart?.Invoke(); ShowPlaying(); } else ConfirmTitle();
                    break;
            }
        }
        static void Quit()
        {
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #else
            Application.Quit();
            #endif
        }
        void AdjustVolume(int index, float delta) => SetVolume(index, Volume(index) + delta);
        float Volume(int index) { switch (index) { case 0: return volumes.master; case 1: return volumes.music; case 2: return volumes.effects; case 3: return volumes.ambience; default: return volumes.ui; } }
        void SetVolume(int index, float value)
        {
            value = Mathf.Clamp01(value);
            switch (index) { case 0: volumes.master = value; break; case 1: volumes.music = value; break; case 2: volumes.effects = value; break; case 3: volumes.ambience = value; break; default: volumes.ui = value; break; }
            writeVolumes?.Invoke(volumes);
        }
        static Color Hex(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }
        Texture2D Texture(string name)
        {
            if (!textures.TryGetValue(name, out var value)) { value = Resources.Load<Texture2D>(Root + name); textures[name] = value; }
            return value;
        }
        void Image(Rect r, string name, Color? tint = null, ScaleMode mode = ScaleMode.StretchToFill)
        {
            if (Event.current.type != EventType.Repaint) return;
            var t = Texture(name); if (!t) return;
            if (!imageMaterialChecked)
            {
                imageMaterialChecked = true;
                var shader = Resources.Load<Shader>(Root + "ZhaoyeUiTexture");
                if (shader && shader.isSupported)
                    imageMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                else Debug.LogError("ZHAOYE UI: missing or unsupported ZhaoyeUiTexture shader.", this);
            }
            if (!imageMaterial || r.width <= 0 || r.height <= 0) return;
            var uv = new Rect(0, 0, 1, 1);
            float sourceAspect = (float)t.width / t.height, targetAspect = r.width / r.height;
            if (mode == ScaleMode.ScaleAndCrop)
            {
                if (sourceAspect > targetAspect) { uv.width = targetAspect / sourceAspect; uv.x = (1 - uv.width) * .5f; }
                else { uv.height = sourceAspect / targetAspect; uv.y = (1 - uv.height) * .5f; }
            }
            else if (mode == ScaleMode.ScaleToFit)
            {
                if (sourceAspect > targetAspect) { float height = r.width / sourceAspect; r.y += (r.height - height) * .5f; r.height = height; }
                else { float width = r.height * sourceAspect; r.x += (r.width - width) * .5f; r.width = width; }
            }
            // Apply this UI's scale/translation exactly once. DrawTexture takes physical
            // screen pixels; temporarily remove GUI.matrix to avoid an implicit second transform.
            var matrix = GUI.matrix;
            Vector3 min = matrix.MultiplyPoint3x4(new Vector3(r.xMin, r.yMin, 0));
            Vector3 max = matrix.MultiplyPoint3x4(new Vector3(r.xMax, r.yMax, 0));
            r = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            Color color = tint ?? Color.white;
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) color = color.linear;
            GUI.matrix = Matrix4x4.identity;
            try { Graphics.DrawTexture(r, t, uv, 0, 0, 0, 0, color, imageMaterial, 0); }
            finally { GUI.matrix = matrix; }
        }
        void OnDestroy() { if (imageMaterial) Destroy(imageMaterial); }
        static void Fill(Rect r, Color color)
        {
            // GUIStyle text already handles display color correctly; only the white-texture
            // tint needs linear input before the framebuffer's linear-to-sRGB conversion.
            GUI.color = QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color;
            GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white;
        }
        void Text(Rect r, string value, int size, Color? color = null, bool calligraphy = false, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            int key = size * 2 + (calligraphy ? 1 : 0);
            if (!typeStyles.TryGetValue(key, out var style)) { style = new GUIStyle(GUI.skin.label) { font = calligraphy && brush ? brush : sans, fontSize = size, wordWrap = true, padding = new RectOffset(0,0,0,0) }; typeStyles[key] = style; }
            style.normal.textColor = color ?? Paper; style.alignment = anchor; GUI.Label(r, value ?? "", style);
        }
        void Key(Rect r, string key) { Image(r, "keycap"); Text(r, key, 21, Paper, false, TextAnchor.MiddleCenter); }
        bool Button(Rect r, int index, string label, string subtitle = null, bool compact = false)
        {
            if (mouseMoved && r.Contains(Event.current.mousePosition) && selected != index) { selected = index; Sound("navigate"); }
            bool focused = selected == index;
            Image(r, focused ? "menu-focus" : "menu-default");
            Text(new Rect(r.x + 52, r.y + (subtitle == null ? 0 : -12), r.width - 65, r.height), label, compact ? 29 : 38, focused ? Gold : Paper, true);
            if (subtitle != null) Text(new Rect(r.x + 54, r.y + 51, r.width - 65, 26), subtitle, 16, Muted);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { Activate(index); return true; } return false;
        }
        void Rule(float x, float y, float width = 80) => Fill(new Rect(x,y,width,2),Gold);
        void Footer(string left, string right)
        { Text(new Rect(96,980,700,46),left,20,Muted); Text(new Rect(780,980,1044,46),right,20,Muted,false,TextAnchor.MiddleRight); }

        void OnGUI()
        {
            if (!initialized) return;
            var matrix = GUI.matrix; var color = GUI.color; int depth = GUI.depth; GUI.depth = -80;
            float scale = Mathf.Min(UnityEngine.Screen.width / 1920f, UnityEngine.Screen.height / 1080f);
            float offsetX = (UnityEngine.Screen.width - 1920*scale)*.5f;
            GUI.matrix = Matrix4x4.identity;
            DrawWindowBacking(scale, offsetX);
            GUI.matrix = Matrix4x4.TRS(new Vector3(offsetX,(UnityEngine.Screen.height - 1080*scale)*.5f,0),Quaternion.identity,new Vector3(scale,scale,1));
            switch (ScreenState)
            {
                case WuxiaUiScreen.Title: DrawTitle(); break;
                case WuxiaUiScreen.Playing: DrawHud(); break;
                case WuxiaUiScreen.Paused: DrawPause(); break;
                case WuxiaUiScreen.Controls: DrawControls(); break;
                case WuxiaUiScreen.Settings: DrawSettings(); break;
                case WuxiaUiScreen.Story: DrawStory(); break;
                case WuxiaUiScreen.ConfirmTitle: case WuxiaUiScreen.ConfirmQuit: DrawConfirmation(); break;
                case WuxiaUiScreen.Victory: case WuxiaUiScreen.Defeat: DrawResult(); break;
            }
            GUI.matrix = matrix; GUI.color = color; GUI.depth = depth;
        }
        void DrawWindowBacking(float scale, float offsetX)
        {
            // Backdrops use physical window dimensions; only content uses the 16:9 design grid.
            var window = new Rect(0,0,UnityEngine.Screen.width,UnityEngine.Screen.height);
            switch (ScreenState)
            {
                case WuxiaUiScreen.Title: Fill(window,Ink); break;
                case WuxiaUiScreen.Paused:
                    Fill(window,new Color(.05f,.07f,.09f,.55f));
                    Fill(new Rect(0,0,offsetX+740*scale,UnityEngine.Screen.height),new Color(.1f,.12f,.14f,.91f));
                    break;
                case WuxiaUiScreen.Story:
                    Fill(window,Ink);
                    Fill(window,new Color(.1f,.13f,.15f,.97f));
                    break;
                case WuxiaUiScreen.Controls: case WuxiaUiScreen.Settings:
                    Fill(window,new Color(.1f,.13f,.15f,.97f)); break;
                case WuxiaUiScreen.ConfirmTitle: case WuxiaUiScreen.ConfirmQuit:
                    Fill(window,new Color(.04f,.06f,.08f,.86f)); break;
                case WuxiaUiScreen.Victory: case WuxiaUiScreen.Defeat:
                    Fill(window,new Color(.04f,.06f,.08f,.7f)); break;
            }
        }
        void DrawTitle()
        {
            Image(new Rect(0,0,1920,1080),"title-background",null,ScaleMode.ScaleAndCrop);
            Text(new Rect(154,130,600,38),"一 剑 入 夜     —     万 灯 无 声",20,Muted);
            Image(new Rect(148,202,460,260),"logo-zhaoye");
            Text(new Rect(154,447,450,38),"Z H A O Y E",23,Muted,false,TextAnchor.MiddleCenter);
            Text(new Rect(154,508,450,48),"水 庭 问 剑",32,Paper,true,TextAnchor.MiddleCenter);
            string[] labels={"开始游戏","操作指南","江湖旧事","退出游戏"};
            for(int i=0;i<4;i++)if(Button(new Rect(154,594+i*82,480,74),i,labels[i]))return;
            Footer("序章 · 水庭", "↑ ↓ 选择     Enter 确认");
        }
        void DrawHud()
        {
            var d=Read();
            Image(new Rect(96,64,86,86),"sword-seal");
            Text(new Rect(202,64,290,40),"沈照",32,Paper,true);
            Text(new Rect(340,67,152,34),d.health+" / "+d.maxHealth,18,Muted,false,TextAnchor.MiddleRight);
            DrawBar(new Rect(202,119,290,22),d.maxHealth>0?(float)d.health/d.maxHealth:0,d.health<=3?Red:Paper);
            Text(new Rect(630,55,660,32),"守 灯 人",18,Muted,false,TextAnchor.MiddleCenter);
            Text(new Rect(630,88,660,55),"寒 江 客",42,Paper,true,TextAnchor.MiddleCenter);
            DrawBar(new Rect(630,161,660,20),d.bossMaxHealth>0?(float)d.bossHealth/d.bossMaxHealth:0,Red);
            Text(new Rect(1570,69,254,42),Binding("pause")+"  暂停",20,Paper,false,TextAnchor.MiddleRight);
            if(d.bossTelegraph)Text(new Rect(610,198,700,54),(d.bossUnblockable?"危 · 闪避   ":"◇ · 可弹   ")+d.bossMoveName,28,d.bossUnblockable?new Color(.9f,.45f,.43f):Gold,true,TextAnchor.MiddleCenter);
            if(d.feedbackRemaining>0&&!string.IsNullOrEmpty(d.transientFeedback))
            {
                Color feedbackColor=d.transientFeedback=="伤"||d.transientFeedback=="破"?new Color(.9f,.45f,.43f):d.transientFeedback=="弹"?Gold:Paper;
                Text(new Rect(850,365,220,100),d.transientFeedback,62,feedbackColor,true,TextAnchor.MiddleCenter);
            }
            string[] names={"轻斩","重斩","格挡 / 弹反","闪避"},ids={"light","heavy","guard","dodge"};
            for(int i=0;i<4;i++)
            {
                float x=1290+i*134;Image(new Rect(x+20,836,72,72),"icon-"+ids[i]);
                Text(new Rect(x-10,914,136,36),names[i],21,Paper,false,TextAnchor.MiddleCenter);
                Text(new Rect(x-18,958,152,38),Binding(ids[i]),17,Muted,false,TextAnchor.MiddleCenter);
            }
        }
        void DrawBar(Rect r,float value,Color color)
        { Fill(r,new Color(.09f,.11f,.13f,.88f)); Fill(new Rect(r.x,r.y,r.width,1),new Color(.85f,.83f,.8f,.5f)); Fill(new Rect(r.x+4,r.y+4,(r.width-8)*Mathf.Clamp01(value),r.height-8),color); }
        void DrawPause()
        {
            Text(new Rect(144,138,480,44),"水庭问剑     序章",23,Gold);
            Text(new Rect(144,212,480,120),"暂歇",100,Paper,true);Rule(144,360);
            Text(new Rect(144,388,480,42),"剑可暂歇，旧事未了。",23,Muted);
            string[] labels={"返回游戏","操作指南","音量设置","返回标题"};
            for(int i=0;i<4;i++)if(Button(new Rect(144,495+i*90,480,78),i,labels[i],i==0?"继续当前决斗":null))return;
            Text(new Rect(166,890,480,42),"◇  寒江渡 · 水庭",21,Muted);
            Text(new Rect(1740,165,65,320),"一\n庭\n秋\n水",34,Muted,true,TextAnchor.UpperCenter);
            Text(new Rect(1660,235,65,320),"半\n纸\n前\n尘",34,Muted,true,TextAnchor.UpperCenter);
            Footer("已暂停", Binding("pause")+" 返回游戏     ↑ ↓ 选择     Enter 确认");
        }
        void PanelHeading(string eyebrow,string title,string sub)
        { Text(new Rect(148,90,1624,45),eyebrow,22,Gold);Text(new Rect(148,156,1600,100),title,78,Paper,true);Text(new Rect(148,282,1624,46),sub,23,Muted);Fill(new Rect(148,346,1624,1),new Color(.85f,.83f,.8f,.25f)); }
        void DrawControls()
        {
            PanelHeading("照夜   /   行走江湖","操作指南","出剑有时，进退有度。");
            string[] ids={"move","dodge","restart","light","heavy","guard"};
            string[] names={"移动","闪避","重新挑战","轻斩","重斩","格挡 / 弹反"};
            string[] descriptions={"跟随锁敌镜头，调整与对手的距离。","向移动方向闪避；静止时向后撤步。","重置双方生命，重新开始本场决斗。","起手迅速，适合试探与短隙追击。","伤害更高，留意出招后的恢复时间。","按住格挡；命中前 0.2 秒内起手可弹反。"};
            for(int i=0;i<6;i++)
            {
                float x=i<3?148:1010,y=380+(i%3)*142;
                Key(new Rect(x,y+28,180,60),Binding(ids[i]));Text(new Rect(x+218,y+10,540,45),names[i],28);
                Text(new Rect(x+218,y+57,530,70),descriptions[i],20,Muted);
                Fill(new Rect(x,y+136,760,1),new Color(.85f,.83f,.8f,.1f));
            }
            Text(new Rect(148,837,760,70),"◇ 可弹   普通来剑可格挡，把握时机弹反。",22,Gold);
            Text(new Rect(1010,837,760,70),"危 · 破势重斩   不可格挡，使用闪避躲开。",22,new Color(.85f,.48f,.45f));
            Button(new Rect(148,958,520,60),0,origin==WuxiaUiScreen.Title?"Esc   返回标题":"Esc   返回暂停菜单",null,true);
        }
        void DrawSettings()
        {
            PanelHeading("照夜   /   声音","音量设置","调整后立即生效。左右方向键每次调整 5%。");
            string[] names={"总音量","背景音乐","战斗音效","环境声音","界面声音"};
            for(int i=0;i<5;i++)
            {
                float y=397+i*100;var row=new Rect(148,y,1624,80);
                if(mouseMoved&&row.Contains(Event.current.mousePosition))selected=i;
                Text(new Rect(148,y,300,60),names[i],30,selected==i?Gold:Paper);
                if(volumeTrack==null)
                {
                    volumeTrack=new GUIStyle(GUIStyle.none){fixedHeight=36,padding=new RectOffset(12,12,0,0)};
                    volumeThumb=new GUIStyle(GUIStyle.none){fixedWidth=24,fixedHeight=36};
                }
                float value=Volume(i);
                Fill(new Rect(550,y+31,1000,3),new Color(.85f,.83f,.8f,.3f));
                Fill(new Rect(550,y+31,1000*value,3),Gold);
                Fill(new Rect(550+976*value,y+22,14,20),Gold);
                float next=GUI.HorizontalSlider(new Rect(550,y+15,1000,36),value,0,1,volumeTrack,volumeThumb);
                if(Mathf.Abs(next-value)>.001f){selected=i;SetVolume(i,next);}
                Text(new Rect(1610,y,162,60),Mathf.RoundToInt(Volume(i)*100)+"%",27,selected==i?Gold:Paper,false,TextAnchor.MiddleRight);
            }
            Button(new Rect(148,958,520,60),5,"Esc   返回暂停菜单",null,true);
        }
        void DrawStory()
        {
            PanelHeading("照夜   /   序 · 灯下无字","江湖旧事", "灯照夜路，剑问人心。");
            Text(new Rect(148,402,610,330),"灯能照见夜路，\n照不见执灯的人。",57,Paper,true,TextAnchor.UpperLeft);
            Fill(new Rect(790,405,1,474),Gold*new Color(1,1,1,.5f));
            string story="晦朝末年，朝廷的驿道止于江北。江南七渡，由渡口、镖局与剑门共立「灯盟」：一盏灯保一段路，一纸判帖断一桩江湖公案。\n\n十年前，照夜司最后一位校帖人死于寒江渡。判帖上写他通敌，存档里的证人却一夜消失。\n\n十年后，少年沈照收到父亲留下的半纸旧帖。纸上没有遗言，只有一句：“入夜，去水庭问持黑剑的人。”\n\n寒江客已在灯下等了很久。他不解释旧案，只横剑拦住去路。";
            Text(new Rect(895,394,875,432),story,25,Muted,false,TextAnchor.UpperLeft);
            Text(new Rect(895,824,875,84),"“想问你父亲的名字，先让我看看，\n你手里的剑听谁的话。”",31,Paper,true);
            Button(new Rect(148,958,520,60),0,"Esc   返回标题",null,true);
        }
        void DrawConfirmation()
        {
            Image(new Rect(510,278,900,540),"panel-dark");
            bool quit=ScreenState==WuxiaUiScreen.ConfirmQuit;
            Text(new Rect(570,324,780,40),quit?"离开江湖":"离开水庭",21,Gold,false,TextAnchor.MiddleCenter);
            Text(new Rect(570,384,780,86),quit?"退出游戏？":"返回标题？",66,Paper,true,TextAnchor.MiddleCenter);
            Image(new Rect(610,485,700,20),"divider");
            Text(new Rect(590,525,740,100),quit?"此后仍有长路，今夜暂且收剑。":"本场决斗进度不会保留。\n再次开始时，将从水庭起点重新挑战。",24,Muted,false,TextAnchor.MiddleCenter);
            if(Button(new Rect(584,674,360,70),0,quit?"留在此处":"留在水庭",null,true))return;
            Button(new Rect(976,674,360,70),1,quit?"退出游戏":"返回标题",null,true);
            Text(new Rect(610,760,700,40),"Esc  取消",19,Muted,false,TextAnchor.MiddleCenter);
        }
        void DrawResult()
        {
            bool won=ScreenState==WuxiaUiScreen.Victory;
            Text(new Rect(460,235,1000,145),won?"剑定寒江":"再试锋芒",100,won?Paper:Muted,true,TextAnchor.MiddleCenter);
            Text(new Rect(460,412,1000,65),won?"寒江客收剑。旧案，终于有了第一个回答。":"胜负未定，来路未尽。",26,Muted,false,TextAnchor.MiddleCenter);
            Image(new Rect(610,516,700,20),"divider");
            if(Button(new Rect(720,602,480,88),0,"重新挑战"))return;
            Button(new Rect(720,711,480,88),1,"返回标题");
        }
    }
}
