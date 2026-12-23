using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;

namespace SineOS
{
    public struct Vec3
    {
        public double X, Y, Z;
        public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator *(Vec3 a, double s) => new Vec3(a.X * s, a.Y * s, a.Z * s);

        public static double Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static Vec3 Cross(Vec3 a, Vec3 b) => new Vec3(
            a.Y * b.Z - a.Z * b.Y,
            a.Z * b.X - a.X * b.Z,
            a.X * b.Y - a.Y * b.X
        );

        public Vec3 Normalized()
        {
            double len = Math.Sqrt(X * X + Y * Y + Z * Z);
            return len > 1e-6 ? new Vec3(X / len, Y / len, Z / len) : new Vec3(0, 0, 1);
        }
    }

    public class Tri3D
    {
        public int A, B, C;
        public Color BaseColor;
        public Tri3D(int a, int b, int c, Color color) { A = a; B = b; C = c; BaseColor = color; }
    }

    public class Mesh3D
    {
        public string Name { get; }
        public double SizeX { get; }
        public double SizeY { get; }
        public double SizeZ { get; }
        public Vec3[] Vertices { get; }
        public Tri3D[] Triangles { get; }
        public int[] EdgeA { get; }
        public int[] EdgeB { get; }

        public Mesh3D(string name, double sizeX, double sizeY, double sizeZ, Vec3[] verts, Tri3D[] tris, int[] edgeA, int[] edgeB)
        {
            Name = name;
            SizeX = sizeX;
            SizeY = sizeY;
            SizeZ = sizeZ;
            Vertices = new Vec3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
                Vertices[i] = new Vec3(verts[i].X * sizeX, verts[i].Y * sizeY, verts[i].Z * sizeZ);

            Triangles = tris;
            EdgeA = edgeA;
            EdgeB = edgeB;
        }
    }

    public class Object3D
    {
        public string Tag { get; set; }
        public Mesh3D Mesh { get; set; }
        public Vec3 Position { get; set; }
        public Vec3 Rotation { get; set; }
        public Vec3 Velocity { get; set; }
        public Vec3 Spin { get; set; }
        public bool Solid { get; set; } = true;
        public bool Wireframe { get; set; } = false;
        public Color WireColor { get; set; } = Color.Cyan;
        public bool Active { get; set; } = true;

        public Object3D(Mesh3D mesh, Vec3 pos, string tag = "")
        {
            Mesh = mesh;
            Position = pos;
            Tag = tag;
        }

        public void Update()
        {
            Position += Velocity;
            Rotation += Spin;
        }

        public bool Overlaps(Object3D other)
        {
            if (!Active || !other.Active) return false;
            return Math.Abs(Position.X - other.Position.X) < (Mesh.SizeX + other.Mesh.SizeX) &&
                   Math.Abs(Position.Y - other.Position.Y) < (Mesh.SizeY + other.Mesh.SizeY) &&
                   Math.Abs(Position.Z - other.Position.Z) < (Mesh.SizeZ + other.Mesh.SizeZ);
        }
    }

    public class Scene3D
    {
        private struct RenderTri
        {
            public int X1, Y1, X2, Y2, X3, Y3;
            public double Depth;
            public Color Fill;
            public bool DrawWire;
            public Color Wire;
        }

        public List<Object3D> Objects { get; } = new List<Object3D>();
        public Vec3 CameraPos { get; set; } = new Vec3(0, 0, -4.5);
        public double CameraYaw { get; set; } = 0.0;
        public double CameraPitch { get; set; } = 0.0;
        public Vec3 LightDir { get; set; } = new Vec3(0.4, -0.7, -0.6).Normalized();
        public Color SkyColor { get; set; } = Color.FromArgb(12, 16, 28);

        public Object3D Spawn(Mesh3D mesh, Vec3 pos, string tag = "")
        {
            var obj = new Object3D(mesh, pos, tag);
            Objects.Add(obj);
            return obj;
        }

