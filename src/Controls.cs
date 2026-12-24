using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace YouTubeDownloader
{
    internal sealed class CardPanel : Panel
    {
        public Color BorderColor = Color.FromArgb(228, 230, 235);
        public int CornerRadius = 12;

        public CardPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            UpdateRegion();
        }

        private void UpdateRegion()
        {
            if (Width <= 0 || Height <= 0) return;
            using (GraphicsPath path = CreatePath(new Rectangle(0, 0, Width, Height), CornerRadius))
            {
                Region old = Region;
                Region = new Region(path);
                if (old != null) old.Dispose();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(BackColor);
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = CreatePath(rect, CornerRadius))
            using (Pen pen = new Pen(BorderColor))
            {
                e.Graphics.DrawPath(pen, path);
            }
        }

        internal static GraphicsPath CreatePath(Rectangle rect, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class ModernProgressBar : Control
    {
        private readonly Timer _timer;
        private int _value;
        private int _offset;
        private bool _indeterminate;

        public ModernProgressBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 10;
            _timer = new Timer();
            _timer.Interval = 30;
            _timer.Tick += delegate
            {
                _offset += 9;
                if (_offset > 130) _offset = -30;
                Invalidate();
            };
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int next = Math.Max(0, Math.Min(100, value));
                if (next == _value) return;
                _value = next;
                Invalidate();
            }
        }

        public bool Indeterminate
        {
            get { return _indeterminate; }
            set
            {
                if (_indeterminate == value) return;
                _indeterminate = value;
                if (value)
                {
                    _offset = -30;
                    _timer.Start();
                }
                else
                {
                    _timer.Stop();
                }
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Parent != null ? Parent.BackColor : Color.FromArgb(244, 245, 247));
            Rectangle track = new Rectangle(0, 0, Width, Height);
            using (GraphicsPath trackPath = CardPanel.CreatePath(track, Height / 2))
            using (SolidBrush trackBrush = new SolidBrush(Color.FromArgb(230, 232, 237)))
            {
                e.Graphics.FillPath(trackBrush, trackPath);
            }

            if (_indeterminate)
            {
                int barWidth = Math.Max(40, Width / 4);
                int x = (int)((Width + barWidth) * (_offset / 100.0)) - barWidth;
                if (x < -barWidth) x = -barWidth;
                if (x > Width) x = Width;
                Rectangle fill = new Rectangle(x, 0, barWidth, Height);
                DrawFill(e.Graphics, fill);
            }
            else if (_value > 0)
            {
                int fillWidth = Math.Max(Height, (int)Math.Round(Width * (_value / 100.0)));
                Rectangle fill = new Rectangle(0, 0, Math.Min(Width, fillWidth), Height);
                DrawFill(e.Graphics, fill);
            }
        }

        private void DrawFill(Graphics g, Rectangle rect)
        {
            if (rect.Width <= 0) return;
            using (GraphicsPath path = CardPanel.CreatePath(rect, Height / 2))
            using (LinearGradientBrush brush = new LinearGradientBrush(
                new Rectangle(rect.X, rect.Y, Math.Max(1, rect.Width), Math.Max(1, rect.Height)),
                Color.FromArgb(255, 74, 66), Color.FromArgb(214, 42, 38), LinearGradientMode.Horizontal))
            {
                g.FillPath(brush, path);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Stop();
                _timer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class ThumbnailPanel : Control
    {
        private Image _image;

        public ThumbnailPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(27, 29, 35);
        }

        public void SetImage(Image image)
        {
            Image old = _image;
            _image = image;
            if (old != null) old.Dispose();
            Invalidate();
        }

        public void ClearImage()
        {
            SetImage(null);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Rectangle rect = new Rectangle(0, 0, Width, Height);
            using (GraphicsPath path = CardPanel.CreatePath(rect, 10))
            {
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(27, 29, 35)))
                    e.Graphics.FillPath(bg, path);

                if (_image != null)
                {
                    GraphicsState state = e.Graphics.Save();
                    e.Graphics.SetClip(path, CombineMode.Intersect);
                    float scale = Math.Max((float)Width / _image.Width, (float)Height / _image.Height);
                    int w = (int)Math.Ceiling(_image.Width * scale);
                    int h = (int)Math.Ceiling(_image.Height * scale);
                    int x = (Width - w) / 2;
                    int y = (Height - h) / 2;
                    e.Graphics.DrawImage(_image, new Rectangle(x, y, w, h));
                    e.Graphics.Restore(state);
                }
                else
                {
                    using (SolidBrush circle = new SolidBrush(Color.FromArgb(48, 51, 60)))
                        e.Graphics.FillEllipse(circle, Width / 2 - 22, Height / 2 - 22, 44, 44);
                    Point[] triangle = new Point[]
                    {
                        new Point(Width / 2 - 7, Height / 2 - 11),
                        new Point(Width / 2 - 7, Height / 2 + 11),
                        new Point(Width / 2 + 12, Height / 2)
                    };
                    using (SolidBrush white = new SolidBrush(Color.FromArgb(220, 224, 230)))
                        e.Graphics.FillPolygon(white, triangle);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _image != null)
            {
                _image.Dispose();
                _image = null;
            }
            base.Dispose(disposing);
        }
    }
}
