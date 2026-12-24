using System;
using System.IO;
using System.Collections;
using System.Linq;
using KKAPI.Studio.SaveLoad;
using UnityEngine;
using ME = KK_Plugins.MaterialEditor.MaterialEditorCharaController;
using Kind = KK_Plugins.MaterialEditor.MaterialEditorCharaController.ObjectType;

public sealed partial class AzHairBridge
{
    // Only live normal maps submitted by this manager carry this PNG text chunk.
    static readonly byte[] NormalTag=Convert.FromBase64String("AAAAHHRFWHRLS1NDYXJkTWFuYWdlcgBMaXZlTm9ybWFsLnYyRCysaA==");
    static byte[] TagNormal(byte[] png)
    {
        if(png.Length<45) throw new InvalidDataException("Invalid normal map");
        return png.Take(33).Concat(NormalTag).Concat(png.Skip(33)).ToArray();
    }

    void OnDestroy() { StudioSaveLoadApi.SceneLoad-=OnSceneLoad; }

    void OnSceneLoad(object sender, SceneLoadEventArgs args)
    {
        if(args.Operation==SceneOperationKind.Clear) return;
        foreach(var actor in args.LoadedObjects.Values.OfType<Studio.OCIChar>())
            if(actor.charInfo) StartCoroutine(AfterLoad(actor.charInfo));
    }

    IEnumerator AfterLoad(ChaControl cha)
    {
        // Wait for ME to finish rebinding converted textures.
        for(int i=0;i<15;i++)yield return null;
        if(!cha)yield break;
        var controller=cha.GetComponent<ME>();
        if(!controller)yield break;
        try { RestoreMarked(cha,controller); }
        catch(Exception ex){ Logger.LogWarning("Cannot restore tagged normals: "+ex.Message); }
    }

    void RestoreMarked(ChaControl cha,ME me)
    {
        var rows=(IEnumerable)typeof(ME).GetField("MaterialTexturePropertyList",Members).GetValue(me);
        var dict=(IDictionary)typeof(ME).GetField("TextureDictionary",Members).GetValue(me);
        foreach(var row in rows) {
            var type=row.GetType();
            Func<string,object> field=k=>type.GetField(k,Members).GetValue(row);
            if((Kind)field("ObjectType")!=Kind.Character || (int)field("Slot")!=0 ||
               (int)field("CoordinateIndex")!=0 || field("TexAnimationDef")!=null) continue;
            string name=(string)field("MaterialName"), property=(string)field("Property");
            if(!property.StartsWith("NormalMap",StringComparison.Ordinal))continue;
            var id=field("TexID");
            if(id==null || !dict.Contains(id))continue;
            var saved=dict[id];
            byte[] data=(byte[])saved.GetType().GetProperty("Data",Members).GetValue(saved,null);
            if(data==null || data.Length>67108864 || !data.Skip(33).Take(NormalTag.Length).SequenceEqual(NormalTag))continue;
            foreach(var renderer in new[]{cha.rendBody,cha.rendFace}) {
                if(!renderer)continue;
                var mat=renderer.sharedMaterials.SingleOrDefault(m=>m && SkinName(m)==name);
                if(!mat || !mat.HasProperty("_"+property))continue;
                var texture=new Texture2D(2,2,TextureFormat.RGBA32,true);
                if(!texture.LoadImage(data)){ Destroy(texture);continue; }
                texture.hideFlags=HideFlags.DontSave;
                mat.SetTexture("_"+property,texture);
                cha.gameObject.AddComponent<ManagerTextureLifetime>().Owned=texture;
                Logger.LogInfo("Restored captured normal: "+name+"/"+property);
            }
        }
    }
}

public sealed class ManagerTextureLifetime : MonoBehaviour
{
    public Texture2D Owned;
    void OnDestroy(){if(Owned)Destroy(Owned);}
}