        public void Render(Canvas canvas)
        {
            int w = (int)canvas.Width;
            int h = (int)canvas.Height;
            double fovScale = Math.Min(w, h) * 0.65;

            canvas.Clear(SkyColor);

            double cosCamY = Math.Cos(-CameraYaw), sinCamY = Math.Sin(-CameraYaw);
            double cosCamX = Math.Cos(-CameraPitch), sinCamX = Math.Sin(-CameraPitch);

            List<RenderTri> drawList = new List<RenderTri>();

            for (int o = 0; o < Objects.Count; o++)
            {
                Object3D obj = Objects[o];
                if (!obj.Active) continue;

                Mesh3D mesh = obj.Mesh;
                int vCount = mesh.Vertices.Length;
                Vec3[] camVerts = new Vec3[vCount];
                int[] sx = new int[vCount];
                int[] sy = new int[vCount];
                bool[] visible = new bool[vCount];

                double sinX = Math.Sin(obj.Rotation.X), cosX = Math.Cos(obj.Rotation.X);
                double sinY = Math.Sin(obj.Rotation.Y), cosY = Math.Cos(obj.Rotation.Y);
                double sinZ = Math.Sin(obj.Rotation.Z), cosZ = Math.Cos(obj.Rotation.Z);

                for (int i = 0; i < vCount; i++)
                {
                    Vec3 v = mesh.Vertices[i];

                    // Local object rotation
                    double y1 = v.Y * cosX - v.Z * sinX, z1 = v.Y * sinX + v.Z * cosX;
                    double x2 = v.X * cosY + z1 * sinY, z2 = -v.X * sinY + z1 * cosY;
                    double x3 = x2 * cosZ - y1 * sinZ, y3 = x2 * sinZ + y1 * cosZ;

                    // World translation relative to camera
                    double wx = x3 + obj.Position.X - CameraPos.X;
                    double wy = y3 + obj.Position.Y - CameraPos.Y;
                    double wz = z2 + obj.Position.Z - CameraPos.Z;

                    // Camera rotation
                    double cx = wx * cosCamY + wz * sinCamY;
                    double cz1 = -wx * sinCamY + wz * cosCamY;
                    double cy = wy * cosCamX - cz1 * sinCamX;
                    double cz = wy * sinCamX + cz1 * cosCamX;

                    camVerts[i] = new Vec3(cx, cy, cz);
                    if (cz > 0.2)
                    {
                        visible[i] = true;
                        sx[i] = (int)(w / 2 + (cx / cz) * fovScale);
                        sy[i] = (int)(h / 2 + (cy / cz) * fovScale);
                    }
                }

                if (obj.Solid && mesh.Triangles != null)
                {
                    for (int t = 0; t < mesh.Triangles.Length; t++)
                    {
                        Tri3D tri = mesh.Triangles[t];
                        if (!visible[tri.A] || !visible[tri.B] || !visible[tri.C]) continue;

                        Vec3 v0 = camVerts[tri.A], v1 = camVerts[tri.B], v2 = camVerts[tri.C];
                        Vec3 normal = Vec3.Cross(v1 - v0, v2 - v0).Normalized();

                        // Backface culling (skip triangles facing away from camera)
                        if (Vec3.Dot(normal, v0) >= 0) continue;

                        // Directional diffuse + ambient lighting
                        double light = Math.Max(0.25, Math.Min(1.0, 0.35 + Math.Max(0, -Vec3.Dot(normal, LightDir)) * 0.75));
                        Color lit = Color.FromArgb(
                            (int)(tri.BaseColor.R * light),
                            (int)(tri.BaseColor.G * light),
                            (int)(tri.BaseColor.B * light)
                        );

                        drawList.Add(new RenderTri
                        {
                            X1 = sx[tri.A],
                            Y1 = sy[tri.A],
                            X2 = sx[tri.B],
                            Y2 = sy[tri.B],
                            X3 = sx[tri.C],
                            Y3 = sy[tri.C],
                            Depth = (v0.Z + v1.Z + v2.Z) / 3.0,
                            Fill = lit,
                            DrawWire = obj.Wireframe,
                            Wire = obj.WireColor
                        });
                    }
                }
                else if (obj.Wireframe && mesh.EdgeA != null)
                {
                    for (int e = 0; e < mesh.EdgeA.Length; e++)
                    {
                        int a = mesh.EdgeA[e], b = mesh.EdgeB[e];
                        if (visible[a] && visible[b])
                            canvas.DrawLine(obj.WireColor, sx[a], sy[a], sx[b], sy[b]);
                    }
                }
            }

            // Painter's Algorithm: sort triangles back-to-front by average Z depth
            drawList.Sort((a, b) => b.Depth.CompareTo(a.Depth));

            for (int i = 0; i < drawList.Count; i++)
            {
                RenderTri rt = drawList[i];
                FillTriangle(canvas, rt.Fill, rt.X1, rt.Y1, rt.X2, rt.Y2, rt.X3, rt.Y3);
                if (rt.DrawWire)
                {
                    canvas.DrawLine(rt.Wire, rt.X1, rt.Y1, rt.X2, rt.Y2);
                    canvas.DrawLine(rt.Wire, rt.X2, rt.Y2, rt.X3, rt.Y3);
                    canvas.DrawLine(rt.Wire, rt.X3, rt.Y3, rt.X1, rt.Y1);
                }
            }
        }

