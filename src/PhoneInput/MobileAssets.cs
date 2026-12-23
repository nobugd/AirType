using System;
using System.IO;
using System.Reflection;

namespace PhoneInput
{
    internal static class MobileAssets
    {
        public static readonly byte[] Index = Load("PhoneInput.mobile.index.html");
        public static readonly byte[] Css = Load("PhoneInput.mobile.app.css");
        public static readonly byte[] Js = Load("PhoneInput.mobile.app.js");
        public static readonly byte[] Corners = Load("PhoneInput.corners.js");

        private static byte[] Load(string resourceName)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                {
                    throw new InvalidOperationException("缺少内嵌页面资源：" + resourceName);
                }
                using (MemoryStream memory = new MemoryStream())
                {
                    stream.CopyTo(memory);
                    return memory.ToArray();
                }
            }
        }
    }
}
