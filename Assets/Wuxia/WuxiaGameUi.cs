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
        // Empty metadata preserves the original single-boss HUD. Exploration supplies
        // levelObjective and showEnemyHealth=false; encounters also supply enemyName.
        public string enemyName, levelObjective;
        public bool showEnemyHealth;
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
        static readonly Color Paper = Hex("EEE6D8"), Ink = Hex("141618"), Red = Hex("982F31"), Accent = Hex("EEE6D8"), MenuIdle = Hex("CEC9BF"), Muted = Hex("B7B7AE");
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        readonly Dictionary<int, GUIStyle> typeStyles = new Dictionary<int, GUIStyle>();
        readonly Dictionary<int, GUIStyle> hintStyles = new Dictionary<int, GUIStyle>();
        GUIStyle volumeTrack, volumeThumb;
        Font brush, sans;
        Material imageMaterial;
        WuxiaInkText inkText;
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
        bool initialized, mouseMoved, menuUsesGamepad;
        public WuxiaUiScreen ScreenState { get; private set; } = WuxiaUiScreen.Title;
        public bool BlocksGameplay => ScreenState != WuxiaUiScreen.Playing;
        public bool AcceptsGameplayInput => initialized && !BlocksGameplay && Time.frameCount > transitionFrame;

        public void Initialize(Action startDuel, Action<bool> setPaused, Action returnToTitle, Action restartDuel,
            Func<WuxiaUiSnapshot> readSnapshot, Action<string> playUiCue = null, Func<string, string> readBinding = null,
            Func<WuxiaUiVolumes> getVolumes = null, Action<WuxiaUiVolumes> setVolumes = null)
        {
            start = startDuel; pause = setPaused; returnTitle = returnToTitle; restart = restartDuel;
            snapshot = readSnapshot; cue = playUiCue; binding = readBinding; readVolumes = getVolumes; writeVolumes = setVolumes;
            brush = Resources.Load<Font>(Root + "ZhiMangXing-Regular");
            sans = Resources.Load<Font>(Root + "NotoSansSC-Regular");
            inkText?.Dispose();
            inkText = new WuxiaInkText(Resources.Load<Shader>(Root + "ZhaoyeInkText"));
            if (!inkText.IsAvailable) Debug.LogError("ZHAOYE UI: ink text shader unavailable; using clear untextured lettering.", this);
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
            switch (id) { case "move": return "WASD"; case "run": return "Ctrl"; case "light": return "J / 左键"; case "heavy": return "K / 右键"; case "guard": return "L / 左 Shift"; case "dodge": return "Space"; case "pause": return "Esc"; case "restart": return "R"; default: return id; }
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
            if (pad != null && (pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame
                || pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame
                || pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)) menuUsesGamepad = true;
            if ((k != null && k.anyKey.wasPressedThisFrame) || mouseMoved
                || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)) menuUsesGamepad = false;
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
        void OnDestroy() { inkText?.Dispose(); if (imageMaterial) Destroy(imageMaterial); }
        static void Fill(Rect r, Color color)
        {
            // GUIStyle text already handles display color correctly; only the white-texture
            // tint needs linear input before the framebuffer's linear-to-sRGB conversion.
            GUI.color = QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color;
            GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white;
        }
        void Text(Rect r, string value, int size, Color? color = null, bool calligraphy = false, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            Font typeface = calligraphy && brush ? brush : sans;
            // The cursive face covers the UI's Chinese text; unsupported symbols such as
            // the parry diamond use the functional face instead of displaying a missing glyph.
            if (calligraphy && brush && !string.IsNullOrEmpty(value))
                foreach (char ch in value)
                    if (!char.IsWhiteSpace(ch) && !brush.HasCharacter(ch)) { typeface = sans; break; }
            if (calligraphy && typeface == brush && inkText != null && inkText.IsAvailable)
            {
                inkText.Label(r, value, typeface, size, color ?? Paper, anchor,
                    size >= 60 ? WuxiaInkText.Paint.Heading : WuxiaInkText.Paint.Menu);
                return;
            }
            int key = size * 2 + (calligraphy ? 1 : 0);
            if (!typeStyles.TryGetValue(key, out var style)) { style = new GUIStyle(GUI.skin.label) { fontSize = size, wordWrap = true, padding = new RectOffset(0,0,0,0) }; typeStyles[key] = style; }
            style.font = typeface;
            style.normal.textColor = color ?? Paper; style.alignment = anchor; GUI.Label(r, value ?? "", style);
        }
        // UI specification v1.4: every input legend uses this keycap, never brush text.
        GUIStyle HintStyle(int size = 22)
        {
            if (!hintStyles.TryGetValue(size,out var style))
            {
                style = new GUIStyle(GUI.skin.label) { font = sans, fontSize = size, padding = new RectOffset(), wordWrap = false, alignment = TextAnchor.MiddleCenter };
                hintStyles[size] = style;
            }
            return style;
        }
        float KeyWidth(string key) => Mathf.Clamp(HintStyle().CalcSize(new GUIContent(key)).x + 28, 52, 208);
        void Key(Rect r, string key, bool focused = false, int size = 22)
        {
            Image(r, "keycap");
            while (size > 20 && HintStyle(size).CalcSize(new GUIContent(key)).x > r.width - 18) size--;
            var style = HintStyle(size); style.normal.textColor = focused ? Accent : Paper;
            GUI.Label(r, key, style);
        }
        string MenuKey(string action)
        {
            var pad = Gamepad.current;
            if (menuUsesGamepad && pad != null)
            {
                if (action == "select" || action == "horizontal") return "十字键";
                if (action == "confirm") return pad.buttonSouth.shortDisplayName ?? pad.buttonSouth.displayName;
                return pad.buttonEast.shortDisplayName ?? pad.buttonEast.displayName;
            }
            switch (action) { case "select": return "↑ ↓"; case "horizontal": return "← →"; case "confirm": return "Enter"; default: return Binding("pause"); }
        }
        readonly struct Hint
        {
            public readonly string key, label;
            public Hint(string key, string label) { this.key = key; this.label = label; }
        }
        void HintRow(Rect r, params Hint[] hints)
        {
            float width = 0; var style = HintStyle();
            foreach (var hint in hints) width += KeyWidth(hint.key) + 12 + style.CalcSize(new GUIContent(hint.label)).x + 28;
            float x = r.xMax - width + 28;
            foreach (var hint in hints)
            {
                float keyWidth = KeyWidth(hint.key), labelWidth = style.CalcSize(new GUIContent(hint.label)).x;
                Key(new Rect(x, r.y, keyWidth, 40), hint.key);
                Text(new Rect(x + keyWidth + 12, r.y, labelWidth + 2, 40), hint.label, 22, Muted);
                x += keyWidth + 12 + labelWidth + 28;
            }
        }
        bool Button(Rect r, int index, string label, string subtitle = null, bool compact = false)
        {
            if (mouseMoved && r.Contains(Event.current.mousePosition) && selected != index) { selected = index; Sound("navigate"); }
            bool focused = selected == index;
            Image(r, focused ? "menu-focus" : "menu-default");
            Text(new Rect(r.x + 52, r.y + (subtitle == null ? 0 : -12), r.width - 165, r.height), label, compact ? 34 : 46, focused ? Paper : MenuIdle, true);
            if (subtitle != null) Text(new Rect(r.x + 54, r.y + 51, r.width - 65, 26), subtitle, 20, Muted);
            if (focused) Key(new Rect(r.xMax - 100, r.center.y - 20, 84, 40), MenuKey("confirm"), true);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { Activate(index); return true; } return false;
        }
        void Rule(float x, float y, float width = 80) => Image(new Rect(x,y,width,10),"divider");
        void Footer(string left, params Hint[] hints)
        { Text(new Rect(96,980,520,40),left,22,Muted); HintRow(new Rect(660,980,1164,40), hints); }

        void OnGUI()
        {
            if (!initialized) return;
            inkText?.Begin();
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
            inkText?.Flush(GUI.matrix);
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
                    // The sidebar ink silhouette is drawn by DrawPause, without a hard rectangle edge.
                    break;
                case WuxiaUiScreen.Story:
                    Fill(window,Ink);
                    Fill(window,new Color(.055f,.063f,.069f,.97f));
                    break;
                case WuxiaUiScreen.Controls: case WuxiaUiScreen.Settings:
                    Fill(window,new Color(.055f,.063f,.069f,.97f)); break;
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
            if (inkText != null && inkText.IsAvailable)
                inkText.Wordmark(new Rect(148,202,460,260),Texture("logo-zhaoye"),Color.white,WuxiaInkText.Paint.Heading);
            else Image(new Rect(148,202,460,260),"logo-zhaoye");
            Text(new Rect(154,447,450,38),"Z H A O Y E",23,Muted,false,TextAnchor.MiddleCenter);
            Text(new Rect(154,508,450,48),"水 庭 问 剑",40,Paper,true,TextAnchor.MiddleCenter);
            string[] labels={"开始游戏","操作指南","江湖旧事","退出游戏"};
            for(int i=0;i<4;i++)if(Button(new Rect(154,594+i*82,480,74),i,labels[i]))return;
            Image(new Rect(1210,935,710,145),"panel-dark");
            Footer("开始游戏 · 从关卡入口启程", new Hint(MenuKey("select"),"选择"), new Hint(MenuKey("confirm"),"确认"));
        }
        void DrawHud()
        {
            var d=Read();
            Image(new Rect(96,64,86,86),"sword-seal");
            Text(new Rect(202,64,290,40),"沈照",38,Paper,true);
            Text(new Rect(340,67,152,34),d.health+" / "+d.maxHealth,18,Muted,false,TextAnchor.MiddleRight);
            DrawBar(new Rect(202,119,290,22),d.maxHealth>0?(float)d.health/d.maxHealth:0,d.health<=3?Red:Paper);
            bool legacyEncounter = string.IsNullOrEmpty(d.enemyName) && string.IsNullOrEmpty(d.levelObjective);
            if (d.showEnemyHealth || legacyEncounter)
            {
                Text(new Rect(630,55,660,32),legacyEncounter ? "守 灯 人" : "来 剑",20,Muted,false,TextAnchor.MiddleCenter);
                Text(new Rect(630,88,660,60),string.IsNullOrEmpty(d.enemyName) ? "寒 江 客" : d.enemyName,48,Paper,true,TextAnchor.MiddleCenter);
                DrawBar(new Rect(630,161,660,20),d.bossMaxHealth>0?(float)d.bossHealth/d.bossMaxHealth:0,Red);
            }
            if (!string.IsNullOrEmpty(d.levelObjective))
            {
                Image(new Rect(68,823,590,150),"panel-dark");
                Text(new Rect(96,850,510,34),"水庭问剑  /  当前行程",20,Muted);
                Text(new Rect(96,889,510,56),d.levelObjective,34,Paper,true);
            }
            HintRow(new Rect(1500,69,324,40),new Hint(Binding("pause"),"暂停"));
            if(d.bossTelegraph)Text(new Rect(610,198,700,54),(d.bossUnblockable?"危 · 闪避   ":"◇ · 可弹   ")+d.bossMoveName,28,d.bossUnblockable?new Color(.9f,.45f,.43f):Accent,true,TextAnchor.MiddleCenter);
            if(d.feedbackRemaining>0&&!string.IsNullOrEmpty(d.transientFeedback))
            {
                Color feedbackColor=d.transientFeedback=="伤"||d.transientFeedback=="破"?new Color(.9f,.45f,.43f):d.transientFeedback=="弹"?Accent:Paper;
                Text(new Rect(850,365,220,100),d.transientFeedback,62,feedbackColor,true,TextAnchor.MiddleCenter);
            }
            string[] names={"轻斩","重斩","格挡 / 弹反","闪避"},ids={"light","heavy","guard","dodge"};
            for(int i=0;i<4;i++)
            {
                float x=1120+i*180;Image(new Rect(x+40,836,72,72),"icon-"+ids[i]);
                Text(new Rect(x,914,160,36),names[i],21,Paper,false,TextAnchor.MiddleCenter);
                Key(new Rect(x,958,160,40),Binding(ids[i]));
            }
            Key(new Rect(96,980,84,40),Binding("run"));
            Text(new Rect(192,980,410,40),"按住并移动跑步",22,Muted);
        }
        void DrawBar(Rect r,float value,Color color)
        { Fill(r,new Color(.09f,.11f,.13f,.88f)); Fill(new Rect(r.x,r.y,r.width,1),new Color(.85f,.83f,.8f,.5f)); Fill(new Rect(r.x+4,r.y+4,(r.width-8)*Mathf.Clamp01(value),r.height-8),color); }
        void DrawPause()
        {
            Image(new Rect(-180,-40,1020,1160),"panel-dark");
            Text(new Rect(144,138,480,44),"水庭问剑     序章",23,Accent);
            Text(new Rect(144,212,480,120),"暂歇",112,Paper,true);Rule(144,360);
            Text(new Rect(144,388,480,42),"剑可暂歇，旧事未了。",23,Muted);
            string[] labels={"返回游戏","操作指南","音量设置","返回标题"};
            for(int i=0;i<4;i++)if(Button(new Rect(144,495+i*90,480,78),i,labels[i],i==0?"继续当前行程":null))return;
            Text(new Rect(166,890,480,42),"◇  寒江渡 · 此行未竟",21,Muted);
            Text(new Rect(1740,165,65,320),"一\n庭\n秋\n水",34,Muted,true,TextAnchor.UpperCenter);
            Text(new Rect(1660,235,65,320),"半\n纸\n前\n尘",34,Muted,true,TextAnchor.UpperCenter);
            Footer("已暂停",new Hint(MenuKey("select"),"选择"),new Hint(MenuKey("confirm"),"确认"),new Hint(MenuKey("back"),"返回游戏"));
        }
        void PanelHeading(string eyebrow,string title,string sub)
        { Text(new Rect(148,90,1624,45),eyebrow,22,Accent);Text(new Rect(148,156,1600,100),title,88,Paper,true);Text(new Rect(148,282,1624,46),sub,23,Muted);Fill(new Rect(148,346,1624,1),new Color(.85f,.83f,.8f,.25f)); }
        void DrawControls()
        {
            PanelHeading("照夜   /   行走江湖","操作指南","经过歇脚点自动回满生命；击败寒江客后，穿过庭后出口才算通关。");
            string[] ids={"move","dodge","restart","light","heavy","guard"};
            string[] names={"行走 / 跑步","闪避","重新挑战","轻斩","重斩","格挡 / 弹反"};
            string[] descriptions={"移动键默认走路。","向移动方向闪避；静止时向后撤步。","重回最近歇脚点，恢复生命及该段敌人；\n通关后从关卡入口重新出发。","起手迅速，适合试探与短隙追击。","伤害更高，留意出招后的恢复时间。","按住格挡；命中前 0.2 秒内起手可弹反。"};
            for(int i=0;i<6;i++)
            {
                float x=i<3?148:1010,y=380+(i%3)*142;
                Key(new Rect(x,y+28,190,52),Binding(ids[i]));Text(new Rect(x+218,y+10,540,45),names[i],28);
                if(i==0)
                {
                    Text(new Rect(x+218,y+50,530,28),descriptions[i],22,Muted);
                    Key(new Rect(x+218,y+84,84,40),Binding("run"));
                    Text(new Rect(x+314,y+84,434,40),"按住并移动，即可跑步。",22,Muted);
                }
                else Text(new Rect(x+218,y+57,530,70),descriptions[i],22,Muted);
                Fill(new Rect(x,y+136,760,1),new Color(.85f,.83f,.8f,.1f));
            }
            Text(new Rect(148,837,760,70),"◇ 可弹   普通来剑可格挡，把握时机弹反。",22,Accent);
            Text(new Rect(1010,837,760,70),"危 · 破势重斩   不可格挡，使用闪避躲开。",22,new Color(.85f,.48f,.45f));
            string backLabel=origin==WuxiaUiScreen.Title?"返回标题":"返回暂停菜单";
            Button(new Rect(148,958,520,60),0,backLabel,null,true);
            HintRow(new Rect(750,978,1022,40),new Hint(MenuKey("back"),backLabel));
        }
        void DrawSettings()
        {
            PanelHeading("照夜   /   声音","音量设置","调整后立即生效，每次调整 5%。");
            string[] names={"总音量","背景音乐","战斗音效","环境声音","界面声音"};
            for(int i=0;i<5;i++)
            {
                float y=397+i*100;var row=new Rect(148,y,1624,80);
                if(mouseMoved&&row.Contains(Event.current.mousePosition))selected=i;
                Text(new Rect(148,y,300,60),names[i],30,selected==i?Accent:Paper);
                if(volumeTrack==null)
                {
                    volumeTrack=new GUIStyle(GUIStyle.none){fixedHeight=36,padding=new RectOffset(12,12,0,0)};
                    volumeThumb=new GUIStyle(GUIStyle.none){fixedWidth=24,fixedHeight=36};
                }
                float value=Volume(i);
                Fill(new Rect(550,y+31,1000,3),new Color(.85f,.83f,.8f,.3f));
                Fill(new Rect(550,y+31,1000*value,3),Accent);
                Fill(new Rect(550+976*value,y+22,14,20),Accent);
                float next=GUI.HorizontalSlider(new Rect(550,y+15,1000,36),value,0,1,volumeTrack,volumeThumb);
                if(Mathf.Abs(next-value)>.001f){selected=i;SetVolume(i,next);}
                Text(new Rect(1610,y,162,60),Mathf.RoundToInt(Volume(i)*100)+"%",27,selected==i?Accent:Paper,false,TextAnchor.MiddleRight);
            }
            Button(new Rect(148,958,520,60),5,"返回暂停菜单",null,true);
            HintRow(new Rect(710,978,1062,40),new Hint(MenuKey("select"),"选择"),new Hint(MenuKey("horizontal"),"调整"),new Hint(MenuKey("back"),"返回"));
        }
        void DrawStory()
        {
            PanelHeading("照夜   /   序 · 灯下无字","江湖旧事", "灯照夜路，剑问人心。");
            Text(new Rect(148,402,610,330),"灯能照见夜路，\n照不见执灯的人。",57,Paper,true,TextAnchor.UpperLeft);
            Fill(new Rect(790,405,1,474),Accent*new Color(1,1,1,.5f));
            string story="晦朝末年，朝廷的驿道止于江北。江南七渡，由渡口、镖局与剑门共立「灯盟」：一盏灯保一段路，一纸判帖断一桩江湖公案。\n\n十年前，照夜司最后一位校帖人死于寒江渡。判帖上写他通敌，存档里的证人却一夜消失。\n\n十年后，少年沈照收到父亲留下的半纸旧帖。纸上没有遗言，只有一句：“入夜，去水庭问持黑剑的人。”\n\n寒江客已在灯下等了很久。他不解释旧案，只横剑拦住去路。";
            Text(new Rect(895,394,875,432),story,25,Muted,false,TextAnchor.UpperLeft);
            Text(new Rect(895,824,875,84),"“想问你父亲的名字，先让我看看，\n你手里的剑听谁的话。”",31,Paper,true);
            Button(new Rect(148,958,520,60),0,"返回标题",null,true);
            HintRow(new Rect(750,978,1022,40),new Hint(MenuKey("back"),"返回标题"));
        }
        void DrawConfirmation()
        {
            Image(new Rect(510,278,900,540),"panel-dark");
            bool quit=ScreenState==WuxiaUiScreen.ConfirmQuit;
            Text(new Rect(570,324,780,40),quit?"离开江湖":"暂别江湖",21,Accent,false,TextAnchor.MiddleCenter);
            Text(new Rect(570,384,780,86),quit?"退出游戏？":"返回标题？",76,Paper,true,TextAnchor.MiddleCenter);
            Image(new Rect(610,485,700,20),"divider");
            Text(new Rect(590,525,740,100),quit?"此后仍有长路，今夜暂且收剑。":"本次行程进度不会保留。\n再次开始时，将从关卡入口重新出发。",24,Muted,false,TextAnchor.MiddleCenter);
            if(Button(new Rect(584,674,360,70),0,quit?"留在此处":"继续行程",null,true))return;
            Button(new Rect(976,674,360,70),1,quit?"退出游戏":"返回标题",null,true);
            HintRow(new Rect(570,760,780,40),new Hint(MenuKey("horizontal"),"选择"),new Hint(MenuKey("confirm"),"确认"),new Hint(MenuKey("back"),"取消"));
        }
        void DrawResult()
        {
            bool won=ScreenState==WuxiaUiScreen.Victory;
            Text(new Rect(460,235,1000,145),won?"剑定寒江":"再试锋芒",112,Paper,true,TextAnchor.MiddleCenter);
            Text(new Rect(460,412,1000,65),won?"已走出寒江渡。再次挑战，将从关卡入口启程。":"胜负未定。再试锋芒，回到最近的歇脚点。",26,Muted,false,TextAnchor.MiddleCenter);
            Image(new Rect(610,516,700,20),"divider");
            if(Button(new Rect(720,602,480,88),0,"重新挑战"))return;
            Button(new Rect(720,711,480,88),1,"返回标题");
            if (menuUsesGamepad)
                Footer(won?"此行已毕":"于歇脚处再起",new Hint(MenuKey("select"),"选择"),new Hint(MenuKey("confirm"),"确认"),new Hint(MenuKey("back"),"返回标题"));
            else
                Footer(won?"此行已毕":"于歇脚处再起",new Hint(Binding("restart"),"重新挑战"),new Hint(MenuKey("select"),"选择"),new Hint(MenuKey("confirm"),"确认"),new Hint(MenuKey("back"),"返回标题"));
        }
    }
}