        // Fast horizontal scanline triangle rasterizer using DrawFilledRectangle
        private static void FillTriangle(Canvas canvas, Color color, int x1, int y1, int x2, int y2, int x3, int y3)
        {
            if (y1 > y2) { int tx = x1, ty = y1; x1 = x2; y1 = y2; x2 = tx; y2 = ty; }
            if (y1 > y3) { int tx = x1, ty = y1; x1 = x3; y1 = y3; x3 = tx; y3 = ty; }
            if (y2 > y3) { int tx = x2, ty = y2; x2 = x3; y2 = y3; x3 = tx; y3 = ty; }

            int totalH = y3 - y1;
            if (totalH == 0) return;

            int sw = (int)canvas.Width;
            int sh = (int)canvas.Height;

            for (int y = Math.Max(0, y1); y <= Math.Min(sh - 1, y3); y++)
            {
                bool secondHalf = y > y2 || y2 == y1;
                int segH = secondHalf ? (y3 - y2) : (y2 - y1);
                if (segH == 0) continue;

                double alpha = (double)(y - y1) / totalH;
                double beta = secondHalf ? (double)(y - y2) / segH : (double)(y - y1) / segH;

                int ax = x1 + (int)((x3 - x1) * alpha);
                int bx = secondHalf ? x2 + (int)((x3 - x2) * beta) : x1 + (int)((x2 - x1) * beta);

                if (ax > bx) { int tmp = ax; ax = bx; bx = tmp; }
                int left = Math.Max(0, ax);
                int right = Math.Min(sw - 1, bx);
                if (right >= left)
                    canvas.DrawFilledRectangle(color, left, y, right - left + 1, 1);
            }
        }
    }

    public static class Shapes3D
    {
        public static Mesh3D CreateCube(double sx = 1.0, double sy = 1.0, double sz = 1.0, Color? faceColor = null)
        {
            Color c = faceColor ?? Color.DeepSkyBlue;
            Vec3[] v =
            {
                new Vec3(-1, -1, -1), new Vec3( 1, -1, -1), new Vec3( 1,  1, -1), new Vec3(-1,  1, -1),
                new Vec3(-1, -1,  1), new Vec3( 1, -1,  1), new Vec3( 1,  1,  1), new Vec3(-1,  1,  1)
            };
            Tri3D[] tris =
            {
                new Tri3D(0, 1, 2, c), new Tri3D(0, 2, 3, c), // Front
                new Tri3D(5, 4, 7, c), new Tri3D(5, 7, 6, c), // Back
                new Tri3D(4, 0, 3, c), new Tri3D(4, 3, 7, c), // Left
                new Tri3D(1, 5, 6, c), new Tri3D(1, 6, 2, c), // Right
                new Tri3D(4, 5, 1, c), new Tri3D(4, 1, 0, c), // Top
                new Tri3D(3, 2, 6, c), new Tri3D(3, 6, 7, c)  // Bottom
            };
            int[] ea = { 0, 1, 2, 3, 4, 5, 6, 7, 0, 1, 2, 3 };
            int[] eb = { 1, 2, 3, 0, 5, 6, 7, 4, 4, 5, 6, 7 };
            return new Mesh3D("Cube", sx, sy, sz, v, tris, ea, eb);
        }

        public static Mesh3D CreatePyramid(double sx = 1.0, double sy = 1.0, double sz = 1.0, Color? faceColor = null)
        {
            Color c = faceColor ?? Color.Gold;
            Vec3[] v =
            {
                new Vec3(0, -1.2, 0), new Vec3(-1, 1, -1), new Vec3(1, 1, -1), new Vec3(1, 1, 1), new Vec3(-1, 1, 1)
            };
            Tri3D[] tris =
            {
                new Tri3D(0, 2, 1, c), new Tri3D(0, 3, 2, c),
                new Tri3D(0, 4, 3, c), new Tri3D(0, 1, 4, c),
                new Tri3D(1, 2, 3, c), new Tri3D(1, 3, 4, c)
            };
            int[] ea = { 1, 2, 3, 4, 0, 0, 0, 0 };
            int[] eb = { 2, 3, 4, 1, 1, 2, 3, 4 };
            return new Mesh3D("Pyramid", sx, sy, sz, v, tris, ea, eb);
        }

