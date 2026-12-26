using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Threading;

namespace PhoneInput
{
    // This assembly deliberately excludes NativeMethods.cs. It cannot send real keystrokes.
    internal static class NativeMethods
    {
        public const uint INPUT_KEYBOARD = 1, KEYEVENTF_KEYUP = 2, KEYEVENTF_UNICODE = 4;
        public const ushort VK_RETURN = 13, VK_SHIFT = 16, VK_BACK = 8;
        public struct GUITHREADINFO { public int cbSize; public IntPtr hwndFocus; }
        public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
        public struct INPUTUNION { public KEYBDINPUT ki; }
        public struct INPUT { public uint type; public INPUTUNION u; }
        public static int Focus = 1, Calls, Enters, Backspaces;
        public static bool Ctrl;
        public static short GetAsyncKeyState(int key) { return (short)(Ctrl && key == 17 ? -32768 : 0); }
        public static bool Fail;
        public static Action AfterBatch;
        public static StringBuilder Buffer = new StringBuilder();
        public static IntPtr GetForegroundWindow() { return (IntPtr)Focus; }
        public static uint GetWindowThreadProcessId(IntPtr w, out uint pid) { pid = 0; return 1; }
        public static int GetClassName(IntPtr w, StringBuilder b, int size) { return 0; }
        public static bool GetGUIThreadInfo(uint id, ref GUITHREADINFO info) { info.hwndFocus = (IntPtr)Focus; return true; }
        public static uint MapVirtualKey(uint key, uint dummy) { return key; }
        public static uint SendInput(uint count, INPUT[] events, int size)
        {
            Calls++;
            if (Fail) return 0;
            bool shift = false;
            foreach (INPUT e in events)
            {
                KEYBDINPUT k = e.u.ki;
                bool down = (k.dwFlags & KEYEVENTF_KEYUP) == 0;
                if (k.wVk == VK_SHIFT) shift = down;
                if (!down) continue;
                if (k.wVk == VK_BACK) { Backspaces++; if (Buffer.Length > 0) Buffer.Length--; }
                else if (k.wVk == VK_RETURN) { if (shift) Buffer.Append('\n'); else Enters++; }
                else if (k.wVk == 0) Buffer.Append((char)k.wScan);
            }
            if (AfterBatch != null) AfterBatch();
            return count;
        }
    }

    internal static class InputFocusProbe
    {
        public static string Identity = "editor";
        public static string Identify(IntPtr w, IntPtr child) { return Identity; }
    }

    internal static class InputTests
    {
        private static string token = "test";
        private static readonly List<string> history = new List<string>();
        private static readonly LiveSyncSession service = new LiveSyncSession(() => token, history.Add);
        private static int passed;

        private static void Expect(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException(label);
            passed++;
        }

        private static int Apply(string session, int version, string action, string text = "", int prefix = 0, int suffix = 0, string id = null)
        {
            var r = new SyncRequest { Id = id ?? Guid.NewGuid().ToString(), Session = session, Version = version,
                Action = action, Text = text, Prefix = prefix, Suffix = suffix };
            return service.Apply(token, r).Status;
        }

