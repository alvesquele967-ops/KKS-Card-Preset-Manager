using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using UnityEngine;
using ME = KK_Plugins.MaterialEditor.MaterialEditorCharaController;
using Kind = KK_Plugins.MaterialEditor.MaterialEditorCharaController.ObjectType;

public sealed partial class AzHairBridge
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static string Numbers(params float[] values)
    {
        return string.Join(",", values.Select(v => v.ToString("R", Inv)).ToArray());
    }

    static string Export(Texture tex)
    {
        if (!tex) return "";
        if (tex.dimension != UnityEngine.Rendering.TextureDimension.Tex2D ||
            (long)tex.width * tex.height > 16777216) throw new Exception("Unsupported texture size or dimension");
        var previous = RenderTexture.active;
        var buffer = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
        Texture2D copy = null;
        try {
            Graphics.Blit(tex, buffer);
            RenderTexture.active = buffer;
            copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0);
            copy.Apply();
            var data = copy.EncodeToPNG();
            using (var sha = SHA256.Create()) {
                string name = BitConverter.ToString(sha.ComputeHash(data)).Replace("-","") + ".png";
                string path = Path.Combine(SkinAssets, name);
                if (!File.Exists(path)) File.WriteAllBytes(path, data);
                return name;
            }
        } finally {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(buffer);
            if (copy) UnityEngine.Object.Destroy(copy);
        }
    }

    static string Live(ChaControl cha, ME me, string mode, string[] lines)
    {
        var result = new StringBuilder();
        var todo = new Dictionary<string,Action<string>>();
        bool capture = mode == "capture";
        Action<string,string,string,string,Action<string>> add = (part, kind, prop, value, setter) => {
            if ((part+kind+prop+value).IndexOfAny(new[]{'\t','\r','\n'}) >= 0) throw new Exception("Invalid property");
            string key = part+"\t"+kind+"\t"+prop;
            if (setter != null) todo.Add(key, setter);
            result.AppendLine(key+"\t"+value);
        };
        var body = cha.chaFile.custom.body;
        var status = cha.chaFile.status;
        add("Studio","skin","skinGloss",Numbers(body.skinGlossPower),v => {
            body.skinGlossPower = float.Parse(v,Inv); cha.ChangeSettingSkinGlossPower();
        });
        add("Studio","skin","wetRate",Numbers(status.skinTuyaRate),v => {
            status.skinTuyaRate = float.Parse(v,Inv); cha.ChangeSettingSkinGlossPower();
        });
        var plugin = cha.GetComponents<MonoBehaviour>().FirstOrDefault(c => c && c.GetType().FullName=="KK_SkinEffects.SkinEffectsController");
        if (plugin) {
            var get = plugin.GetType().GetMethod("GetEffectLevel");
            var set = plugin.GetType().GetMethod("SetEffectLevel");
            if (get!=null && set!=null && set.GetParameters().Length==3) {
                var type = get.GetParameters()[0].ParameterType;
                foreach (var item in Enum.GetValues(type)) {
                    var effect = item;
                    if (effect.ToString()=="Unknown") continue;
                    add("SkinEffects","level",effect.ToString(),get.Invoke(plugin,new[]{effect}).ToString(),
                        v=>set.Invoke(plugin,new object[]{effect,int.Parse(v,Inv),true}));
                }
            }
        }
        const Kind k = Kind.Character;
        foreach (var renderer in new []{cha.rendBody,cha.rendFace}) {
            if (!renderer) throw new Exception("角色尚未加载完整");
            var go = renderer.gameObject;
            var materials = renderer.sharedMaterials.Where(m=>m && m.shader).ToArray();
            for(int index=0;index<materials.Length;index++) {
                var mat = materials[index];
                var shader=mat.shader;
                string part = (renderer==cha.rendBody?"body":"face")+(index==0?"":"."+index);
                string name = SkinName(mat);
                add(part,"info","material",name,null);
                add(part,"info","shader",shader.name,null);
                add(part,"info","keywords",string.Join(" ",mat.shaderKeywords),null);
                add(part,"queue","renderQueue",mat.renderQueue.ToString(),v=>me.SetMaterialShaderRenderQueue(0,k,mat,int.Parse(v,Inv),go,true));
                for(int i=0;i<shader.GetPropertyCount();i++) {
                    string key=shader.GetPropertyName(i);
                    string prop=key.StartsWith("_")?key.Substring(1):key;
                    string type=shader.GetPropertyType(i).ToString();
                    if(type=="Float" || type=="Range") {
                        add(part,"floats",prop,Numbers(mat.GetFloat(key)),v=>me.SetMaterialFloatProperty(0,k,mat,prop,float.Parse(v,Inv),go,true));
                    } else if(type=="Color" || type=="Vector") {
                        Vector4 n=mat.GetVector(key);
                        add(part,type=="Color"?"colors":"vectors",prop,Numbers(n.x,n.y,n.z,n.w),v=>{
                            float[] a=v.Split(',').Select(x=>float.Parse(x,Inv)).ToArray();
                            if(type=="Color") me.SetMaterialColorProperty(0,k,mat,prop,new Color(a[0],a[1],a[2],a[3]),go,true);
                            else mat.SetVector(key,new Vector4(a[0],a[1],a[2],a[3]));
                        });
                    } else if(type=="Texture") {
                        var s=mat.GetTextureScale(key);
                        var o=mat.GetTextureOffset(key);
                        add(part,"scale",prop,Numbers(s.x,s.y),v=>{
                            var a=v.Split(','); me.SetMaterialTextureScale(0,k,mat,prop,new Vector2(float.Parse(a[0],Inv),float.Parse(a[1],Inv)),go,true);
                        });
                        add(part,"offset",prop,Numbers(o.x,o.y),v=>{
                            var a=v.Split(','); me.SetMaterialTextureOffset(0,k,mat,prop,new Vector2(float.Parse(a[0],Inv),float.Parse(a[1],Inv)),go,true);
                        });
                        try {
                            string png=capture?Export(mat.GetTexture(key)):"";
                            add(part,"textures",prop,png,v=>{
                                if(Path.GetFileName(v)!=v) throw new ArgumentException("Invalid image name");
                                var data=SkinPng(Path.Combine(SkinAssets,v));
                                if(prop.StartsWith("NormalMap",StringComparison.Ordinal))
                                    data=TagNormal(data);
                                me.SetMaterialTexture(0,k,mat,prop,data,go);
                            });
                        } catch(Exception ex) {add(part,"error",prop,ex.Message.Replace('\n',' ').Replace('\r',' '),null);}
                    } else add(part,"error",prop,type,null);
                }
            }
        }
        var batch = new List<Action>();
        foreach(var line in lines.Skip(1)) {
            var a=line.Split('\t');
            if(a.Length!=4) throw new ArgumentException("参数格式错误");
            var key=string.Join("\t",a,0,3);
            var value=a[3];
            if(a[1]=="info") {
                if(!result.ToString().Split('\n').Any(s=>s.TrimEnd('\r')==line)) throw new Exception("目标材质不匹配 "+line);
                continue;
            }
            Action<string> setter;
            if(!todo.TryGetValue(key,out setter)) throw new Exception("不支持的参数 "+key);
            batch.Add(()=>setter(value));
        }
        if(mode=="write") foreach(var action in batch) action();
        return capture ? result.ToString() : "OK "+batch.Count;
    }
}