        public static Mesh3D CreateOctahedron(double sx = 1.0, double sy = 1.0, double sz = 1.0, Color? faceColor = null)
        {
            Color c = faceColor ?? Color.MediumSpringGreen;
            Vec3[] v =
            {
                new Vec3(0, -1.3, 0), new Vec3(0, 1.3, 0),
                new Vec3(-1.2, 0, 0), new Vec3(1.2, 0, 0),
                new Vec3(0, 0, -1.2), new Vec3(0, 0, 1.2)
            };
            Tri3D[] tris =
            {
                new Tri3D(0, 4, 2, c), new Tri3D(0, 3, 4, c), new Tri3D(0, 5, 3, c), new Tri3D(0, 2, 5, c),
                new Tri3D(1, 2, 4, c), new Tri3D(1, 4, 3, c), new Tri3D(1, 3, 5, c), new Tri3D(1, 5, 2, c)
            };
            int[] ea = { 0, 0, 0, 0, 1, 1, 1, 1, 2, 4, 3, 5 };
            int[] eb = { 2, 3, 4, 5, 2, 3, 4, 5, 4, 3, 5, 2 };
            return new Mesh3D("Octahedron", sx, sy, sz, v, tris, ea, eb);
        }

        // Interactive 3D Viewer (supports Solid Shaded, Wireframe, or Both!)
        public static void RunViewer(string initialShape = "cube", double sizeX = 1.0, double sizeY = 1.0, double sizeZ = 1.0)
        {
            sizeX = Math.Max(0.1, Math.Min(3.5, sizeX));
            sizeY = Math.Max(0.1, Math.Min(3.5, sizeY));
            sizeZ = Math.Max(0.1, Math.Min(3.5, sizeZ));

            Mesh3D[] meshes =
            {
                CreateCube(sizeX, sizeY, sizeZ, Color.DeepSkyBlue),
                CreatePyramid(sizeX, sizeY, sizeZ, Color.Gold),
                CreateOctahedron(sizeX, sizeY, sizeZ, Color.MediumSpringGreen)
            };

            int shapeIdx = 0;
            for (int i = 0; i < meshes.Length; i++)
                if (meshes[i].Name.ToLower().StartsWith(initialShape.ToLower())) { shapeIdx = i; break; }

            var scene = new Scene3D();
            var obj = scene.Spawn(meshes[shapeIdx], new Vec3(0, 0, 0), "preview");
            obj.Solid = true;
            obj.Wireframe = false;

            var canvas = Canvas.GetFullScreen();
            Font font = PCScreenFont.DefaultFont;
            int w = (int)canvas.Width, h = (int)canvas.Height;
            bool autoSpin = true;

            while (true)
            {
                while (Console.KeyAvailable)
                {
                    var k = Console.ReadKey(true).Key;
                    if (k == ConsoleKey.Escape) { Console.Clear(); return; }
                    if (k == ConsoleKey.Spacebar) autoSpin = !autoSpin;
                    if (k == ConsoleKey.Tab || k == ConsoleKey.N)
                    {
                        shapeIdx = (shapeIdx + 1) % meshes.Length;
                        obj.Mesh = meshes[shapeIdx];
                    }
                    if (k == ConsoleKey.M)
                    {
                        // Cycle render mode: Solid -> Solid+Wireframe -> Wireframe Only
                        if (obj.Solid && !obj.Wireframe) { obj.Wireframe = true; }
                        else if (obj.Solid && obj.Wireframe) { obj.Solid = false; }
                        else { obj.Solid = true; obj.Wireframe = false; }
                    }
                    if (k == ConsoleKey.W || k == ConsoleKey.UpArrow) obj.Rotation = new Vec3(obj.Rotation.X - 0.12, obj.Rotation.Y, obj.Rotation.Z);
                    if (k == ConsoleKey.S || k == ConsoleKey.DownArrow) obj.Rotation = new Vec3(obj.Rotation.X + 0.12, obj.Rotation.Y, obj.Rotation.Z);
                    if (k == ConsoleKey.A || k == ConsoleKey.LeftArrow) obj.Rotation = new Vec3(obj.Rotation.X, obj.Rotation.Y - 0.12, obj.Rotation.Z);
                    if (k == ConsoleKey.D || k == ConsoleKey.RightArrow) obj.Rotation = new Vec3(obj.Rotation.X, obj.Rotation.Y + 0.12, obj.Rotation.Z);
                    if (k == ConsoleKey.OemPlus || k == ConsoleKey.Add) scene.CameraPos = new Vec3(0, 0, Math.Min(-2.0, scene.CameraPos.Z + 0.3));
                    if (k == ConsoleKey.OemMinus || k == ConsoleKey.Subtract) scene.CameraPos = new Vec3(0, 0, Math.Max(-10.0, scene.CameraPos.Z - 0.3));
                }

                if (autoSpin)
                    obj.Rotation = new Vec3(obj.Rotation.X + 0.03, obj.Rotation.Y + 0.04, obj.Rotation.Z + 0.015);

                scene.Render(canvas);

                string mode = (obj.Solid && obj.Wireframe) ? "Solid + Wire" : obj.Solid ? "Solid Shaded" : "Wireframe";
                canvas.DrawString("SineOS 3D Scene  |  " + obj.Mesh.Name + "  |  Mode: " + mode, font, Color.White, 20, 16);
                canvas.DrawString("[M] Render Mode  [N/Tab] Shape  [WASD] Spin  [+/-] Zoom  [SPACE] Pause  [ESC] Exit", font, Color.GreenYellow, 20, h - 28);
                canvas.Display();
                Thread.Sleep(20);
            }
        }

