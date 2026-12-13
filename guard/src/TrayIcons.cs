using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace VpnAiGuard
{
    public enum ShieldState
    {
        Connected,
        Disconnected,
        Paused
    }

    public static class TrayIcons
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        public static Icon CreateShieldIcon(ShieldState state)
        {
            Color fill;
            Color border;
            switch (state)
            {
                case ShieldState.Connected:
                    fill = Color.FromArgb(34, 197, 94);    // Green
                    border = Color.FromArgb(21, 128, 61);
                    break;
                case ShieldState.Disconnected:
                    fill = Color.FromArgb(239, 68, 68);    // Red
                    border = Color.FromArgb(153, 27, 27);
                    break;
                default:
                    fill = Color.FromArgb(245, 158, 11);   // Amber
                    border = Color.FromArgb(180, 83, 9);
                    break;
            }

            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (var path = new GraphicsPath())
                {
                    path.AddLines(new[]
                    {
                        new PointF(16, 2),
                        new PointF(28, 6.5f),
                        new PointF(27, 17.5f),
                        new PointF(16, 30),
                        new PointF(5, 17.5f),
                        new PointF(4, 6.5f)
                    });
                    path.CloseFigure();

                    using (var brush = new SolidBrush(fill))
                    using (var pen = new Pen(border, 2f))
                    {
                        g.FillPath(brush, path);
                        g.DrawPath(pen, path);
                    }
                }

                using (var symbolPen = new Pen(Color.White, 2.8f))
                {
                    symbolPen.StartCap = LineCap.Round;
                    symbolPen.EndCap = LineCap.Round;
                    symbolPen.LineJoin = LineJoin.Round;

                    if (state == ShieldState.Connected)
                    {
                        g.DrawLines(symbolPen, new[]
                        {
                            new PointF(10.5f, 16.5f),
                            new PointF(14.5f, 20.5f),
                            new PointF(22f, 11.5f)
                        });
                    }
                    else if (state == ShieldState.Disconnected)
                    {
                        g.DrawLine(symbolPen, 11.5f, 11.5f, 20.5f, 20.5f);
                        g.DrawLine(symbolPen, 20.5f, 11.5f, 11.5f, 20.5f);
                    }
                    else
                    {
                        g.DrawLine(symbolPen, 12.5f, 11.5f, 12.5f, 20.5f);
                        g.DrawLine(symbolPen, 19.5f, 11.5f, 19.5f, 20.5f);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }
    }
}
