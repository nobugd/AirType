using System;
using System.Windows.Forms;

namespace PhoneInput
{
    // Separate assembly: exercise the real probe, not the keyboard test double.
    internal static class FocusTests
    {
        private static int count;

        private static void Expect(bool pass, string label)
        {
            if (!pass) throw new InvalidOperationException(label);
            count++;
        }

        [STAThread]
        public static void Main()
        {
            Expect(InputFocusProbe.IsWordView("WINWORD", "OpusApp", "_WwG"), "Word document view");
            Expect(InputFocusProbe.IsWordView("Wps", "OpusApp", "_WwG"), "WPS Qt document group");
            Expect(!InputFocusProbe.IsWordView("wps", "OpusApp", "OpusApp"), "WPS frame");
            Expect(!InputFocusProbe.IsWordView("WINWORD", "OpusApp", "NetUIHWND"), "Word ribbon");
            Expect(!InputFocusProbe.IsWordView("WINWORD", "#32770", "_WwG"), "dialog");
            Expect(!InputFocusProbe.IsWordView("other", "OpusApp", "_WwG"), "unrelated process");
            Expect(!InputFocusProbe.IsDocumentTarget("WINWORD", false, true), "read-only selection");
            Expect(!InputFocusProbe.IsDocumentTarget("chrome", true, false), "web page");
            Expect(!InputFocusProbe.IsDocumentTarget("other", false, null), "unknown document");
            Expect(InputFocusProbe.IsDocumentTarget("other", false, false), "writable selection");
            Expect(InputFocusProbe.IsDocumentTarget("notepad", false, null), "legacy document");
            Expect(RemoteInput.IsKnownClientProcess("mstsc"), "RDP client process");
            Expect(RemoteInput.IsKnownClientProcess("ToDesk"), "ToDesk process");
            Expect(RemoteInput.IsKnownClientProcess("SunloginClient"), "Sunlogin process");
            Expect(!RemoteInput.IsKnownClientProcess("notepad"), "regular app is not remote");
            Expect(RemoteInput.IsKnownClientClass("TscShellContainerClass"), "RDP window class");
            Expect(!RemoteInput.IsKnownClientClass("Notepad"), "regular window class");
            using (var form = new Form())
            using (var field = new TextBox())
            {
                form.Controls.Add(field);
                Expect(InputFocusProbe.Identify(form.Handle, field.Handle) == "edit", "editable");
                field.ReadOnly = true;
                Expect(InputFocusProbe.Identify(form.Handle, field.Handle) == null, "read-only");
                field.ReadOnly = false;
                field.UseSystemPasswordChar = true;
                Expect(InputFocusProbe.Identify(form.Handle, field.Handle) == null, "password");
                field.UseSystemPasswordChar = false;
                field.Enabled = false;
                Expect(InputFocusProbe.Identify(form.Handle, field.Handle) == null, "disabled");
            }
            Console.WriteLine("Passed {0} focus checks", count);
        }
    }
}
