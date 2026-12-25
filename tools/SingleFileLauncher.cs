using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace PhoneInput.SingleFile
{
    /// <summary>
    /// Bootstrapper for the single-file distribution. The payload (main exe and
    /// its DLLs) is embedded as a zip resource; on first run it is extracted to
    /// a per-build cache directory and the real application is launched from
    /// there. Subsequent launches reuse the cache.
    /// </summary>
    internal static class Program
    {
        private const string PayloadResource = "PhoneInput.Payload.zip";

        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                byte[] payload = ReadPayload();
                string hash = Hash(payload);
                string exeName = FindExeName(payload);
                if (string.IsNullOrEmpty(exeName))
                {
                    throw new InvalidDataException("单文件包内缺少主程序。");
                }

                string exePath = EnsureExtracted(payload, hash, exeName);
                ProcessStartInfo start = new ProcessStartInfo(exePath, JoinArguments(args));
                start.WorkingDirectory = Path.GetDirectoryName(exePath);
                start.UseShellExecute = false;
                using (Process process = Process.Start(start))
                {
                    if (process == null)
                    {
                        return 1;
                    }
                    process.WaitForExit();
                    return process.ExitCode;
                }
            }
            catch (Exception ex)
            {
                try
                {
                    MessageBox.Show("轻语启动失败：\n\n" + ex.Message, "轻语 AirType",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch (Exception) { }
                return 1;
            }
        }

        private static byte[] ReadPayload()
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            using (Stream stream = assembly.GetManifestResourceStream(PayloadResource))
            {
                if (stream == null)
                {
                    throw new InvalidDataException("单文件包缺少内嵌载荷。");
                }
                using (MemoryStream memory = new MemoryStream())
                {
                    stream.CopyTo(memory);
                    return memory.ToArray();
                }
            }
        }

        private static string Hash(byte[] payload)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] digest = sha.ComputeHash(payload);
                StringBuilder builder = new StringBuilder();
                for (int i = 0; i < Math.Min(8, digest.Length); i++)
                {
                    builder.Append(digest[i].ToString("x2"));
                }
                return builder.ToString();
            }
        }

        private static string FindExeName(byte[] payload)
        {
            using (MemoryStream memory = new MemoryStream(payload))
            using (ZipArchive archive = new ZipArchive(memory, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string name = Path.GetFileName(entry.FullName);
                    if (name.StartsWith("AirType", StringComparison.OrdinalIgnoreCase) &&
                        name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        return name;
                    }
                }
            }
            return null;
        }

        private static string EnsureExtracted(byte[] payload, string hash, string exeName)
        {
            string root = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AirType", "single-" + hash);
            string exePath = Path.Combine(root, exeName);
            string marker = Path.Combine(root, ".ok");

            try
            {
                if (File.Exists(marker) && File.Exists(exePath) &&
                    string.Equals(File.ReadAllText(marker).Trim(), hash, StringComparison.Ordinal))
                {
                    CleanupOldCaches(root);
                    return exePath;
                }
                ExtractTo(payload, hash, root);
                CleanupOldCaches(root);
                if (File.Exists(exePath))
                {
                    return exePath;
                }
            }
            catch (Exception)
            {
                // Cache may be locked by a running instance; fall back to a
                // private per-launch directory.
            }

            string fallback = Path.Combine(Path.GetTempPath(), "AirTypeSingle-" + Guid.NewGuid().ToString("N"));
            ExtractTo(payload, hash, fallback);
            return Path.Combine(fallback, exeName);
        }

        private static void ExtractTo(byte[] payload, string hash, string root)
        {
            string tempRoot = root + ".tmp-" + Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(tempRoot);
            using (MemoryStream memory = new MemoryStream(payload))
            using (ZipArchive archive = new ZipArchive(memory, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string name = Path.GetFileName(entry.FullName);
                    if (string.IsNullOrEmpty(name) || !string.Equals(name, entry.FullName, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    string destination = Path.Combine(tempRoot, name);
                    entry.ExtractToFile(destination, true);
                }
            }
            File.WriteAllText(Path.Combine(tempRoot, ".ok"), hash);

            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
            Directory.Move(tempRoot, root);
        }

        private static void CleanupOldCaches(string keepRoot)
        {
            try
            {
                string parent = Path.GetDirectoryName(keepRoot);
                if (parent == null || !Directory.Exists(parent))
                {
                    return;
                }
                foreach (string dir in Directory.GetDirectories(parent, "single-*"))
                {
                    if (string.Equals(dir, keepRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    try { Directory.Delete(dir, true); } catch (Exception) { }
                }
            }
            catch (Exception) { }
        }

        private static string JoinArguments(string[] args)
        {
            if (args == null || args.Length == 0)
            {
                return string.Empty;
            }
            List<string> parts = new List<string>();
            foreach (string arg in args)
            {
                if (arg.Length == 0)
                {
                    parts.Add("\"\"");
                }
                else if (arg.IndexOfAny(new char[] { ' ', '\t', '"' }) >= 0)
                {
                    parts.Add("\"" + arg.Replace("\"", "\\\"") + "\"");
                }
                else
                {
                    parts.Add(arg);
                }
            }
            return string.Join(" ", parts.ToArray());
        }
    }
}
