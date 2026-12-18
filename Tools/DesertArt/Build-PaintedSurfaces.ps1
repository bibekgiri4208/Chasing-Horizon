param([string]$Root = (Resolve-Path "$PSScriptRoot/../..").Path)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;

public static class DesertSurfacePainting
{
    const int Size = 1024;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static float Next(Random r, float a, float b) { return a + (float)r.NextDouble() * (b - a); }
    static Color Hex(string value) { return ColorTranslator.FromHtml(value); }
    static string N(float v) { return v.ToString("0.##", Inv); }

    public static void Build(string directory)
    {
        Directory.CreateDirectory(directory);
        Paint(directory, false);
        Paint(directory, true);
    }

    static void Paint(string directory, bool road)
    {
        string name = road ? "Painted Track" : "Painted Sand";
        Color baseColor = Hex(road ? "#B49678" : "#E4BE96");
        string[] colors = road
            ? new [] { "#987452", "#C5A382", "#D7B68E", "#AD855F", "#BC9470" }
            : new [] { "#D0A475", "#ECCCAB", "#F7DCBB", "#D5A375", "#E2B78D" };
        var random = new Random(road ? 48279 : 91367);
        var svg = new StringBuilder();
        svg.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1024\" height=\"1024\" viewBox=\"0 0 1024 1024\">");
        svg.Append("<title>" + name + " - layered gouache surface study</title>");
        svg.Append("<rect width=\"1024\" height=\"1024\" fill=\"" + ColorTranslator.ToHtml(baseColor) + "\"/>");
        using (var bitmap = new Bitmap(Size, Size, PixelFormat.Format32bppArgb))
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(baseColor);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.CompositingQuality = CompositingQuality.HighQuality;

            // Broad, asymmetric pigment washes. Different lengths, directions,
            // widths and translucent overlaps; no lattice or periodic wave.
            for (int i = 0; i < 35; i++)
            {
                float x = Next(random, 0, Size), y = Next(random, 0, Size);
                float angle = Next(random, -.8f, 2.5f), length = Next(random, 130, 520);
                float dx = (float)Math.Cos(angle) * length, dy = (float)Math.Sin(angle) * length;
                Stroke(graphics, svg, new float[] {
                    x,y, x+dx*.25f+Next(random,-80,80),y+dy*.25f+Next(random,-80,80),
                    x+dx*.72f+Next(random,-100,100),y+dy*.72f+Next(random,-100,100),x+dx,y+dy },
                    Next(random, 80, 235), Hex(colors[i % colors.Length]), Next(random, .045f, .10f), true);
            }

            // Authored brush gestures, deliberately uneven and broken. They
            // supply the direction of the painting without becoming dune bands.
            float[][] gestures = {
                new float[]{-70,166, 53,97, 177,207, 282,160},
                new float[]{351,74, 414,129, 502,67, 548,109},
                new float[]{708,196, 765,156, 872,209, 913,172},
                new float[]{119,396, 181,352, 230,397, 272,362},
                new float[]{431,305, 494,268, 553,330, 618,303},
                new float[]{825,446, 898,415, 969,455, 1079,395},
                new float[]{296,580, 365,541, 432,601, 488,563},
                new float[]{606,716, 654,673, 743,721, 810,682},
                new float[]{29,868, 102,819, 152,875, 207,841},
                new float[]{417,953, 472,914, 540,962, 583,932}
            };
            for (int i = 0; i < gestures.Length; i++)
                Stroke(graphics, svg, gestures[i], road ? 16 : 12,
                    Hex(colors[(i + 2) % colors.Length]), road ? .11f : .16f, true);

            // Small clustered, tapered dry-brush daubs: not a uniform field of
            // dots or identical parallel ripples. Leave plenty of quiet pigment.
            for (int cluster = 0; cluster < 38; cluster++)
            {
                float cx = Next(random, 0, Size), cy = Next(random, 0, Size);
                int marks = random.Next(3, 9);
                for (int j = 0; j < marks; j++)
                {
                    float x = cx + Next(random, -65, 65), y = cy + Next(random, -45, 45);
                    float length = Next(random, 7, road ? 30 : 38), bend = Next(random, -7, 7);
                    var curve = new float[] { x,y, x+length*.22f,y+bend,
                        x+length*.76f,y-bend*.4f,x+length,y+Next(random,-7,7) };
                    Stroke(graphics, svg, curve, Next(random, 1.5f, 6.5f),
                        Hex(colors[random.Next(colors.Length)]), Next(random, .17f, .42f), false);
                }
            }
            // Fine embedded grain is sparse and low contrast, never a bitmap
            // noise overlay. Toroidal drawing keeps the source itself seamless.
            for (int i = 0; i < 12000; i++)
            {
                float x = Next(random, 0, Size), y = Next(random, 0, Size);
                float w = Next(random, .45f, 1.5f), h = Next(random, .3f, 1);
                Color c = Hex(colors[random.Next(colors.Length)]);
                using (var brush = new SolidBrush(Color.FromArgb(random.Next(14, 45), c)))
                    graphics.FillEllipse(brush, x, y, w, h);
            }
            bitmap.Save(Path.Combine(directory, name + ".png"), ImageFormat.Png);
        }
        svg.Append("</svg>");
        File.WriteAllText(Path.Combine(directory, name + ".svg"), svg.ToString());
    }

    static void Stroke(Graphics graphics, StringBuilder svg, float[] p, float width, Color color, float opacity, bool wash)
    {
        int layers = wash ? 4 : 1;
        for (int layer = layers - 1; layer >= 0; layer--)
        {
            float size = width * (1 + layer * .32f);
            float alpha = opacity * (wash ? .28f : 1);
            using (var pen = new Pen(Color.FromArgb((int)(alpha * 255), color), size))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                for (int ox = -1; ox <= 1; ox++)
                    for (int oy = -1; oy <= 1; oy++)
                    {
                        float sx = ox * Size, sy = oy * Size;
                        graphics.DrawBezier(pen, p[0]+sx,p[1]+sy,p[2]+sx,p[3]+sy,p[4]+sx,p[5]+sy,p[6]+sx,p[7]+sy);
                        svg.Append("<path fill=\"none\" stroke=\"" + ColorTranslator.ToHtml(color) +
                            "\" stroke-opacity=\"" + N(alpha) + "\" stroke-width=\"" + N(size) +
                            "\" stroke-linecap=\"round\" d=\"M" + N(p[0]+sx) + " " + N(p[1]+sy) +
                            " C" + N(p[2]+sx) + " " + N(p[3]+sy) + " " + N(p[4]+sx) + " " +
                            N(p[5]+sy) + " " + N(p[6]+sx) + " " + N(p[7]+sy) + "\"/>");
                    }
            }
        }
    }
}
'@
[DesertSurfacePainting]::Build((Join-Path $Root 'ArtSource/Desert Dune'))
Write-Output 'Painted sand and compacted earth source PNG/SVG assets created.'
