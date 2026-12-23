using System;
using System.Threading;
using System.Windows.Forms;

namespace PhoneInput
{
    internal static class Program
    {
        internal static readonly int ShowWindowMessage =
            unchecked((int)NativeMethods.RegisterWindowMessage("PhoneInput.ShowWindow.7F3A1D2C"));

        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, @"Local\PhoneInput.SingleInstance.7F3A1D2C", out createdNew))
            {
                if (!createdNew)
                {
                    IntPtr target = NativeMethods.FindWindow(null, "轻语 AirType");
                    if (target == IntPtr.Zero)
                    {
                        target = new IntPtr(unchecked((int)NativeMethods.HWND_BROADCAST));
                    }
                    NativeMethods.PostMessage(target,
                        (uint)ShowWindowMessage, IntPtr.Zero, IntPtr.Zero);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                {
                    MessageBox.Show("轻语遇到了一点问题，需要关闭。\n\n" + e.Exception.Message,
                        "轻语 AirType", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    Application.Exit();
                };

                Application.Run(new MainForm());
                GC.KeepAlive(mutex);
            }
        }
    }
}
