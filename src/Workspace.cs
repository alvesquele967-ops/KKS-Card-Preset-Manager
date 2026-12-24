using System;
using System.IO;
using System.Diagnostics;

namespace KksCardManager
{
    internal static class Workspace
    {
        public static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
        public static readonly string Data = Environment.GetEnvironmentVariable("KKS_DATA") ?? Path.Combine(Root,"Data");
        public static void Open(string folder = "")
        {
            var path=Path.Combine(Data,folder);
            Directory.CreateDirectory(path);
            Process.Start("explorer.exe", "\"" + path + "\"");
        }
    }
}
