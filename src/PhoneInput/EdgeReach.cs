using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PhoneInput
{
    // Coordinates are in pet units. X runs along the edge, Y goes into the screen.
    internal sealed class EdgeReach
    {
        private readonly bool _side;
        private readonly bool _animate;
        private readonly float _startLift, _startTilt;
        private readonly DateTime _entered;
        private DateTime _stroke, _lastTick, _left;
        private PointF _aim;
        private float _shoulder, _releaseLift, _releaseTilt, _releasePaw;
        private PointF _rest;
        public float Lift { get; private set; }
        public float Tilt { get; private set; }
        public float Paw { get; private set; }

        public static PointF Target(DockStyle edge, Rectangle window, Point cursor, float scale, float margin)
        {
            float x = (cursor.X - window.Left - window.Width / 2f) / scale;
            float y = (cursor.Y - window.Top - window.Height / 2f) / scale;
            if (edge == DockStyle.Left || edge == DockStyle.Right)
                return new PointF(y, window.Width / (2 * scale) - margin + (edge == DockStyle.Left ? x : -x));
            return new PointF(x, window.Height / (2 * scale) - margin + (edge == DockStyle.Top ? y : -y));
        }

        public EdgeReach(DateTime now, bool side, PointF target, float lift, float tilt, bool animate)
        {
            _side = side;
            _animate = animate;
            _startLift = Lift = lift;
            _startTilt = Tilt = tilt;
            _entered = _lastTick = now;
            _aim = target;
            _rest = target;
            BeginStroke(now, target);
        }

        private void BeginStroke(DateTime now, PointF target)
        {
            _stroke = now;
            // Commit to one paw per stroke so crossing the midline never flips the cat.
            _shoulder = _side ? 14f : (target.X < 0 ? -17f : 17f);
        }

        private static float Smooth(double value)
        {
            float t = (float)Math.Max(0, Math.Min(1, value));
            return t * t * (3 - 2 * t);
        }

        // Crossing the transparent outline for a frame should not replay the gesture.
        public bool Resume(DateTime now)
        {
            if (_left == default(DateTime) || (now - _left).TotalMilliseconds > 40) return false;
            _left = default(DateTime);
            return true;
        }

        public void Release(DateTime now)
        {
            if (_left != default(DateTime)) return;
            _left = now;
            _releaseLift = Lift;
            _releaseTilt = Tilt;
            _releasePaw = Paw;
        }

        public bool Update(DateTime now, PointF cursor)
        {
            if (_left != default(DateTime))
            {
                double elapsed = (now - _left).TotalMilliseconds;
                Paw = _releasePaw * (1 - Smooth(elapsed / 130));
                Lift = _releaseLift * (1 - Smooth(elapsed / 245));
                Tilt = _releaseTilt * (1 - Smooth(elapsed / 210));
                return _animate && elapsed < 245;
            }
            if (!_animate) return true;
            float follow = 1 - (float)Math.Exp(-Math.Max(0, (now - _lastTick).TotalMilliseconds) / 75);
            _lastTick = now;
            _aim.X += (cursor.X - _aim.X) * follow;
            _aim.Y += (cursor.Y - _aim.Y) * follow;
            double age = (now - _stroke).TotalMilliseconds;
            float dx = cursor.X - _rest.X, dy = cursor.Y - _rest.Y;
            if (age < 650) _rest = cursor;
            else if (dx * dx + dy * dy >= 81)
            {
                _rest = cursor;
                BeginStroke(now, cursor);
                age = 0;
            }
            // Lead with the head, reach, then curl the paw back. Rest until the pointer moves.
            float rise = Smooth((now - _entered).TotalMilliseconds / 210);
            Paw = Smooth((age - 75) / 165) * (1 - Smooth((age - 300) / 230));
            float raised = Math.Max(_startLift, 0.39f + 0.085f * Paw);
            Lift = _startLift + (raised - _startLift) * rise;
            float lean = Math.Max(-1, Math.Min(1, _aim.X / 22)) * (_side ? -3 : 3);
            Tilt = _startTilt + (lean - _startTilt) * rise;
            return true;
        }

        public void Draw(Graphics g, Bitmap sprite, DockStyle edge, RectangleF bounds)
        {
            if (sprite == null || Paw <= 0) return;
            // Keep the pads beside the cheek, even for a pointer directly over an eye.
            float along = _side ? Math.Max(6, Math.Min(21, _aim.X))
                : Math.Sign(_shoulder) * Math.Max(14, Math.Min(23, Math.Sign(_shoulder) * _aim.X));
            float reach = Math.Max(12, Math.Min(_side ? 25 : 20, _aim.Y + 6));
            float arc = 3 * (float)Math.Sin(Math.PI * Paw) * Math.Sign(_shoulder);
            float tip = _shoulder + (along - _shoulder) * Paw + arc;
            float depth = -2 + (reach + 2) * Paw;
            float angle = (float)(Math.Atan2(tip - _shoulder, depth + 9) * 180 / Math.PI);
            GraphicsState state = g.Save();
            try
            {
                g.TranslateTransform(_side ? (edge == DockStyle.Left ? bounds.Left : bounds.Right) : bounds.Left + bounds.Width / 2,
                    _side ? bounds.Top + bounds.Height / 2 : (edge == DockStyle.Top ? bounds.Top : bounds.Bottom));
                if (_side) g.RotateTransform(90);
                if (edge == DockStyle.Top || edge == DockStyle.Right) g.ScaleTransform(1, -1);
                g.TranslateTransform(tip, -depth);
                g.RotateTransform(angle);
                if (_shoulder < 0) g.ScaleTransform(-1, 1);
                g.DrawImage(sprite, new RectangleF(-7.5f, 0, 15, 15f * sprite.Height / sprite.Width));
            }
            finally { g.Restore(state); }
        }
    }
}
