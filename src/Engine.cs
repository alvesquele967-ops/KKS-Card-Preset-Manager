using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Diagnostics;
using Map = System.Collections.Generic.Dictionary<string,object>;

namespace KksCardManager
{
    internal static class Engine
    {
        public static string Str(this Map m, string key)
        {
            return m!=null && m.ContainsKey(key) ? Convert.ToString(m[key]) : "";
        }
        public static IEnumerable<Map> Rows(this Map m,string key)
        {
            if(m!=null && m.ContainsKey(key))
                foreach(var item in (System.Collections.IEnumerable)m[key]) yield return (Map)item;
        }
        public static string Json(object value)
        {
            return new JavaScriptSerializer { MaxJsonLength=33554432 }.Serialize(value);
        }
        public static Map Parse(string s)
        {
            return new JavaScriptSerializer { MaxJsonLength=33554432 }.Deserialize<Map>(s);
        }
        public static Task<Map> Run(object request,string game)
        {
            string input=Json(request);
            return Task.Run(delegate {
                var dir=Path.Combine(Workspace.Data,"Temp");
                Directory.CreateDirectory(dir);
                var id=Guid.NewGuid().ToString("N");
                string req=Path.Combine(dir,id+".json"),reply=req+".result";
                var exe=Path.Combine(Workspace.Root,"PresetEngine","PresetEngine.exe");
                if(!File.Exists(exe)) throw new FileNotFoundException("缺少 PresetEngine，请完整解压发布包");
                var psi=new ProcessStartInfo(exe,"\""+req+"\" \""+reply+"\"") {
                    UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Workspace.Root,
                    RedirectStandardOutput=true,RedirectStandardError=true,
                    StandardOutputEncoding=Encoding.UTF8, StandardErrorEncoding=Encoding.UTF8
                };
                psi.EnvironmentVariables["KKS_GAME"]=string.IsNullOrWhiteSpace(game)?Path.Combine(dir,"Unset"):Path.GetFullPath(game);
                psi.EnvironmentVariables["KKS_DATA"]=Workspace.Data;
                psi.EnvironmentVariables["PYTHONIOENCODING"]="utf-8";
                psi.EnvironmentVariables["TEMP"]=psi.EnvironmentVariables["TMP"]=dir;
                try {
                    File.WriteAllText(req,input,new UTF8Encoding(false));
                    using(var proc=Process.Start(psi)){
                        var output=proc.StandardOutput.ReadToEndAsync();
                        var errors=proc.StandardError.ReadToEndAsync();
                        proc.WaitForExit();
                        var log=output.Result+errors.Result;
                        if(log.Length>0) File.WriteAllText(Path.Combine(Workspace.Data,"LastRun.log"),log);
                        if(!File.Exists(reply)) throw new InvalidOperationException("引擎退出 "+proc.ExitCode+" "+log);
                        var ret=Parse(File.ReadAllText(reply));
                        if(ret.ContainsKey("error")) throw new InvalidOperationException(ret.Str("error"));
                        return ret;
                    }
                } finally {File.Delete(req);File.Delete(reply);}
            });
        }
    }
}
