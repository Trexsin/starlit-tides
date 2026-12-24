// LoadingInk: draws many sprites of one picture as a single UI mesh, laid out again every frame.
//
// The loading screens move while the phone's GPU code is being made, so they are kept to what the
// UI shader can already do: one mesh for each picture, no shaders of their own.
//
// Units: 1000 = the screen's height, from the middle of the screen, y down (as in the preview page
// the screens were designed in, concepts/loading-screens).

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    [RequireComponent(typeof(CanvasRenderer))]
    public class LoadingInk : MaskableGraphic
    {
        /// <summary>One picture in an atlas: where it is, and its box around the point it is placed by.</summary>
        public struct Sprite
        {
            public Rect uv;     // y up, as textures are
            public Rect box;    // y down, in units
        }

        Texture picture;
        readonly List<UIVertex> vertices = new List<UIVertex>();
        readonly List<int> triangles = new List<int>();

        public override Texture mainTexture { get { return picture != null ? picture : s_WhiteTexture; } }

        public void Use(Texture texture)
        {
            picture = texture;
            raycastTarget = false;
            SetMaterialDirty();
        }

        public void Begin() { vertices.Clear(); triangles.Clear(); }
        public void End() { SetVerticesDirty(); }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (vertices.Count > 0) vh.AddUIVertexStream(vertices, triangles);
        }

        // ------------------------------------------------------------------ drawing

        void Vertex(float x, float y, float u, float v, Color c)
        {
            UIVertex vert = UIVertex.simpleVert;
            vert.position = new Vector3(x, -y, 0f);
            vert.color = c;
            vert.uv0 = new Vector4(u, v, 0f, 0f);
            vertices.Add(vert);
        }

        void Quad(int a, int b, int c, int d)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(a); triangles.Add(c); triangles.Add(d);
        }

        /// <summary>A sprite with its point at (x, y), scaled, then turned (radians, clockwise).</summary>
        public void Draw(Sprite s, float x, float y, float scaleX, float scaleY, float turn, Color c)
        {
            if (c.a <= 0.002f) return;
            float cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);
            int first = vertices.Count;
            for (int i = 0; i < 4; i++)
            {
                bool right = i == 1 || i == 2, low = i >= 2;
                float px = (right ? s.box.xMax : s.box.xMin) * scaleX, py = (low ? s.box.yMax : s.box.yMin) * scaleY;
                Vertex(x + px * cos - py * sin, y + px * sin + py * cos, right ? s.uv.xMax : s.uv.xMin, low ? s.uv.yMin : s.uv.yMax, c);
            }
            Quad(first, first + 1, first + 2, first + 3);
        }

        public void Draw(Sprite s, float x, float y, float scale, Color c) { Draw(s, x, y, scale, scale, 0f, c); }

        /// <summary>
        /// A sprite cut into a grid. "bend" gets a point's place in the sprite (0-1 across, 0-1 down) and
        /// returns how far it moves; "tint" (or null) returns the colour there.
        /// </summary>
        public void Bend(Sprite s, float x, float y, float scaleX, float scaleY, int columns, int rows, Func<float, float, Vector2> bend, Func<float, float, Color> tint, Color c)
        {
            int first = vertices.Count;
            for (int j = 0; j <= rows; j++)
                for (int i = 0; i <= columns; i++)
                {
                    float u = i / (float)columns, v = j / (float)rows;
                    Vector2 move = bend != null ? bend(u, v) : Vector2.zero;
                    Vertex(x + Mathf.Lerp(s.box.xMin, s.box.xMax, u) * scaleX + move.x, y + Mathf.Lerp(s.box.yMin, s.box.yMax, v) * scaleY + move.y,
                           Mathf.Lerp(s.uv.xMin, s.uv.xMax, u), Mathf.Lerp(s.uv.yMax, s.uv.yMin, v), tint != null ? tint(u, v) * c : c);
                }
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < columns; i++)
                {
                    int a = first + j * (columns + 1) + i;
                    Quad(a, a + 1, a + columns + 2, a + columns + 1);
                }
        }

        /// <summary>The part of a sprite below a moving surface ("top" gets x and returns y, both from the sprite's point).</summary>
        public void Fill(Sprite s, float x, float y, int columns, Func<float, float> top, Color c)
        {
            int first = vertices.Count;
            for (int i = 0; i <= columns; i++)
            {
                float u = i / (float)columns, px = Mathf.Lerp(s.box.xMin, s.box.xMax, u);
                float py = Mathf.Clamp(top(px), s.box.yMin, s.box.yMax);
                float tu = Mathf.Lerp(s.uv.xMin, s.uv.xMax, u);
                Vertex(x + px, y + py, tu, Mathf.Lerp(s.uv.yMax, s.uv.yMin, Mathf.InverseLerp(s.box.yMin, s.box.yMax, py)), c);
                Vertex(x + px, y + s.box.yMax, tu, s.uv.yMin, c);
            }
            for (int i = 0; i < columns; i++) Quad(first + i * 2, first + i * 2 + 2, first + i * 2 + 3, first + i * 2 + 1);
        }

        /// <summary>A straight line. The sprite's cross-section runs down it.</summary>
        public void Line(Sprite s, float ax, float ay, float bx, float by, float width, Color from, Color to)
        {
            Vector2 along = new Vector2(bx - ax, by - ay);
            float length = along.magnitude;
            if (length < 0.001f) return;
            Vector2 side = new Vector2(-along.y, along.x) * (width * 0.5f / length);
            float u = s.uv.center.x;
            int first = vertices.Count;
            Vertex(ax - side.x, ay - side.y, u, s.uv.yMax, from);
            Vertex(bx - side.x, by - side.y, u, s.uv.yMax, to);
            Vertex(bx + side.x, by + side.y, u, s.uv.yMin, to);
            Vertex(ax + side.x, ay + side.y, u, s.uv.yMin, from);
            Quad(first, first + 1, first + 2, first + 3);
        }

        /// <summary>A curve through points that don't turn sharply, without seams.</summary>
        public void Curve(Sprite s, int points, Func<float, Vector2> at, float width, Func<float, Color> tint)
        {
            int first = vertices.Count;
            float u = s.uv.center.x;
            for (int i = 0; i <= points; i++)
            {
                float t = i / (float)points;
                Vector2 p = at(t), along = (at(Mathf.Min(1f, t + 0.002f)) - at(Mathf.Max(0f, t - 0.002f))).normalized;
                Vector2 side = new Vector2(-along.y, along.x) * (width * 0.5f);
                Color c = tint(t);
                Vertex(p.x - side.x, p.y - side.y, u, s.uv.yMax, c);
                Vertex(p.x + side.x, p.y + side.y, u, s.uv.yMin, c);
            }
            for (int i = 0; i < points; i++) Quad(first + i * 2, first + i * 2 + 2, first + i * 2 + 3, first + i * 2 + 1);
        }
    }
}
