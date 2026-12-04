using System;
using System.Collections.Generic;
using UnityEngine;

namespace MidnightMusicRoom
{
    /// <summary>Reusable IMGUI ink lettering. Queue during Repaint, flush once after UI backgrounds.</summary>
    public sealed class WuxiaInkText : IDisposable
    {
        public readonly struct Paint
        {
            public readonly float dryness, grain, spread;
            public Paint(float dryness, float grain, float spread) { this.dryness = dryness; this.grain = grain; this.spread = spread; }
            public static Paint Heading => new Paint(.16f, .10f, .12f);
            public static Paint Menu => new Paint(.07f, .045f, .08f);
        }
        sealed class Layout
        {
            public readonly TextGenerator generator = new TextGenerator();
            public Mesh mesh;
            public int epoch = -1;
        }
        struct Command
        {
            public Rect rect;
            public string text, key;
            public Font font;
            public Texture texture;
            public int size;
            public Color color;
            public TextAnchor anchor;
            public Paint paint;
        }
        readonly List<Command> commands = new List<Command>(32);
        readonly Dictionary<string, Layout> layouts = new Dictionary<string, Layout>();
        readonly Dictionary<Font, int> fontEpochs = new Dictionary<Font, int>();
        readonly Material material;
        bool disposed;
        public bool IsAvailable => !disposed && material && material.shader.isSupported;

        public WuxiaInkText(Shader shader)
        {
            if (shader && shader.isSupported) material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            Font.textureRebuilt += OnAtlasRebuilt;
        }
        void OnAtlasRebuilt(Font font)
        { fontEpochs.TryGetValue(font, out int epoch); fontEpochs[font] = epoch + 1; }
        public void Begin() => commands.Clear();
        public void Label(Rect rect, string text, Font font, int size, Color displayColor, TextAnchor anchor, Paint paint)
        {
            if (!IsAvailable || Event.current.type != EventType.Repaint || !font || string.IsNullOrEmpty(text)) return;
            commands.Add(new Command { rect = rect, text = text, font = font, size = size, color = displayColor, anchor = anchor, paint = paint,
                key = font.GetEntityId() + ":" + size + ":" + rect.width + ":" + rect.height + ":" + (int)anchor + ":" + text });
        }
        public void Wordmark(Rect rect, Texture texture, Color displayColor, Paint paint)
        {
            if (!IsAvailable || Event.current.type != EventType.Repaint || !texture) return;
            commands.Add(new Command { rect = rect, texture = texture, color = displayColor, paint = paint,
                key = "image:" + texture.GetEntityId() + ":" + rect.width + ":" + rect.height });
        }
        Layout GetLayout(Command command)
        {
            if (!layouts.TryGetValue(command.key, out var layout))
            {
                layout = new Layout();
                layout.mesh = new Mesh { name = "Ink lettering", hideFlags = HideFlags.HideAndDontSave };
                layouts.Add(command.key, layout);
            }
            int epoch = command.font && fontEpochs.TryGetValue(command.font, out int revision) ? revision : 0;
            if (layout.epoch == epoch) return layout;
            var positions = new List<Vector3>(); var uvs = new List<Vector2>(); var inkCoordinates = new List<Vector2>(); var triangles = new List<int>();
            if (command.font)
            {
                var settings = new TextGenerationSettings {
                    font = command.font, fontSize = command.size, fontStyle = FontStyle.Normal,
                    color = Color.white, textAnchor = command.anchor, pivot = new Vector2(0,1),
                    generationExtents = command.rect.size, scaleFactor = 1, lineSpacing = 1,
                    richText = false, resizeTextForBestFit = false, updateBounds = false,
                    horizontalOverflow = HorizontalWrapMode.Overflow, verticalOverflow = VerticalWrapMode.Overflow
                };
                layout.generator.Invalidate();
                layout.generator.Populate(command.text, settings);
                var vertices = layout.generator.verts;
                // Unity 6000 UI.Text consumes the full vertex list; trimming a quad loses the last glyph.
                for (int i = 0; i < vertices.Count; i++)
                {
                    Vector3 v = vertices[i].position;
                    positions.Add(new Vector3(v.x,-v.y,0)); uvs.Add(vertices[i].uv0);
                    inkCoordinates.Add(new Vector2(v.x,-v.y));
                }
            }
            else
            {
                positions.AddRange(new[] { Vector3.zero, new Vector3(0,command.rect.height,0), new Vector3(command.rect.width,command.rect.height,0), new Vector3(command.rect.width,0,0) });
                uvs.AddRange(new[] { new Vector2(0,1), Vector2.zero, new Vector2(1,0), Vector2.one });
                foreach (var p in positions) inkCoordinates.Add(new Vector2(p.x,p.y));
            }
            for (int i=0; i+3<positions.Count; i+=4) triangles.AddRange(new[] { i,i+1,i+2,i+2,i+3,i });
            layout.mesh.Clear(); layout.mesh.SetVertices(positions); layout.mesh.SetUVs(0,uvs); layout.mesh.SetUVs(1,inkCoordinates); layout.mesh.SetTriangles(triangles,0);
            layout.epoch = epoch;
            return layout;
        }
        public void Flush(Matrix4x4 canvasToScreen)
        {
            if (!IsAvailable || Event.current.type != EventType.Repaint || commands.Count == 0) return;
            if (layouts.Count > 192) ClearLayouts();
            // Populate all dynamic atlas entries before building/drawing any glyph geometry.
            foreach (var command in commands) if (command.font) command.font.RequestCharactersInTexture(command.text,command.size,FontStyle.Normal);
            foreach (var command in commands) GetLayout(command);
            var oldGuiMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            GL.PushMatrix();
            try
            {
                GL.LoadPixelMatrix(0,Screen.width,Screen.height,0);
                foreach (var command in commands)
                {
                    var layout = GetLayout(command);
                    var atlas = command.font ? command.font.material.mainTexture : command.texture;
                    if (!atlas || layout.mesh.vertexCount == 0) continue;
                    Color color = QualitySettings.activeColorSpace == ColorSpace.Linear ? command.color.linear : command.color;
                    material.SetTexture("_MainTex",atlas);
                    material.SetVector("_InkColor",new Vector4(color.r,color.g,color.b,color.a));
                    material.SetFloat("_PreserveTextureRGB",command.font ? 0 : 1);
                    material.SetFloat("_Dryness",command.paint.dryness);
                    material.SetFloat("_Grain",command.paint.grain);
                    material.SetFloat("_InkSpread",command.paint.spread);
                    if (material.SetPass(0)) Graphics.DrawMeshNow(layout.mesh,canvasToScreen * Matrix4x4.Translate(new Vector3(command.rect.x,command.rect.y,0)));
                }
            }
            finally { GL.PopMatrix(); GUI.matrix = oldGuiMatrix; commands.Clear(); }
        }
        void ClearLayouts()
        {
            foreach (var layout in layouts.Values) { UnityEngine.Object.Destroy(layout.mesh); ((IDisposable)layout.generator).Dispose(); }
            layouts.Clear();
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true; Font.textureRebuilt -= OnAtlasRebuilt;
            ClearLayouts(); commands.Clear();
            if (material) UnityEngine.Object.Destroy(material);
        }
    }
}