        // Built-in 3D Game using Scene3D & Object3D: 3D Obstacle Runner!
        public static void Play3DRacerDemo()
        {
            var canvas = Canvas.GetFullScreen();
            Font font = PCScreenFont.DefaultFont;
            int w = (int)canvas.Width, h = (int)canvas.Height;

            var scene = new Scene3D();
            scene.CameraPos = new Vec3(0, -1.8, -5.5);
            scene.CameraPitch = -0.22;

            // Road floor slab
            var floor = scene.Spawn(CreateCube(4.5, 0.2, 25.0, Color.FromArgb(40, 48, 65)), new Vec3(0, 1.2, 18.0), "floor");

            // Player ship (solid pyramid tilted forward)
            var player = scene.Spawn(CreatePyramid(0.55, 0.45, 0.7, Color.Cyan), new Vec3(0, 0.4, -1.5), "player");
            player.Rotation = new Vec3(1.4, 0, 0);

            Random rng = new Random();
            int score = 0;
            int tick = 0;

            while (true)
            {
                while (Console.KeyAvailable)
                {
                    var k = Console.ReadKey(true).Key;
                    if (k == ConsoleKey.Escape) { Console.Clear(); return; }
                    if (k == ConsoleKey.A || k == ConsoleKey.LeftArrow) player.Position = new Vec3(Math.Max(-3.2, player.Position.X - 0.65), player.Position.Y, player.Position.Z);
                    if (k == ConsoleKey.D || k == ConsoleKey.RightArrow) player.Position = new Vec3(Math.Min(3.2, player.Position.X + 0.65), player.Position.Y, player.Position.Z);
                }

                if (tick % 14 == 0)
                {
                    double laneX = (rng.Next(0, 5) - 2) * 1.4;
                    var block = scene.Spawn(CreateCube(0.6, 0.6, 0.6, Color.OrangeRed), new Vec3(laneX, 0.4, 28.0), "obstacle");
                    block.Velocity = new Vec3(0, 0, -(0.45 + score * 0.004));
                    block.Spin = new Vec3(0.04, 0.06, 0);
                }

                for (int i = scene.Objects.Count - 1; i >= 0; i--)
                {
                    var obj = scene.Objects[i];
                    if (obj.Tag != "obstacle") continue;
                    obj.Update();

                    if (obj.Overlaps(player))
                    {
                        try { Console.Beep(180, 200); } catch { }
                        Console.Clear();
                        Gui.MessageBox("3D Runner Game Over", "Final Score: " + score);
                        return;
                    }
                    if (obj.Position.Z < -5.0)
                    {
                        scene.Objects.RemoveAt(i);
                        score++;
                    }
                }

                scene.Render(canvas);
                canvas.DrawString("3D RUNNER  |  Score: " + score, font, Color.White, 20, 16);
                canvas.DrawString("[A / D or Left / Right] Steer  |  [ESC] Quit", font, Color.GreenYellow, 20, h - 28);
                canvas.Display();
                tick++;
                Thread.Sleep(20);
            }
        }
    }
}
