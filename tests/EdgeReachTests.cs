using System;
using System.Drawing;
using System.Windows.Forms;

namespace PhoneInput
{
    internal static class EdgeReachTests
    {
        private static int count;

        private static void Expect(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException(label);
            count++;
        }

        [STAThread]
        public static void Main()
        {
            var start = new DateTime(2026, 1, 1);
            var window = new Rectangle(-300, 120, 224, 176);
            var edges = new[] { DockStyle.Left, DockStyle.Right, DockStyle.Top, DockStyle.Bottom };
            var cursors = new[] { new Point(-250, 224), new Point(-126, 224), new Point(-172, 170), new Point(-172, 246) };
            for (int i = 0; i < edges.Length; i++)
            {
                PointF target = EdgeReach.Target(edges[i], window, cursors[i], 2, 10);
                Expect(target == new PointF(8, 15), "cursor coordinates on " + edges[i]);
                var reach = new EdgeReach(start, i < 2, target, 0, 0, true);
                reach.Update(start.AddMilliseconds(70), target);
                Expect(reach.Lift > 0 && reach.Paw == 0, "head leads paw");
                reach.Update(start.AddMilliseconds(250), target);
                Expect(reach.Lift > 0 && reach.Lift < 0.5f && reach.Paw == 1, "short reach");
                reach.Update(start.AddMilliseconds(3000), target);
                Expect(reach.Paw == 0 && reach.Lift > 0, "never loop while stationary");
                PointF next = new PointF(-6, 17);
                reach.Update(start.AddMilliseconds(3100), next);
                reach.Update(start.AddMilliseconds(3360), next);
                Expect(reach.Paw == 1, "new movement re-arms paw");
                reach.Release(start.AddMilliseconds(3360));
                reach.Update(start.AddMilliseconds(3500), next);
                Expect(reach.Paw == 0 && reach.Lift > 0, "withdraw paw before head");
                Expect(!reach.Update(start.AddMilliseconds(3610), next) && reach.Lift == 0, "return to peek");
            }
            var quiet = new EdgeReach(start, false, PointF.Empty, 0, 0, false);
            quiet.Update(start.AddMilliseconds(270), PointF.Empty);
            Expect(quiet.Lift == 0 && quiet.Paw == 0, "reduced motion");
            var peek = new EdgeReach(start, true, PointF.Empty, 0.8f, 4f, true);
            Expect(peek.Lift == 0.8f && peek.Tilt == 4f, "start from current idle pose");
            peek.Release(start);
            Expect(peek.Resume(start.AddMilliseconds(25)), "brief pointer jitter");
            Console.WriteLine("Passed {0} docked paw animation checks", count);
        }
    }
}
