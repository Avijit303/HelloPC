using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal enum Phase { Quiet, Listening, Thinking, Speaking }

internal sealed class VoiceOrb : Control
{
    readonly Timer clock = new Timer { Interval = 33 };
    readonly PointF[] contour = new PointF[80];
    double time, strength;
    volatile int level;
    Phase phase;
    internal static readonly Color Night = Color.FromArgb(10, 13, 34);

    internal VoiceOrb()
    {
        DoubleBuffered = true;
        BackColor = Night;
        ResizeRedraw = true;
        clock.Tick += delegate {
            if (!Visible || FindForm().WindowState == FormWindowState.Minimized) return;
            strength += (Math.Min(1, level / 45.0) - strength) * .29;
            time += .033;
            Invalidate();
        };
    }

    internal void SetPhase(Phase value)
    {
        phase = value;
        strength = level = 0;
        clock.Enabled = phase != Phase.Quiet;
        Invalidate();
    }

    internal void Meter(int value) { level = value; }

    protected override void Dispose(bool disposing)
    {
        if (disposing) clock.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(Width / 2f, Height / 2f);
        float scale = Math.Min(Width, Height) / 200f;
        g.ScaleTransform(scale, scale);
        bool thinking = phase == Phase.Thinking;
        bool speaking = phase == Phase.Speaking;
        double t = time * (thinking ? 2.8 : speaking ? 2 : 1.15);
        double energy = speaking ? .45 + .28 * Math.Sin(7*t) : strength;
        Color cool = speaking ? Color.FromArgb(255,114,166) : Color.FromArgb(51,251,245);
        Color warm = thinking ? Color.FromArgb(161,109,255) : Color.FromArgb(255,64,193);
        if (phase == Phase.Quiet) cool = warm = Color.SlateGray;
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(-99,-99,198,198);
            using (var glow = new PathGradientBrush(path))
            {
                glow.CenterColor = Color.FromArgb(180,78,56,255);
                glow.SurroundColors = new[]{ Color.FromArgb(0,Night) };
                g.FillPath(glow,path);
            }
        }
        for (int j=0; j<26; j++)
        {
            double u=j/25.0;
            for(int i=0;i<contour.Length;i++)
            {
                double a=i*Math.PI*2/contour.Length;
                double r=56+energy*9 + (9+energy*5)*Math.Sin(3*a+t+4*u)
                    + 6*Math.Cos(2*a-1.4*t+6*u) + 4*Math.Sin(5*a-t+u);
                double x=r*Math.Cos(a), y=r*Math.Sin(a);
                contour[i]=new PointF((float)x,(float)(y*(.62+.37*Math.Cos(6.28*u+t*.55))+13*Math.Sin(a*2+u*6+t)));
            }
            using(var paint=new LinearGradientBrush(new Point(-70,-44),new Point(70,44),cool,warm))
            {
                Color mid=phase==Phase.Quiet ? Color.SlateGray : Color.FromArgb(105,103,255);
                paint.InterpolationColors=new ColorBlend {
                    Colors=new[]{cool,mid,warm}, Positions=new[]{0f,.5f,1f} };
                using(var pen=new Pen(paint,j%6==0 ? 1.8f : .65f))
                    g.DrawClosedCurve(pen,contour);
            }
        }
    }
}