        private static int Post(int port, string path, string id, string action, int version, int prefix, string body, string key)
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + "/api/" + path);
            request.Proxy = null;
            request.Method = "POST";
            request.ContentType = "text/plain;charset=UTF-8";
            request.Timeout = 4000;
            request.ServicePoint.Expect100Continue = false;
            request.Headers["X-Token"] = key;
            request.Headers["X-Request-Id"] = id;
            request.Headers["X-Check-Focus"] = "1";
            request.Headers["X-Sync-Action"] = action;
            request.Headers["X-Sync-Session"] = "http-session";
            request.Headers["X-Sync-Version"] = version.ToString();
            request.Headers["X-Sync-Prefix"] = prefix.ToString();
            request.Headers["X-Sync-Suffix"] = "0";
            byte[] bytes = Encoding.UTF8.GetBytes(body);
            request.ContentLength = bytes.Length;
            if (bytes.Length > 0)
            {
                using (var output = request.GetRequestStream()) output.Write(bytes,0,bytes.Length);
            }
            HttpWebResponse response;
            try { response = (HttpWebResponse)request.GetResponse(); }
            catch (WebException ex)
            {
                if (ex.Response == null) throw;
                response = (HttpWebResponse)ex.Response;
            }
            using (response)
            using (var input = new System.IO.StreamReader(response.GetResponseStream()))
            {
                string json = input.ReadToEnd();
                if (response.StatusCode == HttpStatusCode.OK && path == "ping" && !json.Contains("\"ready\":true"))
                    throw new Exception("missing focus hint");
                return (int)response.StatusCode;
            }
        }

        private static void CheckHttp()
        {
            using (var server = new LocalHttpServer(0, () => token, history.Add, IPAddress.Loopback))
            {
                int port = server.Port;
                Expect(Post(port,"ping","p","",0,0,"",token) == 200,"focus preview");
                Expect(Post(port,"send","q","",0,0,"abc","old") == 401,"old token rejected");
                Expect(Post(port,"sync","r","update",0,0,"你好",token) == 200,"HTTP initial");
                int calls = NativeMethods.Calls;
                Expect(Post(port,"sync","s","check",1,0,"",token) == 200 && NativeMethods.Calls==calls,"HTTP empty check");
                Expect(Post(port,"sync","t","stop",1,2,"世界",token) == 200 && history[history.Count-1]=="你好世界","HTTP delta");
                Expect(Post(port,"sync","t","stop",1,2,"世界",token) == 409,"HTTP duplicate rejected");
                Expect(Post(port,"send","u","",0,0,"单条",token) == 200,"HTTP send");
            }
        }

        [STAThread]
        public static void Main(string[] args)
        {
            if (args.Length == 1 && args[0] == "serve")
            {
                using (var server = new LocalHttpServer(0, () => token, delegate { }, IPAddress.Loopback))
                {
                    Console.WriteLine("http://127.0.0.1:" + server.Port + "/?t=test");
                    Thread.Sleep(600000);
                }
                return;
            }
            Expect(Apply("a",0,"update","甲乙") == 200, "initial");
            Expect(Apply("b",0,"update","乙") == 409 && Apply(null,0,"send","乙") == 409, "exclusive owner");
            Expect(Apply("b",0,"abort") == 200 && Apply("a",1,"check") == 200 && NativeMethods.Calls == 1,"late abort + heartbeat");
            Expect(Apply("a",0,"update","重") == 409 && Apply("a",1,"update","重",3) == 400, "bad version and range");
            Expect(Apply("a",1,"update","丙",1,1) == 200 && NativeMethods.Buffer.ToString() == "甲丙乙", "local patch");
            Expect(Apply("a",2,"enter","",3,0,"enter1") == 200 && history[0] == "甲丙乙", "submit records full text");
            Expect(Apply("a",2,"enter","",3,0,"enter1") == 409 && NativeMethods.Enters == 1, "no double Enter");
            Expect(Apply("a",3,"update","丁") == 200 && Apply("a",4,"stop") == 200 && NativeMethods.Buffer.ToString() == "甲丙乙", "clear before stop");
            Expect(Apply("a",0,"update","甲") == 409, "closed session");
            Expect(Apply(null,0,"enter","单条",0,0,"one") == 200 && Apply(null,0,"enter","单条",0,0,"one") == 409 && NativeMethods.Enters == 2, "dedup ordinary");
            Expect(Apply("c",0,"update","初") == 200 && Apply("c",1,"stop","稿",1) == 200 && history[2] == "初稿", "final patch");
            Expect(Apply("d",0,"update","字") == 200,"focus setup");
            InputFocusProbe.Identity = "different";
            Expect(Apply("d",1,"check") == 422 && Apply("d",1,"enter","字") == 409, "same HWND new control");
            InputFocusProbe.Identity = null;
            Expect(Apply(null,0,"send","a") == 412, "not editable, nothing written");
            InputFocusProbe.Identity = "third";
            int deletes = NativeMethods.Backspaces;
            Expect(Apply("e",0,"update","文😀") == 200 && Apply("e",1,"update","",1) == 422 && NativeMethods.Backspaces == deletes, "emoji protection");
            Expect(Apply("f",0,"update",new string('z',129)) == 200 && Apply("f",1,"update","a") == 422 && NativeMethods.Backspaces == deletes, "large backspace protection");
            NativeMethods.Buffer.Clear();
            Expect(Apply(null,0,"send","a\r\nb\tc😀") == 200 && NativeMethods.Buffer.ToString()=="a\nb    c😀" && NativeMethods.Enters == 2, "multiline and surrogate pair");
            Expect(Apply(null,0,"send","\ud800") == 400 && Apply(null,0,"send",new string('a',10001)) == 400, "validation");
            NativeMethods.AfterBatch = () => NativeMethods.Focus++;
            int calls = NativeMethods.Calls;
            Expect(Apply(null,0,"enter",new string('a',2000)) == 422 && NativeMethods.Calls == calls+1 && NativeMethods.Enters == 2, "focus between batches");
            Expect(Apply(null,0,"enter","a") == 422 && NativeMethods.Enters == 2, "focus before Enter");
            NativeMethods.AfterBatch = () => token = "changed";
            Expect(Apply(null,0,"enter","a") == 422 && NativeMethods.Enters == 2, "token rotation before Enter");
            NativeMethods.AfterBatch = null;
            NativeMethods.Fail = true;
            Expect(Apply(null,0,"enter","a") == 422 && NativeMethods.Enters == 2, "injection failure");
            NativeMethods.Fail = false;
            NativeMethods.Ctrl = true;
            Expect(Apply(null,0,"enter","blocked") == 422 && NativeMethods.Enters == 2, "held Ctrl");
            NativeMethods.Ctrl = false;
            // Real native messages go only to our own invisible, unparented TextBox.
            using (var edit = new System.Windows.Forms.TextBox())
            {
                edit.Multiline = true;
                string before = new string('甲',10000);
                string after = "乙" + before.Substring(1);
                edit.Text = "left" + before + "right";
                edit.Select(10004,0);
                Func<bool> same = delegate { return true; };
                Expect(NativeEdit.Revise(edit.Handle,4,before,after,same) && edit.Text == "left" + after + "right", "10k native first edit");
                Expect(edit.SelectionStart == 10004 && edit.SelectionLength == 0, "caret restored");
                edit.Select(4,0);
                Expect(!NativeEdit.Revise(edit.Handle,4,after,"bad",same), "moved caret protected");
                edit.Select(10004,0);
                Expect(!NativeEdit.Revise(edit.Handle,4,before,"bad",same), "divergent document protected");
                Expect(NativeEdit.Revise(edit.Handle,4,after,"一\n😀",same) && edit.Text == "left一\r\n😀right", "native multiline");
                Expect(NativeEdit.Revise(edit.Handle,4,"一\n😀","一\n😂",same), "native emoji change");
                Expect(NativeEdit.Revise(edit.Handle,4,"一\n😂","",same) && edit.Text=="leftright", "native clear");
            }
            var h = new Dictionary<string,string>{{"x-request-id","test"},{"x-sync-session","s"},{"x-sync-action","update"},
                {"x-sync-prefix","0"},{"x-sync-suffix","0"},{"x-sync-version","0"}};
            Expect(SyncRequest.Parse(true,h,new byte[]{255}) == null, "invalid UTF8");
            h["x-sync-prefix"] = "-1";
            Expect(SyncRequest.Parse(true,h,new byte[0]) == null, "negative offset");
            for (int n=0;n<3;n++)
            {
                NativeMethods.Buffer.Clear();
                calls = NativeMethods.Calls;
                string value = new string('文',10000);
                var watch = Stopwatch.StartNew();
                Expect(Apply(null,0,"send",value)==200 && NativeMethods.Buffer.ToString()==value && NativeMethods.Calls-calls==20, "10k batches");
                Console.WriteLine("10000 chars / 20 mock batches: {0:F2} ms",watch.Elapsed.TotalMilliseconds);
            }
            CheckHttp();
            Console.WriteLine("Passed {0} input checks (no real keyboard)",passed);
        }
    }
}
